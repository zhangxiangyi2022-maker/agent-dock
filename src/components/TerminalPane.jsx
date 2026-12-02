import React, { useEffect, useRef } from 'react';
import { Terminal } from '@xterm/xterm';
import { FitAddon } from '@xterm/addon-fit';
import { RotateCcw, Send, X } from 'lucide-react';

export const PROFILES = [
  { id: 'claude', name: 'Claude Code', role: '主脑', dot: '#d97757' },
  { id: 'codex', name: 'Codex CLI', role: '执行', dot: '#2e7d5b' },
  { id: 'gemini', name: 'Gemini CLI', role: '顾问', dot: '#b45309' },
  { id: 'deepseek', name: 'DeepSeek', role: '推理', dot: '#57534e' },
  { id: 'opencode', name: 'OpenCode', role: '终端', dot: '#78716c' },
  { id: 'cursor-agent', name: 'Cursor Agent', role: '代理', dot: '#a8a29e' },
  { id: 'shell', name: 'Git / Shell', role: '本地', dot: '#8c8980' },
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

  const isFrosted = theme !== 'swiss';
  const curProfile = PROFILES.find((p) => p.id === pane.profileId) || PROFILES[0];
  const neighbor = allPanes.find((p) => p.id !== pane.id);

  // Initialize xterm + backend PTY once per paneId + profileId + restartNonce
  useEffect(() => {
    if (!hostRef.current) return;

    const term = new Terminal({
      cursorBlink: true,
      fontSize: 12.5,
      lineHeight: 1.35,
      fontFamily: '"Cascadia Mono", "JetBrains Mono", Consolas, monospace',
      allowTransparency: true,
      theme: isFrosted
        ? {
            background: '#faf9f5',
            foreground: '#1c1b19',
            cursor: '#d9613b',
            yellow: '#b45309',
            brightYellow: '#d97706',
            selectionBackground: 'rgba(24, 24, 22, 0.14)',
          }
        : {
            background: '#121211',
            foreground: '#e7e5df',
            cursor: '#e06d47',
            selectionBackground: 'rgba(242, 239, 233, 0.18)',
          },
    });
    const fitAddon = new FitAddon();
    term.loadAddon(fitAddon);
    term.open(hostRef.current);

    termRef.current = term;
    fitRef.current = fitAddon;

    term.writeln(`\x1b[90m● ${curProfile.name}\x1b[0m`);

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

  useEffect(() => {
    if (!termRef.current) return;
    termRef.current.options.theme = isFrosted
      ? {
          background: '#faf9f5',
          foreground: '#1c1b19',
          cursor: '#d9613b',
          yellow: '#b45309',
          brightYellow: '#d97706',
          selectionBackground: 'rgba(24, 24, 22, 0.14)',
        }
      : {
          background: '#121211',
          foreground: '#e7e5df',
          cursor: '#e06d47',
          selectionBackground: 'rgba(242, 239, 233, 0.18)',
        };
  }, [isFrosted]);

  return (
    <div
      style={{
        background: 'var(--term-bg)',
        borderColor: 'var(--border-subtle)',
      }}
      className="flex flex-col rounded-lg border overflow-hidden min-h-0 min-w-0"
    >
      {/* Minimalist Pane Header */}
      <div
        style={{
          background: 'var(--bg-surface)',
          borderColor: 'var(--border-subtle)',
        }}
        className="h-8 px-3 border-b flex items-center justify-between gap-2 shrink-0"
      >
        <div className="flex items-center gap-2 min-w-0">
          <span style={{ background: curProfile.dot }} className="w-1.5 h-1.5 rounded-full shrink-0" />
          <select
            value={pane.profileId}
            onChange={(e) => onChangeProfile(pane.id, e.target.value)}
            style={{ color: 'var(--fg-primary)' }}
            className="bg-transparent text-xs font-medium outline-none cursor-pointer"
          >
            {PROFILES.map((p) => (
              <option key={p.id} value={p.id} className="bg-stone-900 text-stone-100">
                {p.name}
              </option>
            ))}
          </select>
        </div>

        <div className="flex items-center gap-1 shrink-0">
          {neighbor && (
            <button
              onClick={() => onRelayToNeighbor(pane.id, neighbor.id, 'review')}
              style={{ color: 'var(--fg-muted)' }}
              className="px-2 py-0.5 rounded text-[11px] hover:bg-black/5 dark:hover:bg-white/5 flex items-center gap-1 transition cursor-pointer"
              title="转交隔壁审查"
            >
              <Send className="w-2.5 h-2.5" />
              转交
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
