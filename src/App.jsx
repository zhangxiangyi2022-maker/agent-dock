import React, { useEffect, useState } from 'react';
import DynamicIsland from './components/DynamicIsland.jsx';
import SplitConsoleView from './components/SplitConsoleView.jsx';
import CdpStudioView from './components/CdpStudioView.jsx';
import QuotaLedgerView from './components/QuotaLedgerView.jsx';
import EcosystemSettingsView from './components/EcosystemSettingsView.jsx';
import {
  TerminalSquare,
  Wand2,
  BarChart3,
  Settings2,
  Sun,
  Moon,
  Minus,
  Square,
  X,
  Eye,
  EyeOff,
} from 'lucide-react';

const TAB_TITLES = {
  console: '分屏终端',
  beautifier: '应用美化',
  quotas: '用量统计',
  settings: '同步与设置',
};

export default function App() {
  const isIslandWindow = new URLSearchParams(window.location.search).get('window') === 'island';

  const [settings, setSettings] = useState({ theme: 'frosted', islandVisible: true });
  const [snapshot, setSnapshot] = useState({ engines: [], sessions: [], ledger: {} });
  const [preloadedCdp, setPreloadedCdp] = useState({ scan: null, wallpapers: null });
  const [activeTab, setActiveTab] = useState('console');
  const [showAllSidebarEngines, setShowAllSidebarEngines] = useState(false);
  const [toast, setToast] = useState('');

  const showToast = (msg) => {
    setToast(msg);
    setTimeout(() => setToast((cur) => (cur === msg ? '' : cur)), 2400);
  };

  const refreshData = async () => {
    const [s, snap, cdpScan, wps] = await Promise.all([
      window.agentdock?.getSettings?.(),
      window.agentdock?.getSnapshot?.(),
      isIslandWindow ? null : window.agentdock?.scanCdpApps?.(),
      isIslandWindow ? null : window.agentdock?.listWallpapers?.(),
    ]);
    if (s) setSettings(s);
    if (snap) setSnapshot(snap);
    if (cdpScan || Array.isArray(wps)) {
      setPreloadedCdp({ scan: cdpScan || null, wallpapers: Array.isArray(wps) ? wps : null });
    }
  };

  useEffect(() => {
    refreshData();
    const timer = setInterval(async () => {
      if (document.hidden) return;
      const snap = await window.agentdock?.getSnapshot?.();
      if (snap) setSnapshot(snap);
    }, 10000);

    const offSettings = window.agentdock?.onSettingsChanged?.((next) => {
      if (next) setSettings(next);
    });
    const offTab = window.agentdock?.onSwitchTab?.((tab) => {
      if (tab) setActiveTab(tab);
    });

    return () => {
      clearInterval(timer);
      if (offSettings) offSettings();
      if (offTab) offTab();
    };
  }, []);

  useEffect(() => {
    document.documentElement.setAttribute('data-theme', settings?.theme || 'frosted');
  }, [settings?.theme]);

  // Optimistic update so theme & toggle clicks respond in 0ms
  const updateSettings = async (patch) => {
    setSettings((prev) => ({
      ...prev,
      ...patch,
      cdp: patch.cdp ? { ...(prev.cdp || {}), ...patch.cdp } : prev.cdp,
    }));
    const next = await window.agentdock?.updateSettings?.(patch);
    if (next) setSettings(next);
  };

  const toggleTheme = () => {
    const nextTheme = settings?.theme === 'swiss' ? 'frosted' : 'swiss';
    updateSettings({ theme: nextTheme });
  };

  if (isIslandWindow) {
    return (
      <DynamicIsland
        snapshot={snapshot}
        settings={settings}
        onToggleTheme={toggleTheme}
      />
    );
  }

  const isFrosted = settings?.theme !== 'swiss';
  const allEngines = snapshot?.engines || [];
  const activeEngines = allEngines.filter((e) => e.isActive);
  const idleHiddenCount = Math.max(0, allEngines.length - activeEngines.length);
  const sidebarEngines = showAllSidebarEngines ? allEngines.filter((e) => e.available) : activeEngines;

  const handleCopySessionHandoff = async (sess) => {
    const res = await window.agentdock?.buildHandoff?.(sess.id, '');
    if (res?.text) {
      await window.agentdock?.copyText?.(res.text);
      showToast(`已复制 ${sess.engine.toUpperCase()} 接管单`);
    }
  };

  const handlePickWorkspace = async () => {
    const dir = await window.agentdock?.pickDirectory?.();
    if (dir) {
      showToast(`工作目录: ${dir.split(/[\\/]/).pop()}`);
      refreshData();
    }
  };

  return (
    <div
      style={{
        background: 'var(--bg-canvas)',
        color: 'var(--fg-primary)',
      }}
      className="w-full h-full flex overflow-hidden"
    >
      {/* Clean Editorial Left Sidebar */}
      <aside
        style={{
          background: 'var(--bg-sidebar)',
          borderColor: 'var(--border-subtle)',
        }}
        className="w-[224px] shrink-0 border-r flex flex-col justify-between select-none"
      >
        <div className="flex flex-col min-h-0">
          {/* Minimalist Brand Header */}
          <div className="drag-region h-12 px-5 flex items-center gap-2.5 shrink-0">
            <img
              src="./icon.png"
              alt="AgentDock"
              className="w-4 h-4 rounded-sm"
              onError={(e) => (e.currentTarget.style.display = 'none')}
            />
            <span className="text-[13px] font-semibold tracking-tight">AgentDock</span>
          </div>

          {/* Clean Navigation (Zero Badges) */}
          <nav className="px-3 flex flex-col gap-0.5 shrink-0">
            {[
              { id: 'console', label: '分屏终端', icon: TerminalSquare },
              { id: 'beautifier', label: '应用美化', icon: Wand2 },
              { id: 'quotas', label: '用量统计', icon: BarChart3 },
              { id: 'settings', label: '同步与设置', icon: Settings2 },
            ].map(({ id, label, icon: Icon }) => {
              const active = activeTab === id;
              return (
                <button
                  key={id}
                  onClick={() => setActiveTab(id)}
                  style={{
                    background: active ? 'var(--bg-pill-hover)' : 'transparent',
                    color: active ? 'var(--fg-primary)' : 'var(--fg-secondary)',
                  }}
                  className={`w-full px-3 py-2 rounded-lg text-xs flex items-center gap-2.5 transition cursor-pointer ${
                    active ? 'font-semibold' : 'font-normal hover:bg-black/3 dark:hover:bg-white/3'
                  }`}
                >
                  <Icon className="w-3.5 h-3.5 opacity-80" />
                  {label}
                </button>
              );
            })}
          </nav>

          {/* Compact 5h Quota Bars */}
          <div className="px-5 pt-5 pb-3 flex flex-col gap-2.5 shrink-0">
            <span style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-medium">
              5h 剩余额度
            </span>

            {sidebarEngines.map((eng) => {
              const warn = eng.remainingPercent <= 20;
              return (
                <div key={eng.id} className="flex flex-col gap-1">
                  <div className="flex items-center justify-between text-[11px]">
                    <span className="font-medium flex items-center gap-1.5">
                      <span
                        style={{
                          background: warn ? 'var(--accent)' : eng.isRunning ? '#2e7d5b' : 'var(--fg-muted)',
                        }}
                        className="w-1.5 h-1.5 rounded-full"
                      />
                      {eng.shortName}
                    </span>
                    <span
                      style={{ color: warn ? 'var(--accent)' : 'var(--fg-muted)' }}
                      className="font-mono tabular-nums text-[10px]"
                    >
                      {eng.remainingPercent}%
                    </span>
                  </div>
                  <div className="relative h-1.5 flex items-center">
                    <div
                      style={{ background: 'var(--bar-track)' }}
                      className="w-full h-[3px] rounded-full overflow-hidden"
                    >
                      <div
                        style={{
                          width: `${Math.max(3, eng.remainingPercent)}%`,
                          background: warn ? 'var(--accent)' : 'var(--bar-fill)',
                        }}
                        className="h-full rounded-full"
                      />
                    </div>
                    <div
                      style={{
                        left: `${Math.min(97, Math.max(3, (eng.timeLeftFrac || 0.5) * 100))}%`,
                        background: 'var(--bar-tick)',
                      }}
                      className="absolute top-0 w-[1px] h-1.5"
                    />
                  </div>
                </div>
              );
            })}

            {(idleHiddenCount > 0 || showAllSidebarEngines) && (
              <button
                onClick={() => setShowAllSidebarEngines(!showAllSidebarEngines)}
                style={{ color: 'var(--fg-muted)' }}
                className="text-left text-[11px] hover:underline cursor-pointer pt-0.5"
              >
                {showAllSidebarEngines ? '收起待命模型' : `展开未活跃 (${idleHiddenCount})`}
              </button>
            )}
          </div>

          <div style={{ background: 'var(--border-subtle)' }} className="h-px mx-5 my-1 shrink-0" />

          {/* Clean Recent Sessions List (No Card-in-Card Boxes) */}
          <div className="px-3 py-2 flex flex-col min-h-0 flex-1">
            <div style={{ color: 'var(--fg-muted)' }} className="px-2 text-[11px] font-medium mb-1.5 shrink-0">
              最近会话
            </div>
            <div className="flex-1 overflow-y-auto flex flex-col gap-0.5 pr-0.5">
              {(snapshot?.sessions || []).slice(0, 14).map((sess) => (
                <button
                  key={sess.id}
                  onClick={() => handleCopySessionHandoff(sess)}
                  className="text-left px-2 py-1.5 rounded-md hover:bg-black/4 dark:hover:bg-white/5 transition group cursor-pointer"
                  title="点击复制脱敏接管单"
                >
                  <div className="flex items-center justify-between gap-1.5">
                    <span className="text-[11px] truncate" style={{ color: 'var(--fg-primary)' }}>
                      {sess.title}
                    </span>
                    <span
                      style={{ color: 'var(--fg-muted)' }}
                      className="text-[9px] font-mono uppercase shrink-0"
                    >
                      {sess.engine}
                    </span>
                  </div>
                </button>
              ))}
            </div>
          </div>
        </div>

        <div
          style={{ borderColor: 'var(--border-subtle)', color: 'var(--fg-muted)' }}
          className="px-5 py-2.5 border-t text-[11px] flex items-center justify-between shrink-0"
        >
          <span>灵动岛快捷键</span>
          <span className="font-mono text-[10px]">Alt+Shift+A</span>
        </div>
      </aside>

      {/* Main Content Area */}
      <div className="flex-1 flex flex-col min-w-0 min-h-0">
        {/* Clean Top Window Header */}
        <header
          style={{ borderColor: 'var(--border-subtle)' }}
          className="drag-region h-12 px-6 border-b flex items-center justify-between gap-3 shrink-0"
        >
          <span className="text-[13px] font-semibold">{TAB_TITLES[activeTab] || '分屏终端'}</span>

          <div className="no-drag flex items-center gap-2">
            <button
              onClick={() => updateSettings({ islandVisible: !settings?.islandVisible })}
              style={{
                background: settings?.islandVisible ? 'var(--bg-pill)' : 'transparent',
                color: settings?.islandVisible ? 'var(--fg-primary)' : 'var(--fg-muted)',
              }}
              className="px-2.5 py-1 rounded-md text-xs flex items-center gap-1.5 hover:bg-black/5 dark:hover:bg-white/5 transition cursor-pointer"
            >
              {settings?.islandVisible ? <Eye className="w-3.5 h-3.5" /> : <EyeOff className="w-3.5 h-3.5" />}
              {settings?.islandVisible ? '灵动岛已开启' : '灵动岛已隐藏'}
            </button>

            <button
              onClick={toggleTheme}
              style={{ color: 'var(--fg-secondary)' }}
              className="w-7 h-7 rounded-md flex items-center justify-center hover:bg-black/5 dark:hover:bg-white/10 transition cursor-pointer"
              title={isFrosted ? '切换为哑光墨黑' : '切换为暖白纸感'}
            >
              {isFrosted ? <Moon className="w-3.5 h-3.5" /> : <Sun className="w-3.5 h-3.5" />}
            </button>

            {navigator.userAgent.includes('Electron') && (
              <>
                <div style={{ background: 'var(--border-subtle)' }} className="w-px h-3.5 mx-1" />
                <button
                  onClick={() => window.agentdock?.windowControl?.('minimize')}
                  style={{ color: 'var(--fg-secondary)' }}
                  className="w-7 h-7 rounded-md flex items-center justify-center hover:bg-black/5 dark:hover:bg-white/10 cursor-pointer"
                >
                  <Minus className="w-3.5 h-3.5" />
                </button>
                <button
                  onClick={() => window.agentdock?.windowControl?.('maximize')}
                  style={{ color: 'var(--fg-secondary)' }}
                  className="w-7 h-7 rounded-md flex items-center justify-center hover:bg-black/5 dark:hover:bg-white/10 cursor-pointer"
                >
                  <Square className="w-3 h-3" />
                </button>
                <button
                  onClick={() => window.agentdock?.windowControl?.('close')}
                  style={{ color: 'var(--fg-secondary)' }}
                  className="w-7 h-7 rounded-md flex items-center justify-center hover:bg-stone-800 hover:text-white transition cursor-pointer"
                >
                  <X className="w-4 h-4" />
                </button>
              </>
            )}
          </div>
        </header>

        <div className={activeTab === 'console' ? 'flex-1 flex min-h-0 min-w-0' : 'hidden'}>
          <SplitConsoleView
            theme={settings?.theme || 'frosted'}
            snapshot={snapshot}
            settings={settings}
            onPickWorkspace={handlePickWorkspace}
            showToast={showToast}
          />
        </div>
        {activeTab === 'beautifier' && (
          <CdpStudioView
            settings={settings}
            onUpdateSettings={updateSettings}
            showToast={showToast}
            initialScan={preloadedCdp.scan}
            initialWallpapers={preloadedCdp.wallpapers}
          />
        )}
        {activeTab === 'quotas' && <QuotaLedgerView snapshot={snapshot} showToast={showToast} />}
        {activeTab === 'settings' && (
          <EcosystemSettingsView
            snapshot={snapshot}
            settings={settings}
            onUpdateSettings={updateSettings}
            onPickWorkspace={handlePickWorkspace}
            showToast={showToast}
          />
        )}
      </div>

      {toast && (
        <div
          style={{ background: 'var(--btn-ink-bg)', color: 'var(--btn-ink-fg)' }}
          className="fixed bottom-5 right-6 z-50 px-3.5 py-2 rounded-lg text-xs font-medium shadow-md"
        >
          {toast}
        </div>
      )}
    </div>
  );
}
