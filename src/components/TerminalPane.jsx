import React, { useEffect, useRef } from 'react';
import { Terminal } from '@xterm/xterm';
import { FitAddon } from '@xterm/addon-fit';
import { RotateCcw, Send, X } from 'lucide-react';

export const PROFILES = [
  { id: 'claude', name: 'Claude Code', role: '统筹主脑', dot: '#d97757' },
  { id: 'codex', name: 'Codex CLI', role: '硬核执行·审查', dot: '#10b981' },
  { id: 'gemini', name: 'Gemini CLI', role: '长文发散顾问', dot: '#3b82f6' },
  { id: 'deepseek', name: 'DeepSeek', role: '高性价比推理', dot: '#06b6d4' },
  { id: 'opencode', name: 'OpenCode CLI', role: '开源多模型终端', dot: '#8b5cf6' },
  { id: 'cursor-agent', name: 'Cursor Agent', role: 'Cursor CLI 代理', dot: '#ec4899' },
  { id: 'shell', name: 'PowerShell / Git', role: '工作区终端', dot: '#94a3b8' },
];

export default function TerminalPane({
  pane,
  theme,
  allPanes,
  onChangeProfile,
  onRelayToNeighbor,
  onClosePane,
}) {
  const hostRef = useRef(null);
  const termRef = useRef(null);
  const fitRef = useRef(null);

  const isFrosted = theme === 'frosted';
  const curProfile = PROFILES.find((p) => p.id === pane.profileId) || PROFILES[0];
  const neighbor = allPanes.find((p) => p.id !== pane.id);

  // Initialize xterm + backend PTY once per paneId + profileId + restartNonce
  useEffect(() => {
    if (!hostRef.current) return;

    const term = new Terminal({
      cursorBlink: true,
      fontSize: 12.5,
      lineHeight: 1.32,
      fontFamily: '"Cascadia Mono", "JetBrains Mono", Consolas, monospace',
      allowTransparency: true,
      theme: isFrosted
        ? {
            background: '#ffffff',
            foreground: '#1e293b',
            cursor: '#2563eb',
            yellow: '#b45309',
            brightYellow: '#d97706',
            selectionBackground: 'rgba(37, 99, 235, 0.2)',
          }
        : {
            background: '#0b0d12',
            foreground: '#e5e9f0',
            cursor: '#60a5fa',
            selectionBackground: 'rgba(96, 165, 250, 0.25)',
          },
    });
    const fitAddon = new FitAddon();
    term.loadAddon(fitAddon);
    term.open(hostRef.current);

    termRef.current = term;
    fitRef.current = fitAddon;

    // Greet banner so pane looks immediately alive & informative while CLI boots
    term.writeln(`\x1b[1;36m● ${curProfile.name}\x1b[0m \x1b[90m(${curProfile.role})\x1b[0m`);

    window.agentdock?.createPty?.({
      paneId: pane.id,
      profileId: pane.profileId,
    });

    const dataDispose = term.onData((data) => {
      window.agentdock?.writePty?.(pane.id, data);
    });

    const offPtyData = window.agentdock?.onPtyData?.(({ paneId, data }) => {
      if (paneId === pane.id && termRef.current) {
        termRef.current.write(data);
      }
    });

    const doFit = () => {
      try {
        fitAddon.fit();
        if (term.cols && term.rows) {
          window.agentdock?.resizePty?.(pane.id, term.cols, term.rows);
        }
      } catch {}
    };

    const timer = setTimeout(doFit, 120);
    const ro = new ResizeObserver(() => doFit());
    ro.observe(hostRef.current);

    return () => {
      clearTimeout(timer);
      ro.disconnect();
      dataDispose.dispose();
      if (offPtyData) offPtyData();
      window.agentdock?.killPty?.(pane.id);
      term.dispose();
    };
  }, [pane.id, pane.profileId, pane.nonce]);

  // Dynamically update terminal palette when switching Swiss Dark <-> Frosted Light!
  useEffect(() => {
    if (!termRef.current) return;
    termRef.current.options.theme = isFrosted
      ? {
          background: '#ffffff',
          foreground: '#1e293b',
          cursor: '#2563eb',
          yellow: '#b45309',
          brightYellow: '#d97706',
          selectionBackground: 'rgba(37, 99, 235, 0.2)',
        }
      : {
          background: '#0b0d12',
          foreground: '#e5e9f0',
          cursor: '#60a5fa',
          selectionBackground: 'rgba(96, 165, 250, 0.25)',
        };
  }, [isFrosted]);

  return (
    <div
      style={{
        background: 'var(--term-bg)',
        borderColor: 'var(--border-subtle)',
      }}
      className="flex flex-col rounded-2xl border overflow-hidden shadow-sm min-h-0 min-w-0"
    >
      {/* Sleek Pane Header */}
      <div
        style={{
          background: 'var(--bg-surface)',
          borderColor: 'var(--border-subtle)',
        }}
        className="h-9 px-3 border-b flex items-center justify-between gap-2 shrink-0"
      >
        <div className="flex items-center gap-2 min-w-0">
          <span style={{ background: curProfile.dot }} className="w-2 h-2 rounded-full shrink-0" />
          <select
            value={pane.profileId}
            onChange={(e) => onChangeProfile(pane.id, e.target.value)}
            style={{ color: 'var(--fg-primary)' }}
            className="bg-transparent text-xs font-semibold outline-none cursor-pointer"
          >
            {PROFILES.map((p) => (
              <option key={p.id} value={p.id} className="bg-zinc-900 text-zinc-100">
                {p.name}
              </option>
            ))}
          </select>
          <span
            style={{ background: 'var(--bg-pill)', color: 'var(--fg-muted)' }}
            className="px-2 py-0.5 rounded-full text-[10px] font-medium truncate"
          >
            {curProfile.role}
          </span>
        </div>

        <div className="flex items-center gap-1 shrink-0">
          {neighbor && (
            <button
              onClick={() => onRelayToNeighbor(pane.id, neighbor.id, 'review')}
              style={{ background: 'var(--bg-pill)', color: 'var(--fg-secondary)', borderColor: 'var(--border-subtle)' }}
              className="px-2 py-0.5 rounded-full border text-[10px] font-medium flex items-center gap-1 hover:opacity-80 transition cursor-pointer"
              title={`把当前窗体最新方案 + Git Diff 脱敏发给隔壁 ${(PROFILES.find((p) => p.id === neighbor.profileId) || {}).name || ''} 做交叉审查`}
            >
              <Send className="w-2.5 h-2.5" />
              转交审查
            </button>
          )}
          <button
            onClick={() => onChangeProfile(pane.id, pane.profileId, true)}
            style={{ color: 'var(--fg-muted)' }}
            className="p-1 rounded-lg hover:bg-black/5 dark:hover:bg-white/5 cursor-pointer"
            title="重启此终端实例"
          >
            <RotateCcw className="w-3 h-3" />
          </button>
          {allPanes.length > 1 && (
            <button
              onClick={() => onClosePane(pane.id)}
              style={{ color: 'var(--fg-muted)' }}
              className="p-1 rounded-lg hover:text-rose-500 cursor-pointer"
              title="关闭此分屏"
            >
              <X className="w-3.5 h-3.5" />
            </button>
          )}
        </div>
      </div>

      {/* Live xterm.js Surface */}
      <div ref={hostRef} className="flex-1 min-h-0 w-full overflow-hidden" />
    </div>
  );
}
