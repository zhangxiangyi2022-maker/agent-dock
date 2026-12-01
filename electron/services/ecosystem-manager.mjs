import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { execFile } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { redactText } from './redactor.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT_DIR = path.resolve(__dirname, '..', '..');
const MCP_SERVER_SCRIPT = path.join(ROOT_DIR, 'electron', 'mcp-server.mjs');
const BUNDLED_SKILL_DIR = path.join(ROOT_DIR, 'plugins', 'agentdock', 'skills', 'agentdock');

function backupIfExists(filePath) {
  if (fs.existsSync(filePath)) {
    try {
      fs.copyFileSync(filePath, `${filePath}.agentdock.bak`);
    } catch {}
  }
}

function copyDirRecursive(src, dest) {
  if (!fs.existsSync(src)) return false;
  fs.mkdirSync(dest, { recursive: true });
  for (const ent of fs.readdirSync(src, { withFileTypes: true })) {
    const s = path.join(src, ent.name);
    const d = path.join(dest, ent.name);
    if (ent.isDirectory()) copyDirRecursive(s, d);
    else fs.copyFileSync(s, d);
  }
  return true;
}

/**
 * Synchronize AGENTS.md <-> CLAUDE.md <-> GEMINI.md <-> .cursorrules in workspaceDir
 */
export function syncWorkspaceRules(workspaceDir) {
  if (!workspaceDir || !fs.existsSync(workspaceDir)) {
    return { ok: false, message: '工作目录不存在，请先选择有效的本地工程目录' };
  }

  const ruleFiles = ['AGENTS.md', 'CLAUDE.md', 'GEMINI.md', '.cursorrules'];
  let canonicalSource = '';
  let latestMtime = 0;

  for (const name of ruleFiles) {
    const full = path.join(workspaceDir, name);
    if (fs.existsSync(full)) {
      const st = fs.statSync(full);
      if (st.size > 0 && st.mtimeMs >= latestMtime) {
        latestMtime = st.mtimeMs;
        canonicalSource = full;
      }
    }
  }

  if (!canonicalSource) {
    return {
      ok: false,
      message: '当前目录下未找到 AGENTS.md / CLAUDE.md / GEMINI.md / .cursorrules 任一源文件',
    };
  }

  const content = fs.readFileSync(canonicalSource, 'utf8');
  const updated = [];

  for (const name of ruleFiles) {
    const target = path.join(workspaceDir, name);
    if (path.resolve(target) === path.resolve(canonicalSource)) continue;
    const existing = fs.existsSync(target) ? fs.readFileSync(target, 'utf8') : null;
    if (existing !== content) {
      backupIfExists(target);
      fs.writeFileSync(target, content, 'utf8');
      updated.push(name);
    }
  }

  return {
    ok: true,
    source: path.basename(canonicalSource),
    updated,
    message:
      updated.length > 0
        ? `已以 ${path.basename(canonicalSource)} 为基准双向对齐: ${updated.join(', ')}（旧文件已自动生成 .bak 备份）`
        : `四端规则文件已与 ${path.basename(canonicalSource)} 完全一致，无需改动`,
  };
}

function upsertJsonMcpServer(jsonPath, mcpEntry) {
  let obj = {};
  if (fs.existsSync(jsonPath)) {
    try {
      obj = JSON.parse(fs.readFileSync(jsonPath, 'utf8'));
    } catch {
      return false;
    }
  }
  backupIfExists(jsonPath);
  fs.mkdirSync(path.dirname(jsonPath), { recursive: true });
  obj.mcpServers = { ...(obj.mcpServers || {}), agentdock: mcpEntry };
  fs.writeFileSync(jsonPath, JSON.stringify(obj, null, 2), 'utf8');
  return true;
}

/**
 * 1-Click install /agentdock skill & stdio MCP server across Claude Code, Codex, Cursor, Gemini CLI, and Antigravity
 */
export function installMcpAndSkills() {
  const home = os.homedir();
  const nodeBin = process.execPath.toLowerCase().includes('electron') ? 'node' : process.execPath;
  const mcpEntry = {
    command: nodeBin,
    args: [MCP_SERVER_SCRIPT],
  };

  const installedTargets = [];

  // 1. Claude Code (~/.claude.json) + Skill (~/.claude/skills/agentdock)
  try {
    if (upsertJsonMcpServer(path.join(home, '.claude.json'), mcpEntry)) {
      installedTargets.push('Claude MCP');
    }
    if (copyDirRecursive(BUNDLED_SKILL_DIR, path.join(home, '.claude', 'skills', 'agentdock'))) {
      installedTargets.push('Claude /agentdock');
    }
  } catch {}

  // 2. Cursor (~/.cursor/mcp.json)
  try {
    if (fs.existsSync(path.join(home, '.cursor')) || upsertJsonMcpServer(path.join(home, '.cursor', 'mcp.json'), mcpEntry)) {
      upsertJsonMcpServer(path.join(home, '.cursor', 'mcp.json'), mcpEntry);
      installedTargets.push('Cursor MCP');
    }
  } catch {}

  // 3. Gemini CLI (~/.gemini/settings.json) & Global Agent Skill (~/.agents/skills/agentdock)
  try {
    if (upsertJsonMcpServer(path.join(home, '.gemini', 'settings.json'), mcpEntry)) {
      installedTargets.push('Gemini MCP');
    }
    if (copyDirRecursive(BUNDLED_SKILL_DIR, path.join(home, '.agents', 'skills', 'agentdock'))) {
      installedTargets.push('Antigravity/Agents Skill');
    }
  } catch {}

  // 4. Codex (~/.codex/skills/agentdock + ~/.codex/config.toml non-destructive append)
  try {
    if (copyDirRecursive(BUNDLED_SKILL_DIR, path.join(home, '.codex', 'skills', 'agentdock'))) {
      installedTargets.push('Codex /agentdock');
    }
    const codexToml = path.join(home, '.codex', 'config.toml');
    if (fs.existsSync(path.dirname(codexToml))) {
      const existingToml = fs.existsSync(codexToml) ? fs.readFileSync(codexToml, 'utf8') : '';
      if (!existingToml.includes('[mcp_servers.agentdock]')) {
        backupIfExists(codexToml);
        const escapedScript = MCP_SERVER_SCRIPT.replace(/\\/g, '\\\\');
        const block = `\n[mcp_servers.agentdock]\ncommand = "node"\nargs = ["${escapedScript}"]\n`;
        fs.writeFileSync(codexToml, existingToml + block, 'utf8');
        installedTargets.push('Codex MCP');
      }
    }
  } catch {}

  return {
    ok: installedTargets.length > 0,
    installedTargets,
    mcpScript: MCP_SERVER_SCRIPT,
    message:
      installedTargets.length > 0
        ? `已一键注册至: ${installedTargets.join(' · ')}（原配置均已保留 .agentdock.bak 备份）`
        : '未能写入任何宿主目录，请检查用户目录读写权限',
  };
}

/**
 * Local Offline Ollama Summarizer (127.0.0.1:11434) — Zero cloud token cost, zero data leak
 */
export async function summarizeHandoffWithOllama(handoffText, preferredModel = '') {
  const cleanInput = redactText(handoffText).text;
  const ctrl = new AbortController();
  const timer = setTimeout(() => ctrl.abort(), 2500);

  let model = preferredModel;
  try {
    const tagsRes = await fetch('http://127.0.0.1:11434/api/tags', { signal: ctrl.signal });
    clearTimeout(timer);
    if (!tagsRes.ok) {
      return { ok: false, message: '未检测到本机运行中的 Ollama 服务 (127.0.0.1:11434)' };
    }
    const tags = await tagsRes.json();
    const models = (tags.models || []).map((m) => m.name);
    if (models.length === 0) {
      return { ok: false, message: '本机 Ollama 尚未拉取任何本地模型（例如 qwen2.5:3b）' };
    }
    if (!model || !models.includes(model)) {
      model =
        models.find((m) => /qwen|deepseek|llama|gemma|phi/i.test(m)) || models[0];
    }
  } catch {
    clearTimeout(timer);
    return { ok: false, message: '本机离线 Ollama 未启动（已保留完整结构化接管单供直接复制）' };
  }

  const genCtrl = new AbortController();
  const genTimer = setTimeout(() => genCtrl.abort(), 18000);
  try {
    const prompt = `你是一名资深架构交接助手。请将下方跨 AI 编程接管单浓缩为 4 条极简中文要点（1.核心目标 2.已改文件与现状 3.未决卡点 4.接手下一步），严禁编造：\n\n${cleanInput.slice(0, 9000)}`;
    const res = await fetch('http://127.0.0.1:11434/api/generate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ model, prompt, stream: false }),
      signal: genCtrl.signal,
    });
    clearTimeout(genTimer);
    if (!res.ok) return { ok: false, message: `Ollama 调用返回 HTTP ${res.status}` };
    const data = await res.json();
    const summary = redactText(String(data.response || '').trim()).text;
    return {
      ok: Boolean(summary),
      model,
      summary,
      message: `已由本机离线模型 ${model} 浓缩完毕（零联网 · 零 Token 消耗）`,
    };
  } catch (e) {
    clearTimeout(genTimer);
    return { ok: false, message: `本机 Ollama 浓缩超时: ${e.message}` };
  }
}

/**
 * Read-only peer consultation for MCP tool `agentdock_ask_peer`
 */
export function askPeerCli({ peer = 'codex', prompt = '', cwd = process.cwd() }) {
  const safePrompt = redactText(String(prompt || '').slice(0, 4000)).text;
  if (!safePrompt) return Promise.resolve({ ok: false, output: 'Empty prompt' });

  return new Promise((resolve) => {
    let cmd = 'codex';
    let args = ['exec', '--sandbox', 'read-only', safePrompt];

    if (peer === 'claude') {
      cmd = 'claude';
      args = ['-p', safePrompt];
    } else if (peer === 'gemini') {
      cmd = 'gemini';
      args = ['-p', safePrompt];
    }

    const bin = process.platform === 'win32' ? 'cmd.exe' : cmd;
    const finalArgs = process.platform === 'win32' ? ['/c', cmd, ...args] : args;

    execFile(
      bin,
      finalArgs,
      { cwd: fs.existsSync(cwd) ? cwd : process.cwd(), timeout: 45000, windowsHide: true, maxBuffer: 2 * 1024 * 1024 },
      (err, stdout, stderr) => {
        const combined = redactText(`${stdout || ''}\n${stderr || ''}`.trim()).text;
        if (err && !stdout) {
          resolve({ ok: false, output: `Peer ${peer} invocation failed or timed out: ${combined || err.message}` });
        } else {
          resolve({ ok: true, output: combined.slice(0, 12000) });
        }
      }
    );
  });
}
