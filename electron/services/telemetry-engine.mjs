import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { execFileSync } from 'node:child_process';
import { redactText } from './redactor.mjs';

const WINDOW_5H_MS = 5 * 3600 * 1000;
const fileParseCache = new Map();
const cliAvailCache = new Map();
const dirWalkCache = new Map();
let procCache = { at: 0, val: '' };

function readHeadAndTailText(filePath, headBytes = 96 * 1024, tailBytes = 384 * 1024) {
  const stat = fs.statSync(filePath);
  const size = stat.size;
  if (size <= headBytes + tailBytes) {
    return fs.readFileSync(filePath, 'utf8');
  }
  const fd = fs.openSync(filePath, 'r');
  try {
    const headBuf = Buffer.alloc(headBytes);
    const tailBuf = Buffer.alloc(tailBytes);
    fs.readSync(fd, headBuf, 0, headBytes, 0);
    fs.readSync(fd, tailBuf, 0, tailBytes, size - tailBytes);
    return headBuf.toString('utf8') + '\n' + tailBuf.toString('utf8');
  } finally {
    fs.closeSync(fd);
  }
}

function walkFiles(dir, predicate, maxDepth = 4, out = [], depth = 0) {
  if (depth === 0) {
    const hit = dirWalkCache.get(dir);
    if (hit && Date.now() - hit.at < 12000) return hit.files.slice();
  }
  if (depth > maxDepth || !dir || !fs.existsSync(dir)) return out;
  try {
    const entries = fs.readdirSync(dir, { withFileTypes: true });
    for (const ent of entries) {
      const full = path.join(dir, ent.name);
      if (ent.isDirectory()) {
        if (
          ent.name === 'node_modules' ||
          ent.name === '.git' ||
          ent.name === 'subagents' ||
          ent.name === 'ms-playwright' ||
          ent.name === 'Cache' ||
          ent.name === 'Code Cache' ||
          ent.name === 'GPUCache'
        ) continue;
        walkFiles(full, predicate, maxDepth, out, depth + 1);
      } else if (ent.isFile() && predicate(full, ent.name)) {
        out.push(full);
      }
    }
  } catch {}
  if (depth === 0) {
    dirWalkCache.set(dir, { at: Date.now(), files: out.slice() });
  }
  return out;
}

function getRunningProcessNames() {
  const now = Date.now();
  if (now - procCache.at < 12000) return procCache.val;
  try {
    const out = execFileSync('tasklist.exe', ['/NH', '/FO', 'CSV'], {
      encoding: 'utf8',
      timeout: 1800,
      windowsHide: true,
    });
    procCache = { at: now, val: out.toLowerCase() };
    return procCache.val;
  } catch {
    procCache = { at: now, val: '' };
    return '';
  }
}

function checkCliAvailable(cmdName) {
  if (cliAvailCache.has(cmdName)) return cliAvailCache.get(cmdName);
  let ok = false;
  try {
    execFileSync('where.exe', [cmdName], { stdio: 'ignore', timeout: 900, windowsHide: true });
    ok = true;
  } catch {
    ok = false;
  }
  cliAvailCache.set(cmdName, ok);
  return ok;
}

function parseJsonlSession(filePath, defaultEngine) {
  let stat;
  try {
    stat = fs.statSync(filePath);
  } catch {
    return null;
  }
  const cacheKey = `${filePath}:${stat.size}:${stat.mtimeMs}`;
  if (fileParseCache.has(cacheKey)) {
    return fileParseCache.get(cacheKey);
  }

  let raw = '';
  try {
    raw = readHeadAndTailText(filePath);
  } catch {
    return null;
  }

  const lines = raw.split(/\r?\n/);
  let engine = defaultEngine;
  let model = '';
  let cwd = '';
  let title = '';
  let messageCount = 0;
  const touchedFiles = new Set();
  const milestones = [];
  const recentMessages = [];
  const tokenEvents = [];

  for (const line of lines) {
    if (!line || line.length < 5) continue;

    // Extract touched paths lightly
    const pathMatch = /"(?:file_path|Path|TargetFile|target_file)"\s*:\s*"([^"]{3,220})"/.exec(line);
    if (pathMatch) touchedFiles.add(pathMatch[1].replace(/\\\\/g, '\\'));

    let obj;
    try {
      obj = JSON.parse(line);
    } catch {
      continue;
    }

    const tsStr = obj.timestamp || obj.createdAt || obj.time || '';
    const tsMs = tsStr ? Date.parse(tsStr) || stat.mtimeMs : stat.mtimeMs;

    if (!cwd && typeof obj.cwd === 'string') cwd = obj.cwd;
    const rowModel = obj.model || obj.message?.model || '';
    if (rowModel && typeof rowModel === 'string') {
      model = rowModel;
      if (/deepseek/i.test(rowModel)) engine = 'deepseek';
    }

    // Token usage extraction across Claude / Codex / Gemini / AGY formats
    const usage = obj.message?.usage || obj.usage || obj.info?.total_token_usage || obj.tokenUsage;
    if (usage && typeof usage === 'object') {
      const inp = Number(usage.input_tokens || usage.promptTokenCount || usage.inputTokens || 0);
      const out = Number(usage.output_tokens || usage.candidatesTokenCount || usage.outputTokens || 0);
      const cached = Number(
        usage.cache_read_input_tokens ||
          usage.cache_creation_input_tokens ||
          usage.cached_content_token_count ||
          usage.cachedInputTokens ||
          0
      );
      if (inp > 0 || out > 0 || cached > 0) {
        tokenEvents.push({
          unixMs: tsMs,
          input: inp,
          output: out,
          cached,
          engine: /deepseek/i.test(rowModel || model) ? 'deepseek' : defaultEngine,
        });
      }
    }

    // Extract user/assistant dialogue turns
    let role = obj.type || obj.role || obj.message?.role || '';
    let content = obj.message?.content ?? obj.content ?? obj.text ?? '';
    if (Array.isArray(content)) {
      content = content
        .map((c) => (typeof c === 'string' ? c : c?.text || ''))
        .filter(Boolean)
        .join('\n');
    }
    if (typeof content === 'string' && content.trim().length > 1) {
      const clean = content
        .replace(/<USER_REQUEST>|<\/USER_REQUEST>|<ADDITIONAL_METADATA>[\s\S]*?<\/ADDITIONAL_METADATA>/g, '')
        .trim();
      if (clean && !clean.startsWith('<SYSTEM_MESSAGE>')) {
        if (role === 'user' || role === 'human') {
          messageCount++;
          if (!title) title = clean.split(/\r?\n/)[0].slice(0, 72);
          if (milestones.length < 8) milestones.push(clean.split(/\r?\n/)[0].slice(0, 110));
          recentMessages.push({ role: 'user', text: clean.slice(0, 600), tsMs });
        } else if (role === 'assistant' || role === 'model') {
          messageCount++;
          recentMessages.push({ role: 'assistant', text: clean.slice(0, 700), tsMs });
        }
      }
    }
  }

  if (!cwd && touchedFiles.size > 0) {
    const firstFile = Array.from(touchedFiles)[0];
    cwd = path.dirname(firstFile);
  }

  const baseId = path.basename(filePath, path.extname(filePath));
  const parsed = {
    id: `${engine}:${baseId}`,
    engine,
    title: title || baseId,
    cwd: cwd || '',
    model: model || defaultEngine,
    updatedUnixMs: stat.mtimeMs,
    messageCount,
    touchedFiles: Array.from(touchedFiles).slice(0, 18),
    milestones,
    recentMessages: recentMessages.slice(-14),
    tokenEvents,
  };

  if (fileParseCache.size > 400) fileParseCache.clear();
  fileParseCache.set(cacheKey, parsed);
  return parsed;
}

export function getGitDiffSummary(workspaceDir) {
  if (!workspaceDir || !fs.existsSync(workspaceDir)) {
    return { branch: '', changedFiles: [], diffStat: '' };
  }
  try {
    const branch = execFileSync('git', ['rev-parse', '--abbrev-ref', 'HEAD'], {
      cwd: workspaceDir,
      encoding: 'utf8',
      stdio: ['ignore', 'pipe', 'ignore'],
      timeout: 1200,
      windowsHide: true,
    }).trim();
    const statusOut = execFileSync('git', ['status', '--short'], {
      cwd: workspaceDir,
      encoding: 'utf8',
      stdio: ['ignore', 'pipe', 'ignore'],
      timeout: 1500,
      windowsHide: true,
    }).trim();
    const diffStat = execFileSync('git', ['diff', '--stat'], {
      cwd: workspaceDir,
      encoding: 'utf8',
      stdio: ['ignore', 'pipe', 'ignore'],
      timeout: 1500,
      windowsHide: true,
    }).trim();
    const changedFiles = statusOut
      ? statusOut.split(/\r?\n/).map((l) => l.trim()).filter(Boolean).slice(0, 25)
      : [];
    return { branch, changedFiles, diffStat };
  } catch {
    return { branch: '', changedFiles: [], diffStat: '' };
  }
}

export function collectSnapshot(settings) {
  const home = os.homedir();
  const now = Date.now();
  const cutoff5h = now - WINDOW_5H_MS;
  const cutoff15m = now - 15 * 60 * 1000;
  const todayStart = new Date();
  todayStart.setHours(0, 0, 0, 0);
  const todayMs = todayStart.getTime();
  const weekMs = todayMs - 6 * 86400 * 1000;
  const monthStart = new Date(todayStart.getFullYear(), todayStart.getMonth(), 1).getTime();

  const claudeFiles = walkFiles(path.join(home, '.claude', 'projects'), (f) => f.endsWith('.jsonl'), 4);
  const codexFiles = walkFiles(path.join(home, '.codex', 'sessions'), (f) => f.endsWith('.jsonl'), 5);
  const agyFiles = walkFiles(
    path.join(home, '.gemini', 'antigravity', 'brain'),
    (f, name) => name === 'transcript.jsonl',
    4
  );
  const geminiFiles = walkFiles(
    path.join(home, '.gemini', 'tmp'),
    (f, name) => name.startsWith('session-') && (name.endsWith('.json') || name.endsWith('.jsonl')),
    4
  );

  // Also check Windows Store MSIX sandboxed Claude/Codex logs if present
  const localAppData = process.env.LOCALAPPDATA || '';
  if (localAppData && fs.existsSync(path.join(localAppData, 'Packages'))) {
    try {
      for (const ent of fs.readdirSync(path.join(localAppData, 'Packages'), { withFileTypes: true })) {
        if (!ent.isDirectory()) continue;
        if (ent.name.startsWith('Claude_')) {
          walkFiles(path.join(localAppData, 'Packages', ent.name, 'LocalCache', 'Roaming', 'Claude'), (f) => f.endsWith('.jsonl'), 4, claudeFiles);
        } else if (ent.name.startsWith('OpenAI.Codex_')) {
          walkFiles(path.join(localAppData, 'Packages', ent.name, 'LocalCache', 'Roaming', 'Codex', 'sessions'), (f) => f.endsWith('.jsonl'), 5, codexFiles);
        }
      }
    } catch {}
  }

  const allSessions = [];
  const ingest = (files, eng) => {
    const sorted = files
      .map((f) => {
        try { return { f, m: fs.statSync(f).mtimeMs }; } catch { return null; }
      })
      .filter(Boolean)
      .sort((a, b) => b.m - a.m)
      .slice(0, 45);
    for (const item of sorted) {
      const p = parseJsonlSession(item.f, eng);
      if (p) allSessions.push(p);
    }
  };

  ingest(claudeFiles, 'claude');
  ingest(codexFiles, 'codex');
  ingest(agyFiles, 'agy');
  ingest(geminiFiles, 'gemini');

  const procText = getRunningProcessNames();
  const engineDefs = [
    { id: 'claude', name: 'Claude Code', shortName: 'Claude', cli: 'claude', procHints: ['claude.exe'] },
    { id: 'codex', name: 'Codex / GPT', shortName: 'Codex', cli: 'codex', procHints: ['codex.exe', 'chatgpt.exe'] },
    { id: 'agy', name: 'Antigravity', shortName: 'AGY', cli: 'agy', procHints: ['antigravity.exe'] },
    { id: 'gemini', name: 'Gemini CLI', shortName: 'Gemini', cli: 'gemini', procHints: ['gemini.exe'] },
    { id: 'deepseek', name: 'DeepSeek', shortName: 'DeepSeek', cli: 'claude', procHints: ['deepseek.exe'] },
  ];

  const perEng = new Map();
  for (const d of engineDefs) {
    perEng.set(d.id, {
      tokens5h: 0,
      tokens15m: 0,
      oldest5hMs: 0,
      turnsToday: 0,
      allTimeNet: 0,
      allTimeCached: 0,
      activeModel: '',
    });
  }

  const toLocalDateKey = (ms) => {
    const dt = new Date(ms);
    const y = dt.getFullYear();
    const m = String(dt.getMonth() + 1).padStart(2, '0');
    const day = String(dt.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  };

  const dayMap = new Map();
  for (let d = 13; d >= 0; d--) {
    const key = toLocalDateKey(todayMs - d * 86400 * 1000);
    dayMap.set(key, {
      date: key,
      shortLabel: d === 0 ? '今日' : key.slice(5).replace('-', '/'),
      netTokens: 0,
      cachedTokens: 0,
    });
  }

  let todayGross = 0;
  let weekGross = 0;
  let monthGross = 0;
  let allInput = 0;
  let allOutput = 0;
  let allCached = 0;
  let totalRequests = 0;

  for (const sess of allSessions) {
    const st = perEng.get(sess.engine);
    if (st && !st.activeModel && sess.model) st.activeModel = sess.model;
    for (const ev of sess.tokenEvents) {
      const bucket = perEng.get(ev.engine) || st;
      const net = ev.input + ev.output;
      const gross = net + ev.cached;
      totalRequests++;
      allInput += ev.input;
      allOutput += ev.output;
      allCached += ev.cached;

      if (ev.unixMs >= todayMs) todayGross += gross;
      if (ev.unixMs >= weekMs) weekGross += gross;
      if (ev.unixMs >= monthStart) monthGross += gross;

      const dKey = toLocalDateKey(ev.unixMs);
      if (dayMap.has(dKey)) {
        const dm = dayMap.get(dKey);
        dm.netTokens += net;
        dm.cachedTokens += ev.cached;
      }

      if (bucket) {
        bucket.allTimeNet += net;
        bucket.allTimeCached += ev.cached;
        if (ev.unixMs >= todayMs) bucket.turnsToday++;
        if (ev.unixMs >= cutoff5h) {
          bucket.tokens5h += net + Math.round(ev.cached * 0.12);
          if (!bucket.oldest5hMs || ev.unixMs < bucket.oldest5hMs) {
            bucket.oldest5hMs = ev.unixMs;
          }
        }
        if (ev.unixMs >= cutoff15m) {
          bucket.tokens15m += net + Math.round(ev.cached * 0.12);
        }
      }
    }
  }

  const engines = engineDefs.map((d) => {
    const b = perEng.get(d.id);
    const budget = Number(settings?.budgets5h?.[d.id] || 1000000);
    const usedPct = Math.min(100, Math.max(0, Math.round((b.tokens5h / Math.max(1, budget)) * 100)));
    const remainingPct = Math.max(0, 100 - usedPct);
    const isRunning = d.procHints.some((h) => procText.includes(h));
    const cliAvailable = d.id === 'deepseek' ? Boolean(settings?.deepseekApiKey || checkCliAvailable('claude')) : checkCliAvailable(d.cli);
    const available = isRunning || cliAvailable || b.allTimeNet > 0 || d.id === 'agy';

    let resetSecondsLeft = 0;
    if (b.oldest5hMs > 0) {
      resetSecondsLeft = Math.max(0, Math.round((b.oldest5hMs + WINDOW_5H_MS - now) / 1000));
    }
    const timeLeftFrac = resetSecondsLeft > 0 ? Math.max(0.04, Math.min(0.98, resetSecondsLeft / 18000)) : 0.96;
    const burnPerMin = Math.round(b.tokens15m / 15);
    const remTokens = Math.max(0, budget - b.tokens5h);
    const etaMinutesLeft = burnPerMin >= 500 ? Math.max(1, Math.round(remTokens / burnPerMin)) : 0;

    const isActive = isRunning || b.tokens5h > 0 || b.turnsToday > 0;
    const remFrac = remainingPct / 100;
    const paceStatus =
      remainingPct <= 15
        ? '即将触顶'
        : usedPct > 0 && remFrac + 0.08 < timeLeftFrac
          ? '消耗偏快'
          : '节奏充裕';

    let resetLabel = '--';
    if (resetSecondsLeft > 0) {
      const h = Math.floor(resetSecondsLeft / 3600);
      const m = Math.floor((resetSecondsLeft % 3600) / 60);
      resetLabel = h > 0 ? `${h}h ${m}m` : `${Math.max(1, m)}m`;
    }

    return {
      id: d.id,
      name: d.name,
      shortName: d.shortName,
      cliCommand: d.cli,
      available,
      cliAvailable,
      isRunning,
      isActive,
      activeModel: b.activeModel || (d.id === 'deepseek' ? 'deepseek-chat' : d.cli),
      tokens5h: b.tokens5h,
      windowBudget5h: budget,
      usedPercent: usedPct,
      remainingPercent: remainingPct,
      resetSecondsLeft,
      resetLabel,
      timeLeftFrac,
      burnTokensPerMin: burnPerMin,
      etaMinutesLeft,
      paceStatus,
      turnsToday: b.turnsToday,
    };
  });

  const last14Days = Array.from(dayMap.values());
  const activeDays14d = last14Days.filter((d) => d.netTokens + d.cachedTokens > 0).length;
  const estimatedApiCostUsd = Number(
    ((allInput * 3.0 + allOutput * 15.0 + allCached * 0.3) / 1_000_000).toFixed(2)
  );
  const estimatedCacheSavedUsd = Number(((allCached * 2.7) / 1_000_000).toFixed(2));

  const sortedSessions = allSessions
    .filter((s) => s.messageCount > 0)
    .sort((a, b) => b.updatedUnixMs - a.updatedUnixMs)
    .slice(0, 32)
    .map((s) => ({
      id: s.id,
      engine: s.engine,
      title: redactText(s.title).text,
      cwd: s.cwd,
      model: s.model,
      updatedUnixMs: s.updatedUnixMs,
      messageCount: s.messageCount,
      touchedFiles: s.touchedFiles,
      milestones: s.milestones.map((m) => redactText(m).text),
      recentMessages: s.recentMessages.map((m) => ({
        role: m.role,
        text: redactText(m.text).text,
      })),
    }));

  const git = getGitDiffSummary(settings?.workspaceDir);

  return {
    generatedAtMs: now,
    workspaceDir: settings?.workspaceDir || process.cwd(),
    git,
    engines,
    ledger: {
      todayGrossTokens: todayGross,
      weekGrossTokens: weekGross,
      monthGrossTokens: monthGross,
      allTimeGrossTokens: allInput + allOutput + allCached,
      allTimeInputTokens: allInput,
      allTimeOutputTokens: allOutput,
      allTimeCachedTokens: allCached,
      allTimeRequests: totalRequests,
      activeDays14d,
      estimatedApiCostUsd,
      estimatedCacheSavedUsd,
      last14Days,
    },
    sessions: sortedSessions,
  };
}

export function buildSessionHandoffPack(snapshot, sessionId, customGoal = '') {
  const sess =
    (snapshot?.sessions || []).find((s) => s.id === sessionId) || (snapshot?.sessions || [])[0];
  const git = snapshot?.git || { branch: '', changedFiles: [], diffStat: '' };

  const lines = [];
  lines.push('# AgentDock 跨引擎协同接管单 (Full-State Takeover Pack)');
  lines.push('');
  if (sess) {
    lines.push(`- **来源会话**: \`${sess.id}\` (${sess.engine.toUpperCase()} · ${sess.model})`);
    lines.push(`- **项目目录**: \`${sess.cwd || snapshot.workspaceDir}\``);
    if (sess.milestones?.length) {
      lines.push('');
      lines.push('## 1. 任务目标与关键演进脉络');
      sess.milestones.forEach((m, idx) => lines.push(`${idx + 1}. ${m}`));
    }
    if (sess.touchedFiles?.length) {
      lines.push('');
      lines.push('## 2. 已触碰文件');
      sess.touchedFiles.forEach((f) => lines.push(`- \`${f}\``));
    }
    if (sess.recentMessages?.length) {
      lines.push('');
      lines.push('## 3. 最近核心上下文');
      for (const m of sess.recentMessages.slice(-6)) {
        lines.push(`**[${m.role.toUpperCase()}]**: ${m.text}`);
        lines.push('');
      }
    }
  }
  if (git.branch || git.changedFiles?.length) {
    lines.push('## 4. 当前工作区 Git 现场');
    if (git.branch) lines.push(`- 分支: \`${git.branch}\``);
    if (git.diffStat) lines.push('```\n' + git.diffStat + '\n```');
  }
  if (customGoal) {
    lines.push('');
    lines.push('## 5. 本次派单指令');
    lines.push(customGoal);
  }
  return redactText(lines.join('\n'));
}
