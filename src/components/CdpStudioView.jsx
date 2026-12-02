import React, { useEffect, useRef, useState } from 'react';
import {
  RotateCcw,
  RefreshCw,
  Film,
  Image as ImageIcon,
  Check,
  FolderOpen,
  Plus,
} from 'lucide-react';

const INITIAL_SCAN_DATA = {
  themes: [
    { id: 'claude', name: 'Claude 羊皮纸', accent: '#D97757', canvas: '#191918', fg: '#F5F4EF' },
    { id: 'frosted', name: '暖白瓷纸', accent: '#181816', canvas: '#F7F5F0', fg: '#181816' },
    { id: 'obsidian', name: '曜石深灰', accent: '#A8A29E', canvas: '#141413', fg: '#F1F0EC' },
    { id: 'emerald', name: '松烟墨绿', accent: '#4A9B7F', canvas: '#111714', fg: '#ECFDF5' },
    { id: 'nord', name: '北欧雾灰', accent: '#7C98A6', canvas: '#2B3038', fg: '#ECEFF4' },
    { id: 'rosepine', name: '干燥玫瑰', accent: '#D49A96', canvas: '#1C191A', fg: '#EFECE9' },
    { id: 'catppuccin', name: '摩卡深褐', accent: '#C99E7A', canvas: '#1E1B18', fg: '#EDE8E2' },
    { id: 'tokyo', name: '石板夜色', accent: '#8E9AAF', canvas: '#191B20', fg: '#D8DEE9' },
  ],
  apps: [
    { id: 'antigravity', name: 'Antigravity', defaultPort: 9222, installed: false, cdpReady: false },
    { id: 'claude', name: 'Claude', defaultPort: 9223, installed: false, cdpReady: false },
    { id: 'codex', name: 'OpenAI Codex', defaultPort: 9224, installed: false, cdpReady: false },
    { id: 'cursor', name: 'Cursor', defaultPort: 9225, installed: false, cdpReady: false },
    { id: 'windsurf', name: 'Windsurf', defaultPort: 9226, installed: false, cdpReady: false },
    { id: 'trae', name: 'Trae', defaultPort: 9227, installed: false, cdpReady: false },
    { id: 'vscode', name: 'VS Code', defaultPort: 9228, installed: false, cdpReady: false },
  ],
};

const SHORT_APP_NAMES = {
  antigravity: 'Antigravity',
  claude: 'Claude',
  codex: 'OpenAI Codex',
  cursor: 'Cursor',
  windsurf: 'Windsurf',
  trae: 'Trae',
  vscode: 'VS Code',
};

export default function CdpStudioView({ settings, onUpdateSettings, showToast, initialScan, initialWallpapers }) {
  const [scanData, setScanData] = useState(initialScan || INITIAL_SCAN_DATA);
  const [wallpapers, setWallpapers] = useState(initialWallpapers || []);
  const [localCdp, setLocalCdp] = useState(settings?.cdp || {});
  const [showUninstalled, setShowUninstalled] = useState(false);
  const [busy, setBusy] = useState(false);
  const debounceRef = useRef(null);

  useEffect(() => {
    if (settings?.cdp) setLocalCdp(settings.cdp);
  }, [settings?.cdp]);

  const refreshAll = async () => {
    const [s, w] = await Promise.all([
      window.agentdock?.scanCdpApps?.(),
      window.agentdock?.listWallpapers?.(),
    ]);
    if (s) setScanData(s);
    if (Array.isArray(w)) setWallpapers(w);
  };

  useEffect(() => {
    refreshAll();
  }, []);

  const updateCdpField = (patch, autoInject = false) => {
    const nextCdp = { ...localCdp, ...patch };
    setLocalCdp(nextCdp);
    if (debounceRef.current) clearTimeout(debounceRef.current);
    debounceRef.current = setTimeout(async () => {
      await onUpdateSettings({ cdp: nextCdp });
      if (autoInject) {
        const res = await window.agentdock?.injectCdp?.(nextCdp, 'all');
        if (res?.ok) showToast(res.message);
      }
    }, autoInject ? 10 : 60);
  };

  const handleInject = async (appId = 'all') => {
    setBusy(true);
    try {
      const res = await window.agentdock?.injectCdp?.(localCdp, appId);
      showToast(res?.message || '已应用外观');
      await refreshAll();
    } finally {
      setBusy(false);
    }
  };

  const handleRevert = async (appId = 'all') => {
    setBusy(true);
    try {
      const res = await window.agentdock?.revertCdp?.(appId);
      showToast(res?.message || '已还原默认外观');
    } finally {
      setBusy(false);
    }
  };

  const handleLaunchWithCdp = async (appId) => {
    const res = await window.agentdock?.launchAppWithCdp?.(appId);
    showToast(res?.message || '正在启动');
    setTimeout(refreshAll, 2000);
  };

  const handlePickAppExe = async (appId, appName) => {
    const picked = await window.agentdock?.pickAppExe?.(appId);
    if (picked) {
      showToast(`已关联 ${appName}`);
      await refreshAll();
    }
  };

  const handlePickWallpaper = async () => {
    const picked = await window.agentdock?.pickWallpaperFile?.();
    if (picked) {
      showToast(`已选择 ${picked.split(/[\\/]/).pop()}`);
      await refreshAll();
    }
  };

  const apps = scanData.apps || [];
  const installedApps = apps.filter((a) => a.installed);
  const uninstalledApps = apps.filter((a) => !a.installed);
  const visibleApps = showUninstalled ? apps : installedApps;

  return (
    <div className="flex-1 overflow-y-auto">
      <div className="max-w-4xl mx-auto px-8 py-7 flex flex-col gap-8">
        {/* Section 1: Installed Target Apps (Uninstalled Collapsed by Default) */}
        <section className="flex flex-col gap-4">
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-2.5">
              <span className="text-[13px] font-semibold">桌面客户端</span>
              <span style={{ color: 'var(--fg-muted)' }} className="text-xs">
                {installedApps.length} 款已安装
              </span>
              {uninstalledApps.length > 0 && (
                <button
                  onClick={() => setShowUninstalled((v) => !v)}
                  style={{ color: 'var(--fg-muted)' }}
                  className="text-xs hover:underline cursor-pointer ml-1"
                >
                  {showUninstalled ? '收起未安装' : `展开未安装 (${uninstalledApps.length})`}
                </button>
              )}
            </div>

            <div className="flex items-center gap-2">
              <button
                onClick={refreshAll}
                style={{ color: 'var(--fg-muted)' }}
                className="p-1.5 rounded-md hover:bg-black/5 dark:hover:bg-white/5 cursor-pointer"
                title="重新检测运行状态"
              >
                <RefreshCw className="w-3.5 h-3.5" />
              </button>
              <button
                onClick={() => handleRevert('all')}
                disabled={busy}
                style={{ color: 'var(--fg-secondary)' }}
                className="px-2.5 py-1 rounded-md text-xs hover:bg-black/5 dark:hover:bg-white/5 flex items-center gap-1 cursor-pointer"
              >
                <RotateCcw className="w-3 h-3" />
                全部还原
              </button>
              <button
                onClick={() => handleInject('all')}
                disabled={busy}
                style={{ background: 'var(--btn-ink-bg)', color: 'var(--btn-ink-fg)' }}
                className="px-3.5 py-1.5 rounded-md text-xs font-medium hover:opacity-90 transition cursor-pointer"
              >
                应用至全部就绪窗口
              </button>
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3">
            {visibleApps.map((app) => {
              const title = SHORT_APP_NAMES[app.id] || app.name;
              return (
                <div
                  key={app.id}
                  style={{
                    background: app.installed ? 'var(--bg-surface)' : 'transparent',
                    borderColor: 'var(--border-subtle)',
                    opacity: app.installed ? 1 : 0.6,
                  }}
                  className="h-12 px-3.5 rounded-lg border flex items-center justify-between gap-2"
                >
                  <div className="flex items-center gap-2 min-w-0">
                    <span
                      style={{
                        background: app.cdpReady ? '#2e7d5b' : app.installed ? 'var(--fg-muted)' : 'var(--border-strong)',
                      }}
                      className="w-1.5 h-1.5 rounded-full shrink-0"
                    />
                    <span className="text-xs font-medium truncate">{title}</span>
                    {app.cdpReady && (
                      <span style={{ color: '#2e7d5b' }} className="text-[11px] shrink-0">
                        已连接
                      </span>
                    )}
                  </div>

                  <div className="flex items-center gap-1 shrink-0">
                    {app.cdpReady ? (
                      <>
                        <button
                          onClick={() => handleRevert(app.id)}
                          style={{ color: 'var(--fg-muted)' }}
                          className="px-2 py-1 rounded text-[11px] hover:bg-black/5 dark:hover:bg-white/5 cursor-pointer"
                        >
                          还原
                        </button>
                        <button
                          onClick={() => handleInject(app.id)}
                          style={{ background: 'var(--btn-ink-bg)', color: 'var(--btn-ink-fg)' }}
                          className="px-2.5 py-0.5 rounded text-[11px] font-medium cursor-pointer"
                        >
                          应用
                        </button>
                      </>
                    ) : app.installed ? (
                      <button
                        onClick={() => handleLaunchWithCdp(app.id)}
                        style={{ background: 'var(--bg-pill)', color: 'var(--fg-primary)' }}
                        className="px-2.5 py-1 rounded text-[11px] font-medium hover:opacity-80 cursor-pointer"
                      >
                        启动并接入
                      </button>
                    ) : (
                      <button
                        onClick={() => handlePickAppExe(app.id, title)}
                        style={{ color: 'var(--fg-muted)' }}
                        className="px-2 py-1 rounded text-[11px] flex items-center gap-1 hover:bg-black/5 dark:hover:bg-white/5 cursor-pointer"
                      >
                        <FolderOpen className="w-3 h-3" />
                        定位
                      </button>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        </section>

        <hr style={{ borderColor: 'var(--border-subtle)' }} className="border-0 border-t" />

        {/* Section 2: Theme Swatches & Tactile Sliders (No Nested Cards) */}
        <section className="grid grid-cols-1 md:grid-cols-[1.2fr_1fr] gap-8">
          <div className="flex flex-col gap-3.5">
            <span className="text-[13px] font-semibold">主题色板</span>
            <div className="grid grid-cols-2 gap-2.5">
              {(INITIAL_SCAN_DATA.themes || []).map((t) => {
                const sel = (localCdp.preset || 'claude') === t.id;
                return (
                  <button
                    key={t.id}
                    onClick={() => updateCdpField({ preset: t.id }, true)}
                    style={{
                      background: t.canvas,
                      color: t.fg,
                      borderColor: sel ? 'var(--accent)' : 'var(--border-subtle)',
                    }}
                    className="h-11 px-3.5 rounded-lg border flex items-center justify-between text-left transition cursor-pointer"
                  >
                    <div className="flex items-center gap-2">
                      <span style={{ background: t.accent }} className="w-2 h-2 rounded-full" />
                      <span className="text-xs font-medium">{t.name}</span>
                    </div>
                    {sel && <Check className="w-3.5 h-3.5 opacity-80" />}
                  </button>
                );
              })}
            </div>
          </div>

          <div className="flex flex-col gap-4">
            <span className="text-[13px] font-semibold">质感调节</span>
            <div className="flex flex-col gap-4 text-xs">
              <label className="flex flex-col gap-2">
                <div className="flex justify-between">
                  <span style={{ color: 'var(--fg-secondary)' }}>侧栏毛玻璃</span>
                  <span className="font-mono tabular-nums">{localCdp.glassBlur ?? 18}px</span>
                </div>
                <input
                  type="range"
                  min="0"
                  max="36"
                  value={localCdp.glassBlur ?? 18}
                  onChange={(e) => updateCdpField({ glassBlur: Number(e.target.value) })}
                  className="braun-slider"
                />
              </label>

              <label className="flex flex-col gap-2">
                <div className="flex justify-between">
                  <span style={{ color: 'var(--fg-secondary)' }}>面板不透明度</span>
                  <span className="font-mono tabular-nums">{localCdp.surfaceAlpha ?? 78}%</span>
                </div>
                <input
                  type="range"
                  min="45"
                  max="96"
                  value={localCdp.surfaceAlpha ?? 78}
                  onChange={(e) => updateCdpField({ surfaceAlpha: Number(e.target.value) })}
                  className="braun-slider"
                />
              </label>

              <label className="flex flex-col gap-2">
                <div className="flex justify-between">
                  <span style={{ color: 'var(--fg-secondary)' }}>背景图透度</span>
                  <span className="font-mono tabular-nums">{localCdp.wallpaperOpacity ?? 32}%</span>
                </div>
                <input
                  type="range"
                  min="5"
                  max="85"
                  value={localCdp.wallpaperOpacity ?? 32}
                  onChange={(e) => updateCdpField({ wallpaperOpacity: Number(e.target.value) })}
                  className="braun-slider"
                />
              </label>

              <div className="flex items-center gap-5 pt-1" style={{ color: 'var(--fg-secondary)' }}>
                <label className="flex items-center gap-2 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={localCdp.capsuleComposer !== false}
                    onChange={(e) => updateCdpField({ capsuleComposer: e.target.checked, smoothCaret: e.target.checked })}
                    className="accent-stone-800 cursor-pointer"
                  />
                  <span>圆角输入框</span>
                </label>
                <label className="flex items-center gap-2 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={localCdp.pauseOnBlur !== false}
                    onChange={(e) => updateCdpField({ pauseOnBlur: e.target.checked })}
                    className="accent-stone-800 cursor-pointer"
                  />
                  <span>失焦省电</span>
                </label>
              </div>
            </div>
          </div>
        </section>

        <hr style={{ borderColor: 'var(--border-subtle)' }} className="border-0 border-t" />

        {/* Section 3: Background Media */}
        <section className="flex flex-col gap-4 pb-4">
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-2">
              <span className="text-[13px] font-semibold">内嵌背景</span>
              {localCdp.wallpaperPath && (
                <span style={{ color: 'var(--fg-muted)' }} className="text-xs truncate max-w-[240px]">
                  {localCdp.wallpaperPath.split(/[\\/]/).pop()}
                </span>
              )}
            </div>
            <div className="flex items-center gap-2">
              {localCdp.wallpaperPath && (
                <button
                  onClick={() => updateCdpField({ wallpaperPath: '' }, true)}
                  style={{ color: 'var(--fg-secondary)' }}
                  className="px-2.5 py-1 rounded-md text-xs hover:bg-black/5 dark:hover:bg-white/5 cursor-pointer"
                >
                  清除
                </button>
              )}
              <button
                onClick={handlePickWallpaper}
                style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
                className="px-3 py-1.5 rounded-lg border text-xs font-medium flex items-center gap-1.5 hover:opacity-80 cursor-pointer"
              >
                <Plus className="w-3.5 h-3.5" />
                选择视频或图片
              </button>
            </div>
          </div>

          {wallpapers.length > 0 && (
            <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 gap-3">
              {wallpapers.slice(0, 16).map((wp) => {
                const active = localCdp.wallpaperPath === wp.filePath;
                return (
                  <button
                    key={wp.id}
                    onClick={() => updateCdpField({ wallpaperPath: wp.filePath }, true)}
                    style={{
                      borderColor: active ? 'var(--btn-ink-bg)' : 'transparent',
                      background: '#181816',
                    }}
                    className="group relative aspect-[16/10] rounded-lg border-2 overflow-hidden text-left cursor-pointer"
                  >
                    {wp.thumbUrl ? (
                      <img
                        src={wp.thumbUrl}
                        alt={wp.title}
                        loading="lazy"
                        className="w-full h-full object-cover group-hover:scale-[1.03] transition duration-300"
                      />
                    ) : (
                      <div className="w-full h-full flex items-center justify-center">
                        <Film className="w-4 h-4 text-white/60" />
                      </div>
                    )}
                    <div className="absolute inset-x-0 bottom-0 px-2.5 py-1.5 bg-gradient-to-t from-black/80 to-transparent text-white">
                      <div className="flex items-center gap-1 text-[11px] truncate">
                        {wp.kind === 'video' ? <Film className="w-3 h-3 opacity-75 shrink-0" /> : <ImageIcon className="w-3 h-3 opacity-75 shrink-0" />}
                        <span className="truncate">{wp.title}</span>
                      </div>
                    </div>
                  </button>
                );
              })}
            </div>
          )}
        </section>
      </div>
    </div>
  );
}
