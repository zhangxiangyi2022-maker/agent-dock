import os from 'node:os';
import fs from 'node:fs';
import { spawn as cpSpawn } from 'node:child_process';
import { redactText } from './redactor.mjs';
import { getGitDiffSummary } from './telemetry-engine.mjs';

let ptyModule = null;
async function getPtyModule() {
  if (ptyModule !== null) return ptyModule;
  try {
    ptyModule = await import('@lydell/node-pty');
  } catch {
    ptyModule = false;
  }
  return ptyModule;
}

function stripAnsi(str = '') {
  return str.replace(/\x1B\[[0-?]*[ -/]*[@-~]/g, '').replace(/\x1B\][^\x07]*\x07/g, '');
}

export const AGENT_PROFILES = {
  claude: {
    id: 'claude',
    label: 'Claude Code',
    roleTag: '统筹主脑 · 架构',
    accent: '#D97757',
    bootCmd: 'claude',
  },
  codex: {
    id: 'codex',
    label: 'Codex CLI',
    roleTag: '硬核编码 · 审查',
    accent: '#10B981',
    bootCmd: 'codex',
  },
  gemini: {
    id: 'gemini',
    label: 'Gemini CLI',
    roleTag: '长文本 · 发散顾问',
    accent: '#3B82F6',
    bootCmd: 'gemini',
  },
  deepseek: {
    id: 'deepseek',
    label: 'DeepSeek CLI',
    roleTag: '高性价比推理',
    accent: '#06B6D4',
    bootCmd: 'claude',
  },
  opencode: {
    id: 'opencode',
    label: 'OpenCode CLI',
    roleTag: '开源多模型终端',
    accent: '#8B5CF6',
    bootCmd: 'opencode',
  },
  'cursor-agent': {
    id: 'cursor-agent',
    label: 'Cursor Agent',
    roleTag: 'Cursor 命令行代理',
    accent: '#EC4899',
    bootCmd: 'cursor-agent',
  },
  shell: {
    id: 'shell',
    label: 'Workspace Shell',
    roleTag: 'Git / 构建终端',
    accent: '#94A3B8',
    bootCmd: '',
  },
};

export class PtyManager {
  constructor(onDataCallback, onExitCallback) {
    this.panes = new Map();
    this.onData = onDataCallback;
    this.onExit = onExitCallback;
  }

  async createPane({ paneId, profileId = 'shell', cwd = '', settings = {} }) {
    if (this.panes.has(paneId)) {
      this.killPane(paneId);
    }

    const safeCwd = cwd && fs.existsSync(cwd) ? cwd : os.homedir();
    const profile = AGENT_PROFILES[profileId] || AGENT_PROFILES.shell;
    const env = { ...process.env, TERM: 'xterm-256color', COLORTERM: 'truecolor' };

    if (profileId === 'deepseek' && settings?.deepseekApiKey) {
      env.ANTHROPIC_BASE_URL = 'https://api.deepseek.com/anthropic';
      env.ANTHROPIC_AUTH_TOKEN = settings.deepseekApiKey;
      env.ANTHROPIC_MODEL = settings.deepseekModel || 'deepseek-chat';
    }

    const pty = await getPtyModule();
    const shellBin = process.platform === 'win32' ? 'powershell.exe' : (process.env.SHELL || 'bash');
    const shellArgs = process.platform === 'win32' ? ['-NoLogo', '-ExecutionPolicy', 'Bypass'] : [];

    const record = {
      paneId,
      profileId,
      cwd: safeCwd,
      ringText: '',
      mode: 'pty',
      proc: null,
    };

    const appendRing = (chunk) => {
      const plain = stripAnsi(chunk);
      record.ringText = (record.ringText + plain).slice(-12000);
    };

    if (pty && typeof pty.spawn === 'function') {
      try {
        const ptyProc = pty.spawn(shellBin, shellArgs, {
          name: 'xterm-256color',
          cols: 100,
          rows: 28,
          cwd: safeCwd,
          env,
        });
        record.proc = ptyProc;
        ptyProc.onData((data) => {
          appendRing(data);
          if (this.onData) this.onData(paneId, data);
        });
        ptyProc.onExit(({ exitCode }) => {
          if (this.onExit) this.onExit(paneId, exitCode);
        });
        this.panes.set(paneId, record);

        if (profile.bootCmd) {
          setTimeout(() => {
            this.writePane(paneId, `${profile.bootCmd}\r`);
          }, 320);
        }
        return { ok: true, paneId, mode: 'conpty', profile };
      } catch {
        // Fallback below if ConPTY fails in restricted environment
      }
    }

    // Graceful interactive pipe shell fallback
    record.mode = 'pipe';
    const child = cpSpawn(shellBin, shellArgs, {
      cwd: safeCwd,
      env,
      windowsHide: true,
    });
    record.proc = child;
    child.stdout.on('data', (buf) => {
      const s = buf.toString('utf8');
      appendRing(s);
      if (this.onData) this.onData(paneId, s.replace(/\r?\n/g, '\r\n'));
    });
    child.stderr.on('data', (buf) => {
      const s = buf.toString('utf8');
      appendRing(s);
      if (this.onData) this.onData(paneId, `\x1b[33m${s.replace(/\r?\n/g, '\r\n')}\x1b[0m`);
    });
    child.on('close', (code) => {
      if (this.onExit) this.onExit(paneId, code ?? 0);
    });
    this.panes.set(paneId, record);

    if (profile.bootCmd) {
      setTimeout(() => {
        this.writePane(paneId, `${profile.bootCmd}\r\n`);
      }, 320);
    }
    return { ok: true, paneId, mode: 'pipe', profile };
  }

  writePane(paneId, data) {
    const rec = this.panes.get(paneId);
    if (!rec || !rec.proc) return false;
    try {
      if (rec.mode === 'pty') {
        rec.proc.write(data);
      } else if (rec.proc.stdin && !rec.proc.stdin.destroyed) {
        rec.proc.stdin.write(data);
      }
      return true;
    } catch {
      return false;
    }
  }

  resizePane(paneId, cols, rows) {
    const rec = this.panes.get(paneId);
    if (!rec || !rec.proc || rec.mode !== 'pty') return;
    try {
      rec.proc.resize(Math.max(20, cols | 0), Math.max(6, rows | 0));
    } catch {}
  }

  // Broadcast prompt simultaneously to multiple active panes (Khazix multi-model parallel dispatch)
  broadcastPrompt(paneIds, promptText) {
    const clean = redactText(promptText).text.trim();
    if (!clean) return { sent: 0 };
    let sent = 0;
    for (const id of paneIds) {
      const rec = this.panes.get(id);
      if (!rec) continue;
      const eol = rec.mode === 'pty' ? '\r' : '\r\n';
      if (this.writePane(id, clean + eol)) sent++;
    }
    return { sent };
  }

  // Cross-Pane Relay: Pipe recent output from Source Pane + Workspace Git Diff into Target Pane!
  relayBetweenPanes({ fromPaneId, toPaneId, mode = 'review', workspaceDir = '', extraNote = '' }) {
    const src = this.panes.get(fromPaneId);
    const dst = this.panes.get(toPaneId);
    if (!src || !dst) {
      return { ok: false, message: '请先确保源分屏和目标分屏均已启动' };
    }

    const tailSnippet = redactText(src.ringText.slice(-2600)).text.trim();
    const git = getGitDiffSummary(workspaceDir || dst.cwd);
    const gitPart = git.diffStat ? ` [当前 Git Diff: ${git.diffStat.replace(/\r?\n/g, ' ; ')}]` : '';

    let prompt = '';
    if (mode === 'review') {
      prompt = `请以严苛的交叉审查者（Adversarial Reviewer）视角，审查隔壁 ${src.profileId.toUpperCase()} 终端刚刚产出的方案/改动，指出潜在 Bug、并发边界漏洞或更优实现${gitPart}。近期输出摘要：${tailSnippet.replace(/\r?\n+/g, ' ⏎ ').slice(-1200)} ${extraNote}`.trim();
    } else if (mode === 'implement') {
      prompt = `请根据隔壁规划主脑（${src.profileId.toUpperCase()}）拆解的方案，在当前工作区落地编码并通过自检${gitPart}。规划摘要：${tailSnippet.replace(/\r?\n+/g, ' ⏎ ').slice(-1200)} ${extraNote}`.trim();
    } else {
      prompt = `请无缝接力隔壁 ${src.profileId.toUpperCase()} 的工作继续推进${gitPart}：${tailSnippet.replace(/\r?\n+/g, ' ⏎ ').slice(-1200)} ${extraNote}`.trim();
    }

    const eol = dst.mode === 'pty' ? '\r' : '\r\n';
    const ok = this.writePane(toPaneId, prompt + eol);
    return {
      ok,
      message: ok
        ? `已将 ${src.profileId.toUpperCase()} 现场脱敏投递给 ${dst.profileId.toUpperCase()}`
        : '投递写入失败',
    };
  }

  killPane(paneId) {
    const rec = this.panes.get(paneId);
    if (!rec) return;
    this.panes.delete(paneId);
    try {
      rec.proc.kill();
    } catch {}
  }

  killAll() {
    for (const id of Array.from(this.panes.keys())) {
      this.killPane(id);
    }
  }
}
