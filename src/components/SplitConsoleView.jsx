import React, { useState } from 'react';
import TerminalPane, { PROFILES } from './TerminalPane.jsx';
import {
  Plus,
  Columns2,
  Columns3,
  Grid2x2,
  Square,
  Send,
  GitCompareArrows,
  Sparkles,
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
      title: '双模协同 (Claude × Codex)',
      panes: [
        { id: 'pane-1', profileId: 'claude', nonce: 1 },
        { id: 'pane-2', profileId: 'codex', nonce: 1 },
      ],
    },
    {
      id: 'tab-2',
      title: '三模会诊 (Claude·Codex·Gemini)',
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

  const isFrosted = theme === 'frosted';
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
        title: `协同工作组 #${prev.length + 1}`,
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
      showToast('请至少勾选一个目标分屏终端');
      return;
    }
    const res = await window.agentdock?.broadcastPrompt?.(targets, text);
    if (!customPrompt) setComposerText('');
    showToast(`已脱敏并同步派发至 ${res?.sent || targets.length} 个 AI 终端`);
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

  return (
    <div className="flex-1 flex flex-col min-w-0 min-h-0 p-3.5 gap-3">
      {/* Workspace Tabs + Split Grid Switcher */}
      <div className="flex items-center justify-between gap-3 shrink-0">
        <div className="flex items-center gap-1.5 overflow-x-auto [scrollbar-width:none] [&::-webkit-scrollbar]:hidden">
          {tabs.map((tab) => {
            const active = tab.id === activeTab.id;
            return (
              <button
                key={tab.id}
                onClick={() => setActiveTabId(tab.id)}
                style={{
                  background: active ? 'var(--bg-surface)' : 'transparent',
                  borderColor: active ? 'var(--border-strong)' : 'transparent',
                  color: active ? 'var(--fg-primary)' : 'var(--fg-muted)',
                }}
                className="px-3 py-1.5 rounded-xl border text-xs font-semibold flex items-center gap-2 transition cursor-pointer shrink-0"
              >
                <span>{tab.title}</span>
                <span
                  style={{ background: 'var(--bg-pill)', color: 'var(--fg-secondary)' }}
                  className="px-1.5 py-0.2 rounded-md text-[10px] font-mono"
                >
                  {tab.panes.length}窗
                </span>
              </button>
            );
          })}
          <button
            onClick={addNewTab}
            style={{ background: 'var(--bg-pill)', color: 'var(--fg-secondary)', borderColor: 'var(--border-subtle)' }}
            className="w-7 h-7 rounded-xl border flex items-center justify-center hover:opacity-80 transition cursor-pointer shrink-0"
            title="新建多模型分屏标签组"
          >
            <Plus className="w-3.5 h-3.5" />
          </button>
        </div>

        {/* Right: Workspace Dir + 1/2/3/4 Split Layout Controls */}
        <div className="flex items-center gap-2 shrink-0">
          <button
            onClick={onPickWorkspace}
            style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
            className="px-2.5 py-1 rounded-xl border text-[11px] font-mono flex items-center gap-1.5 max-w-[240px] truncate hover:opacity-80 cursor-pointer"
            title="切换所有分屏共享的工程目录"
          >
            <FolderGit2 className="w-3.5 h-3.5 shrink-0 text-blue-500" />
            <span className="truncate">{settings?.workspaceDir || '选择工作目录'}</span>
            {snapshot?.git?.branch && (
              <span className="text-emerald-500 font-semibold shrink-0">({snapshot.git.branch})</span>
            )}
          </button>

          <div
            style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
            className="p-0.5 rounded-xl border flex items-center gap-0.5"
          >
            {[
              { n: 1, icon: Square, tip: '单屏专注' },
              { n: 2, icon: Columns2, tip: '左右双分屏 (Claude × Codex)' },
              { n: 3, icon: Columns3, tip: '三分屏黄金三角 (Claude × Codex × Gemini)' },
              { n: 4, icon: Grid2x2, tip: '四宫格全开矩阵' },
            ].map(({ n, icon: Icon, tip }) => {
              const active = panes.length === n;
              return (
                <button
                  key={n}
                  onClick={() => setPaneCountLayout(n)}
                  style={{
                    background: active ? 'var(--bg-pill-hover)' : 'transparent',
                    color: active ? 'var(--fg-primary)' : 'var(--fg-muted)',
                  }}
                  className="p-1.5 rounded-lg transition cursor-pointer"
                  title={tip}
                >
                  <Icon className="w-3.5 h-3.5" />
                </button>
              );
            })}
          </div>
        </div>
      </div>

      {/* Live Multi-Pane Split Terminal Matrix */}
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

      {/* Bottom Khazix Unified Broadcast & Cross-Review Orchestrator Bar */}
      <div
        style={{
          background: 'var(--bg-surface)',
          borderColor: 'var(--border-subtle)',
        }}
        className="rounded-2xl border p-2.5 flex flex-col gap-2 shrink-0 shadow-sm"
      >
        <div className="flex items-center justify-between gap-2 flex-wrap">
          {/* Target Pane Toggles */}
          <div className="flex items-center gap-1.5 flex-wrap">
            <span style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-medium mr-1">
              群发目标:
            </span>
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
                    borderColor: checked ? 'var(--border-strong)' : 'var(--border-subtle)',
                    color: checked ? 'var(--fg-primary)' : 'var(--fg-muted)',
                  }}
                  className="px-2.5 py-0.5 rounded-full border text-[11px] font-medium flex items-center gap-1.5 transition cursor-pointer"
                >
                  <span
                    style={{ background: checked ? prof.dot : '#64748b' }}
                    className="w-1.5 h-1.5 rounded-full"
                  />
                  P{idx + 1}: {prof.name}
                </button>
              );
            })}
          </div>

          {/* One-Click Khazix Collaboration Workflows */}
          {panes.length >= 2 && (
            <div className="flex items-center gap-1.5">
              <button
                onClick={() => handleRelay(panes[0].id, panes[1].id, 'implement')}
                style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
                className="px-2.5 py-1 rounded-full border text-[11px] font-medium flex items-center gap-1 hover:opacity-80 transition cursor-pointer"
                title="卡兹克协同流：让 P1 主脑规划好后，一键将规划摘要与目录状态派给 P2 落地写代码"
              >
                <Sparkles className="w-3 h-3 text-amber-500" />
                P1 规划 → P2 执行编码
              </button>
              <button
                onClick={() => handleRelay(panes[0].id, panes[1].id, 'review')}
                style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
                className="px-2.5 py-1 rounded-full border text-[11px] font-medium flex items-center gap-1 hover:opacity-80 transition cursor-pointer"
                title="对抗性交叉审查：把 P1 刚改完的输出与 Git Diff 发给 P2 挑刺找 Bug"
              >
                <GitCompareArrows className="w-3 h-3 text-blue-500" />
                P1 产出 → P2 严苛审查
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
            placeholder="在此输入统一指令，回车一键向勾选的多个 AI 终端同步派单（自动本地脱敏密钥与隐私）..."
            style={{
              background: 'var(--bg-canvas)',
              borderColor: 'var(--border-subtle)',
              color: 'var(--fg-primary)',
            }}
            className="flex-1 h-9 px-3.5 rounded-xl border text-xs outline-none focus:border-blue-500/60 transition"
          />
          <button
            onClick={() => handleBroadcast()}
            style={{
              background: isFrosted ? '#18181b' : '#3b82f6',
              color: '#ffffff',
            }}
            className="h-9 px-4 rounded-xl text-xs font-semibold flex items-center gap-1.5 hover:opacity-90 transition cursor-pointer shrink-0"
          >
            <Send className="w-3.5 h-3.5" />
            同步群发
          </button>
        </div>
      </div>
    </div>
  );
}
