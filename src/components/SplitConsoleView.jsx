import React, { useState } from 'react';
import TerminalPane, { PROFILES } from './TerminalPane.jsx';
import {
  Plus,
  Columns2,
  Columns3,
  Grid2x2,
  Square,
  Send,
  FolderGit2,
} from 'lucide-react';

let paneSeq = 10;

export default function SplitConsoleView({
  theme,
  snapshot,
  settings,
  onPickWorkspace,
  showToast,
}) {
  const [tabs, setTabs] = useState([
    {
      id: 'tab-1',
      title: '双栏 · Claude × Codex',
      panes: [
        { id: 'pane-1', profileId: 'claude', nonce: 1 },
        { id: 'pane-2', profileId: 'codex', nonce: 1 },
      ],
    },
    {
      id: 'tab-2',
      title: '三栏 · Claude · Codex · Gemini',
      panes: [
        { id: 'pane-3', profileId: 'claude', nonce: 1 },
        { id: 'pane-4', profileId: 'codex', nonce: 1 },
        { id: 'pane-5', profileId: 'gemini', nonce: 1 },
      ],
    },
  ]);
  const [activeTabId, setActiveTabId] = useState('tab-1');
  const [composerText, setComposerText] = useState('');
  const [selectedTargets, setSelectedTargets] = useState({});

  const activeTab = tabs.find((t) => t.id === activeTabId) || tabs[0];
  const panes = activeTab.panes;

  const isTargetChecked = (paneId) => selectedTargets[paneId] !== false;

  const setPaneCountLayout = (count) => {
    setTabs((prev) =>
      prev.map((t) => {
        if (t.id !== activeTab.id) return t;
        const nextPanes = [...t.panes];
        const defaults = ['claude', 'codex', 'gemini', 'shell'];
        while (nextPanes.length < count) {
          paneSeq++;
          nextPanes.push({
            id: `pane-${paneSeq}`,
            profileId: defaults[nextPanes.length % defaults.length],
            nonce: 1,
          });
        }
        return { ...t, panes: nextPanes.slice(0, count) };
      })
    );
  };

  const addNewTab = () => {
    paneSeq += 2;
    const id = `tab-${Date.now()}`;
    setTabs((prev) => [
      ...prev,
      {
        id,
        title: `工作组 ${prev.length + 1}`,
        panes: [
          { id: `pane-${paneSeq - 1}`, profileId: 'claude', nonce: 1 },
          { id: `pane-${paneSeq}`, profileId: 'codex', nonce: 1 },
        ],
      },
    ]);
    setActiveTabId(id);
  };

  const handleChangeProfile = (paneId, nextProfileId, forceRestart = false) => {
    setTabs((prev) =>
      prev.map((t) =>
        t.id !== activeTab.id
          ? t
          : {
              ...t,
              panes: t.panes.map((p) =>
                p.id === paneId
                  ? {
                      ...p,
                      profileId: nextProfileId,
                      nonce: forceRestart ? p.nonce + 1 : p.nonce,
                    }
                  : p
              ),
            }
      )
    );
  };

  const handleClosePane = (paneId) => {
    setTabs((prev) =>
      prev.map((t) =>
        t.id !== activeTab.id || t.panes.length <= 1
          ? t
          : { ...t, panes: t.panes.filter((p) => p.id !== paneId) }
      )
    );
  };

  const handleBroadcast = async (customPrompt) => {
    const text = (customPrompt ?? composerText).trim();
    if (!text) return;
    const targets = panes.filter((p) => isTargetChecked(p.id)).map((p) => p.id);
    if (targets.length === 0) {
      showToast('请至少选择一个目标分屏');
      return;
    }
    const res = await window.agentdock?.broadcastPrompt?.(targets, text);
    if (!customPrompt) setComposerText('');
    showToast(`已发送至 ${res?.sent || targets.length} 个终端`);
  };

  const handleRelay = async (fromPaneId, toPaneId, mode = 'review') => {
    const res = await window.agentdock?.relayPanes?.({ fromPaneId, toPaneId, mode });
    if (res?.message) showToast(res.message);
  };

  const gridClass =
    panes.length === 1
      ? 'grid-cols-1 grid-rows-1'
      : panes.length === 2
        ? 'grid-cols-2 grid-rows-1'
        : panes.length === 3
          ? 'grid-cols-3 grid-rows-1'
          : 'grid-cols-2 grid-rows-2';

  const shortDir = settings?.workspaceDir ? settings.workspaceDir.split(/[\\/]/).slice(-2).join('/') : '选择目录';

  return (
    <div className="flex-1 flex flex-col min-w-0 min-h-0 px-5 py-4 gap-3.5">
      {/* Clean Top Bar: Tabs + Folder + Layout Icons */}
      <div className="flex items-center justify-between gap-3 shrink-0">
        <div className="flex items-center gap-1 overflow-x-auto [scrollbar-width:none] [&::-webkit-scrollbar]:hidden">
          {tabs.map((tab) => {
            const active = tab.id === activeTab.id;
            return (
              <button
                key={tab.id}
                onClick={() => setActiveTabId(tab.id)}
                style={{
                  background: active ? 'var(--bg-surface)' : 'transparent',
                  borderColor: active ? 'var(--border-subtle)' : 'transparent',
                  color: active ? 'var(--fg-primary)' : 'var(--fg-muted)',
                }}
                className="px-3 py-1 rounded-md border text-xs font-medium transition cursor-pointer shrink-0"
              >
                {tab.title}
              </button>
            );
          })}
          <button
            onClick={addNewTab}
            style={{ color: 'var(--fg-muted)' }}
            className="w-7 h-7 rounded-md flex items-center justify-center hover:bg-black/5 dark:hover:bg-white/5 transition cursor-pointer shrink-0"
            title="新建工作组"
          >
            <Plus className="w-3.5 h-3.5" />
          </button>
        </div>

        <div className="flex items-center gap-2 shrink-0">
          <button
            onClick={onPickWorkspace}
            style={{ color: 'var(--fg-secondary)' }}
            className="px-2.5 py-1 rounded-md text-xs font-mono flex items-center gap-1.5 max-w-[220px] truncate hover:bg-black/5 dark:hover:bg-white/5 cursor-pointer"
            title={settings?.workspaceDir || '切换工程目录'}
          >
            <FolderGit2 className="w-3.5 h-3.5 shrink-0 opacity-70" />
            <span className="truncate">{shortDir}</span>
          </button>

          <div
            style={{ background: 'var(--bg-pill)' }}
            className="p-0.5 rounded-md flex items-center gap-0.5"
          >
            {[
              { n: 1, icon: Square, tip: '单栏' },
              { n: 2, icon: Columns2, tip: '双栏' },
              { n: 3, icon: Columns3, tip: '三栏' },
              { n: 4, icon: Grid2x2, tip: '四宫格' },
            ].map(({ n, icon: Icon, tip }) => {
              const active = panes.length === n;
              return (
                <button
                  key={n}
                  onClick={() => setPaneCountLayout(n)}
                  style={{
                    background: active ? 'var(--bg-surface)' : 'transparent',
                    color: active ? 'var(--fg-primary)' : 'var(--fg-muted)',
                  }}
                  className="p-1.5 rounded transition cursor-pointer"
                  title={tip}
                >
                  <Icon className="w-3.5 h-3.5" />
                </button>
              );
            })}
          </div>
        </div>
      </div>

      {/* Multi-Pane Terminal Matrix */}
      <div className={`flex-1 grid ${gridClass} gap-3 min-h-0 min-w-0`}>
        {panes.map((p) => (
          <TerminalPane
            key={p.id}
            pane={p}
            theme={theme}
            allPanes={panes}
            onChangeProfile={handleChangeProfile}
            onRelayToNeighbor={handleRelay}
            onClosePane={handleClosePane}
          />
        ))}
      </div>

      {/* Clean Minimalist Broadcast Composer */}
      <div
        style={{
          background: 'var(--bg-surface)',
          borderColor: 'var(--border-subtle)',
        }}
        className="rounded-lg border px-3 py-2 flex flex-col gap-2 shrink-0"
      >
        <div className="flex items-center justify-between gap-2 flex-wrap">
          <div className="flex items-center gap-1.5 flex-wrap">
            {panes.map((p, idx) => {
              const prof = PROFILES.find((x) => x.id === p.profileId) || PROFILES[0];
              const checked = isTargetChecked(p.id);
              return (
                <button
                  key={p.id}
                  onClick={() =>
                    setSelectedTargets((prev) => ({ ...prev, [p.id]: !isTargetChecked(p.id) }))
                  }
                  style={{
                    background: checked ? 'var(--bg-pill-hover)' : 'transparent',
                    color: checked ? 'var(--fg-primary)' : 'var(--fg-muted)',
                  }}
                  className="px-2 py-0.5 rounded text-[11px] font-medium flex items-center gap-1.5 transition cursor-pointer"
                >
                  <span
                    style={{ background: checked ? prof.dot : 'var(--border-strong)' }}
                    className="w-1.5 h-1.5 rounded-full"
                  />
                  P{idx + 1} {prof.name}
                </button>
              );
            })}
          </div>

          {panes.length >= 2 && (
            <div className="flex items-center gap-2 text-[11px]" style={{ color: 'var(--fg-secondary)' }}>
              <button
                onClick={() => handleRelay(panes[0].id, panes[1].id, 'implement')}
                className="px-2 py-0.5 rounded hover:bg-black/5 dark:hover:bg-white/5 transition cursor-pointer"
              >
                P1 方案 → P2 实现
              </button>
              <button
                onClick={() => handleRelay(panes[0].id, panes[1].id, 'review')}
                className="px-2 py-0.5 rounded hover:bg-black/5 dark:hover:bg-white/5 transition cursor-pointer"
              >
                P1 改动 → P2 审查
              </button>
            </div>
          )}
        </div>

        <div className="flex items-center gap-2">
          <input
            type="text"
            value={composerText}
            onChange={(e) => setComposerText(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault();
                handleBroadcast();
              }
            }}
            placeholder="输入指令，回车同步发送至已勾选终端..."
            style={{ color: 'var(--fg-primary)' }}
            className="flex-1 h-8 px-1 bg-transparent text-xs outline-none"
          />
          <button
            onClick={() => handleBroadcast()}
            style={{
              background: 'var(--btn-ink-bg)',
              color: 'var(--btn-ink-fg)',
            }}
            className="h-8 px-3.5 rounded-md text-xs font-medium flex items-center gap-1.5 hover:opacity-90 transition cursor-pointer shrink-0"
          >
            <Send className="w-3 h-3" />
            发送
          </button>
        </div>
      </div>
    </div>
  );
}
