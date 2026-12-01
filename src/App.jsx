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
  Copy,
  Sparkles,
  Eye,
  EyeOff,
} from 'lucide-react';

export default function App() {
  const isIslandWindow = new URLSearchParams(window.location.search).get('window') === 'island';

  const [settings, setSettings] = useState({ theme: 'swiss', islandVisible: true });
  const [snapshot, setSnapshot] = useState({ engines: [], sessions: [], ledger: {} });
  const [preloadedCdp, setPreloadedCdp] = useState({ scan: null, wallpapers: null });
  const [activeTab, setActiveTab] = useState('console'); // console | beautifier | quotas
  const [showAllSidebarEngines, setShowAllSidebarEngines] = useState(false);
  const [toast, setToast] = useState('');

  const showToast = (msg) => {
    setToast(msg);
    setTimeout(() => setToast((cur) => (cur === msg ? '' : cur)), 2800);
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
      const snap = await window.agentdock?.getSnapshot?.();
      if (snap) setSnapshot(snap);
    }, 5000);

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
    document.documentElement.setAttribute('data-theme', settings?.theme || 'swiss');
  }, [settings?.theme]);

  const updateSettings = async (patch) => {
    const next = await window.agentdock?.updateSettings?.(patch);
    if (next) setSettings(next);
  };

  const toggleTheme = () => {
    const nextTheme = settings?.theme === 'frosted' ? 'swiss' : 'frosted';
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

  const isFrosted = settings?.theme === 'frosted';
  const allEngines = snapshot?.engines || [];
  const activeEngines = allEngines.filter((e) => e.isActive);
  const idleHiddenCount = Math.max(0, allEngines.length - activeEngines.length);
  const sidebarEngines = showAllSidebarEngines ? allEngines.filter((e) => e.available) : activeEngines;

  const handleCopySessionHandoff = async (sess) => {
    const res = await window.agentdock?.buildHandoff?.(sess.id, '');
    if (res?.text) {
      await window.agentdock?.copyText?.(res.text);
      showToast(`已脱敏复制 [${sess.engine.toUpperCase()}] 会话接管包，可直接贴入右侧任意终端`);
    }
  };

  const handlePickWorkspace = async () => {
    const dir = await window.agentdock?.pickDirectory?.();
    if (dir) {
      showToast(`已切换共享工程目录: ${dir}`);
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
      {/* Left Unified Control Sidebar */}
      <aside
        style={{
          background: 'var(--bg-sidebar)',
          borderColor: 'var(--border-subtle)',
        }}
        className="w-[248px] shrink-0 border-r flex flex-col justify-between select-none"
      >
        <div className="flex flex-col min-h-0">
          {/* Brand Drag Header */}
          <div className="drag-region h-12 px-4 flex items-center justify-between shrink-0">
            <div className="flex items-center gap-2.5">
              <img src="./icon.png" alt="AgentDock" className="w-5 h-5 rounded-md" onError={(e) => (e.currentTarget.style.display = 'none')} />
              <span className="text-sm font-extrabold tracking-tight">AgentDock</span>
            </div>
            <span
              style={{ background: 'var(--bg-pill)', color: 'var(--fg-muted)' }}
              className="px-2 py-0.5 rounded-full text-[10px] font-mono font-semibold"
            >
              v2.0 Electron
            </span>
          </div>

          {/* Primary Mode Navigation */}
          <nav className="px-3 flex flex-col gap-1 shrink-0">
            {[
              { id: 'console', label: '多 AI 分屏总控台', icon: TerminalSquare, badge: 'CLI' },
              { id: 'beautifier', label: 'App 内嵌美化中心', icon: Wand2, badge: 'CDP' },
              { id: 'quotas', label: '模型额度 & 14天战报', icon: BarChart3, badge: '' },
              { id: 'settings', label: '跨端同步 & 设置', icon: Settings2, badge: 'MCP' },
            ].map(({ id, label, icon: Icon, badge }) => {
              const active = activeTab === id;
              return (
                <button
                  key={id}
                  onClick={() => setActiveTab(id)}
                  style={{
                    background: active ? 'var(--bg-surface)' : 'transparent',
                    borderColor: active ? 'var(--border-subtle)' : 'transparent',
                    color: active ? 'var(--fg-primary)' : 'var(--fg-secondary)',
                  }}
                  className="w-full px-3 py-2 rounded-xl border text-xs font-semibold flex items-center justify-between transition cursor-pointer"
                >
                  <span className="flex items-center gap-2.5">
                    <Icon className={`w-4 h-4 ${active ? 'text-blue-500' : ''}`} />
                    {label}
                  </span>
                  {badge && (
                    <span
                      style={{ background: 'var(--bg-pill)', color: 'var(--fg-muted)' }}
                      className="px-1.5 py-0.5 rounded text-[9px] font-mono"
                    >
                      {badge}
                    </span>
                  )}
                </button>
              );
            })}
          </nav>

          {/* Live 5h Quota Radar (Auto-hides idle 0-usage engines!) */}
          <div className="px-4 pt-4 pb-2 flex flex-col gap-2 shrink-0">
            <div className="flex items-center justify-between">
              <span style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-semibold flex items-center gap-1">
                <Sparkles className="w-3 h-3 text-blue-500" />
                活跃额度 (竖线时间基准)
              </span>
            </div>

            {sidebarEngines.map((eng) => {
              const warn = eng.remainingPercent <= 20;
              return (
                <div key={eng.id} className="flex flex-col gap-1">
                  <div className="flex items-center justify-between text-[11px]">
                    <span className="font-semibold flex items-center gap-1.5">
                      <span
                        className={`w-1.5 h-1.5 rounded-full ${
                          warn ? 'bg-amber-500' : eng.isRunning ? 'bg-emerald-500' : 'bg-slate-400'
                        }`}
                      />
                      {eng.shortName}
                    </span>
                    <span
                      style={{ color: warn ? '#f59e0b' : 'var(--fg-secondary)' }}
                      className="font-mono font-bold"
                    >
                      剩 {eng.remainingPercent}%
                    </span>
                  </div>
                  <div className="relative h-2 flex items-center">
                    <div
                      style={{ background: 'var(--bar-track)' }}
                      className="w-full h-1 rounded-full overflow-hidden"
                    >
                      <div
                        style={{
                          width: `${Math.max(3, eng.remainingPercent)}%`,
                          background: warn ? '#f59e0b' : 'var(--bar-fill)',
                        }}
                        className="h-full rounded-full"
                      />
                    </div>
                    <div
                      style={{
                        left: `${Math.min(97, Math.max(3, (eng.timeLeftFrac || 0.5) * 100))}%`,
                        background: 'var(--bar-tick)',
                      }}
                      className="absolute top-0 w-[1.5px] h-2 rounded-full"
                    />
                  </div>
                </div>
              );
            })}

            {(idleHiddenCount > 0 || showAllSidebarEngines) && (
              <button
                onClick={() => setShowAllSidebarEngines(!showAllSidebarEngines)}
                style={{ color: 'var(--fg-muted)' }}
                className="text-left text-[10px] hover:underline cursor-pointer"
              >
                {showAllSidebarEngines ? '收起未启动引擎 ▴' : `+ 已隐藏 ${idleHiddenCount} 个零用量待命引擎`}
              </button>
            )}
          </div>

          <div style={{ background: 'var(--border-subtle)' }} className="h-px mx-4 my-1 shrink-0" />

          {/* Recent Cross-Agent Sessions (Click to copy redacted handoff pack!) */}
          <div className="px-4 py-2 flex flex-col min-h-0 flex-1">
            <span style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-semibold mb-2 shrink-0">
              本机历史会话 (点按复制接管包)
            </span>
            <div className="flex-1 overflow-y-auto flex flex-col gap-1 pr-1">
              {(snapshot?.sessions || []).slice(0, 12).map((s) => (
                <button
                  key={s.id}
                  onClick={() => handleCopySessionHandoff(s)}
                  style={{ background: 'var(--bg-pill)' }}
                  className="group p-2 rounded-xl text-left hover:opacity-85 transition flex flex-col gap-0.5 cursor-pointer shrink-0"
                  title="点击复制脱敏全量接管包"
                >
                  <div className="flex items-center justify-between text-[10px] font-mono">
                    <span className="text-blue-500 font-bold">{s.engine.toUpperCase()}</span>
                    <Copy className="w-3 h-3 opacity-0 group-hover:opacity-80 transition" />
                  </div>
                  <div className="text-[11px] font-medium line-clamp-1">{s.title}</div>
                </button>
              ))}
            </div>
          </div>
        </div>

        {/* Sidebar Footer */}
        <div
          style={{ borderColor: 'var(--border-subtle)', color: 'var(--fg-muted)' }}
          className="px-4 py-2.5 border-t text-[10px] font-mono flex items-center justify-between shrink-0"
        >
          <span>Alt+Shift+A 唤起灵动岛</span>
          <span>零 PowerShell</span>
        </div>
      </aside>

      {/* Main Content Area */}
      <div className="flex-1 flex flex-col min-w-0 min-h-0">
        {/* Sleek Frameless Custom Titlebar */}
        <header
          style={{ borderColor: 'var(--border-subtle)' }}
          className="drag-region h-12 px-4 border-b flex items-center justify-between shrink-0"
        >
          <div className="flex items-center gap-2.5 min-w-0">
            <h1 className="text-sm font-bold truncate">
              {activeTab === 'console'
                ? '多标签 / 多分屏 AI 终端总控台'
                : activeTab === 'beautifier'
                  ? 'App 内部美化与动态壁纸注入中心'
                  : activeTab === 'quotas'
                    ? '5h 模型额度与 14 天消费账单'
                    : '跨端规则同步 · MCP 一键装载 · 引擎预算校准'}
            </h1>
          </div>

          <div className="no-drag flex items-center gap-2">
            {/* Toggle Floating Dynamic Island */}
            <button
              onClick={() => updateSettings({ islandVisible: !settings?.islandVisible })}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
              className="px-2.5 py-1 rounded-full border text-[11px] font-medium flex items-center gap-1.5 hover:opacity-85 transition cursor-pointer"
              title="显示/隐藏桌面悬浮灵动岛"
            >
              {settings?.islandVisible ? <Eye className="w-3.5 h-3.5 text-emerald-500" /> : <EyeOff className="w-3.5 h-3.5" />}
              {settings?.islandVisible ? '灵动岛 · 开' : '灵动岛 · 关'}
            </button>

            {/* Instant Theme Switcher: 液态磨砂 <-> 瑞士精密 */}
            <button
              onClick={toggleTheme}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
              className="px-3 py-1 rounded-full border text-[11px] font-semibold flex items-center gap-1.5 hover:opacity-85 transition cursor-pointer"
              title="一键同步切换总控台与灵动岛主题"
            >
              {isFrosted ? <Sun className="w-3.5 h-3.5 text-amber-500" /> : <Moon className="w-3.5 h-3.5 text-blue-400" />}
              {isFrosted ? '液态磨砂 (浅)' : '瑞士精密 (深)'}
            </button>

            {navigator.userAgent.includes('Electron') && (
              <>
                <div style={{ background: 'var(--border-subtle)' }} className="w-px h-4 mx-1" />

                {/* Window Controls */}
                <button
                  onClick={() => window.agentdock?.windowControl?.('minimize')}
                  style={{ color: 'var(--fg-secondary)' }}
                  className="w-7 h-7 rounded-lg flex items-center justify-center hover:bg-black/5 dark:hover:bg-white/10 cursor-pointer"
                >
                  <Minus className="w-3.5 h-3.5" />
                </button>
                <button
                  onClick={() => window.agentdock?.windowControl?.('maximize')}
                  style={{ color: 'var(--fg-secondary)' }}
                  className="w-7 h-7 rounded-lg flex items-center justify-center hover:bg-black/5 dark:hover:bg-white/10 cursor-pointer"
                >
                  <Square className="w-3 h-3" />
                </button>
                <button
                  onClick={() => window.agentdock?.windowControl?.('close')}
                  style={{ color: 'var(--fg-secondary)' }}
                  className="w-7 h-7 rounded-lg flex items-center justify-center hover:bg-rose-500 hover:text-white transition cursor-pointer"
                >
                  <X className="w-4 h-4" />
                </button>
              </>
            )}
          </div>
        </header>

        {/* Active Workspace View (Keep SplitConsoleView mounted so live PTY terminals never lose state when switching tabs!) */}
        <div className={activeTab === 'console' ? 'flex-1 flex min-h-0 min-w-0' : 'hidden'}>
          <SplitConsoleView
            theme={settings?.theme || 'swiss'}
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
        {activeTab === 'quotas' && (
          <QuotaLedgerView snapshot={snapshot} showToast={showToast} />
        )}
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

      {/* Subtle Floating Toast */}
      {toast && (
        <div className="fixed bottom-5 right-5 z-50 px-4 py-2 rounded-xl bg-zinc-900 text-white text-xs font-medium shadow-xl border border-white/10">
          {toast}
        </div>
      )}
    </div>
  );
}
