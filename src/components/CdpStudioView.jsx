import React, { useEffect, useState } from 'react';
import {
  Wand2,
  RotateCcw,
  RefreshCw,
  Rocket,
  Film,
  Image as ImageIcon,
  CheckCircle2,
  Sliders,
  FolderOpen,
} from 'lucide-react';

const INITIAL_SCAN_DATA = {
  themes: [
    { id: 'claude', name: 'Claude 暖米羊皮纸', desc: '经典 Anthropic 温润人文质感与琥珀暖调', accent: '#D97757', canvas: '#191918', sidebar: '#141413', fg: '#F5F4EF', muted: '#A6A39B' },
    { id: 'obsidian', name: 'Obsidian 曜石精密', desc: '0DNANCY 默认冷冽深空蓝黑 + 高对比微光边', accent: '#60A5FA', canvas: '#0D1017', sidebar: '#090C12', fg: '#F1F5F9', muted: '#94A3B8' },
    { id: 'frosted', name: 'Liquid 液态浅白磨砂', desc: 'Apple 瓷白透光毛玻璃 + 深炭墨阅读体验', accent: '#2563EB', canvas: '#F6F8FC', sidebar: '#EEF2F8', fg: '#0F172A', muted: '#64748B' },
    { id: 'nord', name: 'Nord 极地冰川', desc: '北欧低饱和冰蓝护眼配色，适合长时编码', accent: '#88C0D0', canvas: '#2E3440', sidebar: '#242933', fg: '#ECEFF4', muted: '#D8DEE9' },
    { id: 'catppuccin', name: 'Catppuccin 摩卡星云', desc: '柔和薰衣草紫与丝绒深褐社区高人气主题', accent: '#CBA6F7', canvas: '#1E1E2E', sidebar: '#181825', fg: '#CDD6F4', muted: '#A6ADC8' },
    { id: 'rosepine', name: 'Rosé Pine 松烟玫瑰', desc: '低眩光暗紫松木底与暖金玫瑰点缀', accent: '#EBBCBA', canvas: '#191724', sidebar: '#1F1D2E', fg: '#E0DEF4', muted: '#908CAA' },
    { id: 'tokyo', name: 'Tokyo Night 东京霓虹', desc: '赛博靛蓝夜色与清透青紫语法高亮质感', accent: '#7AA2F7', canvas: '#1A1B26', sidebar: '#16161E', fg: '#C0CAF5', muted: '#9AA5CE' },
    { id: 'emerald', name: 'Emerald 翡翠矩阵', desc: '深林墨绿与清透薄荷光晕', accent: '#34D399', canvas: '#0B1512', sidebar: '#070E0C', fg: '#ECFDF5', muted: '#A7F3D0' },
  ],
  apps: [
    { id: 'antigravity', name: 'Antigravity IDE', category: 'Agent IDE', defaultPort: 9222, installed: false, cdpReady: false },
    { id: 'claude', name: 'Claude Desktop', category: 'Desktop Chat', defaultPort: 9223, installed: false, cdpReady: false },
    { id: 'codex', name: 'Codex / ChatGPT', category: 'OpenAI Desktop', defaultPort: 9224, installed: false, cdpReady: false },
    { id: 'cursor', name: 'Cursor IDE', category: 'AI Editor', defaultPort: 9225, installed: false, cdpReady: false },
    { id: 'windsurf', name: 'Windsurf IDE', category: 'AI Editor', defaultPort: 9226, installed: false, cdpReady: false },
    { id: 'trae', name: 'Trae IDE', category: 'AI Editor', defaultPort: 9227, installed: false, cdpReady: false },
    { id: 'vscode', name: 'VS Code', category: 'IDE Host', defaultPort: 9228, installed: false, cdpReady: false },
  ],
};

export default function CdpStudioView({ settings, onUpdateSettings, showToast, initialScan, initialWallpapers }) {
  const [scanData, setScanData] = useState(initialScan || INITIAL_SCAN_DATA);
  const [wallpapers, setWallpapers] = useState(initialWallpapers || []);
  const [busy, setBusy] = useState(false);

  const cdp = settings?.cdp || {};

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

  const updateCdpField = async (patch, autoInject = false) => {
    const nextCdp = { ...cdp, ...patch };
    await onUpdateSettings({ cdp: nextCdp });
    if (autoInject) {
      const res = await window.agentdock?.injectCdp?.(nextCdp, 'all');
      if (res?.ok) showToast(res.message);
    }
  };

  const handleInject = async (appId = 'all') => {
    setBusy(true);
    try {
      const res = await window.agentdock?.injectCdp?.(cdp, appId);
      showToast(res?.message || '已执行注入');
      await refreshAll();
    } finally {
      setBusy(false);
    }
  };

  const handleRevert = async (appId = 'all') => {
    setBusy(true);
    try {
      const res = await window.agentdock?.revertCdp?.(appId);
      showToast(res?.message || '已还原原生外观');
    } finally {
      setBusy(false);
    }
  };

  const handleLaunchWithCdp = async (appId) => {
    const res = await window.agentdock?.launchAppWithCdp?.(appId);
    showToast(res?.message || '已尝试启动');
    setTimeout(refreshAll, 2200);
  };

  const handlePickAppExe = async (appId, appName) => {
    const picked = await window.agentdock?.pickAppExe?.(appId);
    if (picked) {
      showToast(`已绑定 ${appName} 路径: ${picked.split(/[\\/]/).pop()}`);
      await refreshAll();
    }
  };

  const handlePickWallpaper = async () => {
    const picked = await window.agentdock?.pickWallpaperFile?.();
    if (picked) {
      showToast(`已挂载本地壁纸: ${picked.split(/[\\/]/).pop()}`);
      await refreshAll();
    }
  };

  const activeTheme =
    scanData.themes.find((t) => t.id === cdp.preset) ||
    scanData.themes[0] || {
      id: 'claude',
      name: 'Claude 暖米羊皮纸',
      canvas: '#191918',
      sidebar: '#141413',
      fg: '#F5F4EF',
      accent: '#D97757',
    };

  return (
    <div className="flex-1 overflow-y-auto p-5 flex flex-col gap-5">
      {/* Top Action Banner */}
      <div
        style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
        className="rounded-2xl border p-4 flex items-center justify-between gap-4 flex-wrap"
      >
        <div>
          <div className="flex items-center gap-2">
            <Wand2 className="w-4 h-4 text-blue-500" />
            <h2 className="text-sm font-bold">App 内部无损美化注入中心 (CDP Live Studio)</h2>
            <span
              style={{ background: 'var(--bg-pill)', color: 'var(--fg-muted)' }}
              className="px-2 py-0.5 rounded-full text-[10px] font-mono"
            >
              借鉴 0DNANCY/agy-claude-style · 零篡改安装包 · 零风控私有轮询
            </span>
          </div>
          <p style={{ color: 'var(--fg-secondary)' }} className="text-xs mt-1">
            通过 Chrome DevTools Protocol 实时向 Antigravity / Claude Desktop (含 MSIX) / Codex / Cursor / Windsurf / Trae / VS Code 内部 DOM 注入高级色板、真毛玻璃与本地 HTTP Range 视频壁纸，随时可一键无损还原。
          </p>
        </div>

        <div className="flex items-center gap-2">
          <button
            onClick={refreshAll}
            style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
            className="px-3 py-1.5 rounded-xl border text-xs font-medium flex items-center gap-1.5 hover:opacity-80 cursor-pointer"
          >
            <RefreshCw className="w-3.5 h-3.5" />
            刷新目标检测
          </button>
          <button
            onClick={() => handleRevert('all')}
            disabled={busy}
            style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
            className="px-3 py-1.5 rounded-xl border text-xs font-semibold flex items-center gap-1.5 hover:opacity-80 cursor-pointer"
          >
            <RotateCcw className="w-3.5 h-3.5" />
            一键无损还原
          </button>
          <button
            onClick={() => handleInject('all')}
            disabled={busy}
            className="px-4 py-1.5 rounded-xl bg-blue-600 text-white text-xs font-semibold flex items-center gap-1.5 hover:bg-blue-500 transition cursor-pointer"
          >
            <Wand2 className="w-3.5 h-3.5" />
            一键注入全部就绪窗口
          </button>
        </div>
      </div>

      {/* 1. Target Desktop AI Clients Row (7 Clients incl. MSIX Store Apps) */}
      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3.5">
        {(scanData.apps || []).map((app) => (
          <div
            key={app.id}
            style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
            className="rounded-2xl border p-3.5 flex flex-col justify-between gap-3"
          >
            <div className="flex items-start justify-between gap-2">
              <div className="min-w-0">
                <div className="flex items-center gap-1.5">
                  <span className="text-sm font-bold truncate">{app.name}</span>
                  {app.installKind === 'msix' && (
                    <span className="px-1.5 py-0.2 rounded bg-violet-500/15 text-violet-400 text-[9px] font-mono font-semibold shrink-0">
                      MSIX
                    </span>
                  )}
                </div>
                <div style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-mono mt-0.5 truncate">
                  {app.cdpReady
                    ? `CDP 就绪 · 127.0.0.1:${app.activePort} (${app.pageCount} 窗)`
                    : app.installed
                      ? `${app.category || 'Desktop'} · :${app.defaultPort} 待拉起`
                      : '未检测到默认安装路径'}
                </div>
              </div>
              <span
                className={`shrink-0 whitespace-nowrap px-2 py-0.5 rounded-full text-[10px] font-semibold ${
                  app.cdpReady
                    ? 'bg-emerald-500/15 text-emerald-500'
                    : app.installed
                      ? 'bg-amber-500/15 text-amber-500'
                      : 'bg-slate-500/15 text-slate-400'
                }`}
              >
                {app.cdpReady ? '可实时注入' : app.installed ? '待调试拉起' : '未安装'}
              </span>
            </div>

            <div className="flex items-center gap-1.5">
              {app.cdpReady ? (
                <>
                  <button
                    onClick={() => handleInject(app.id)}
                    className="flex-1 py-1.5 rounded-xl bg-blue-600 text-white text-xs font-semibold hover:bg-blue-500 transition cursor-pointer"
                  >
                    注入此应用
                  </button>
                  <button
                    onClick={() => handleRevert(app.id)}
                    style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)' }}
                    className="px-3 py-1.5 rounded-xl border text-xs font-medium hover:opacity-80 cursor-pointer"
                  >
                    还原
                  </button>
                </>
              ) : (
                <>
                  <button
                    onClick={() => handleLaunchWithCdp(app.id)}
                    disabled={!app.installed}
                    style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-strong)' }}
                    className="flex-1 py-1.5 px-2.5 rounded-xl border text-[11px] font-semibold flex items-center justify-center gap-1.5 hover:opacity-85 disabled:opacity-40 cursor-pointer truncate"
                  >
                    <Rocket className="w-3.5 h-3.5 text-blue-500 shrink-0" />
                    <span className="truncate">调试模式拉起 (:{app.defaultPort})</span>
                  </button>
                  <button
                    onClick={() => handlePickAppExe(app.id, app.name)}
                    style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
                    className="p-1.5 rounded-xl border hover:opacity-80 cursor-pointer shrink-0"
                    title={`手动定位 ${app.name} 的 .exe 可执行文件`}
                  >
                    <FolderOpen className="w-3.5 h-3.5" />
                  </button>
                </>
              )}
            </div>
          </div>
        ))}
      </div>

      {/* 2. Split Row: 8 Designer Palettes + Live Glassmorphism Controls */}
      <div className="grid grid-cols-[1.35fr_1fr] gap-4">
        {/* Theme Palette Grid */}
        <div
          style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
          className="rounded-2xl border p-4 flex flex-col gap-3"
        >
          <div className="flex items-center justify-between">
            <span className="text-xs font-bold">精选 8 套内嵌主题色板（点击即预览并热更新）</span>
            <span style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-mono">
              当前: {activeTheme.name}
            </span>
          </div>

          <div className="grid grid-cols-2 gap-2.5">
            {(scanData.themes || []).map((t) => {
              const sel = (cdp.preset || 'claude') === t.id;
              return (
                <button
                  key={t.id}
                  onClick={() => updateCdpField({ preset: t.id }, true)}
                  style={{
                    background: t.canvas,
                    color: t.fg,
                    borderColor: sel ? t.accent : 'rgba(148,163,184,0.22)',
                  }}
                  className={`rounded-xl border-2 p-3 text-left transition flex flex-col gap-1.5 cursor-pointer ${
                    sel ? 'ring-2 ring-blue-500/30' : 'hover:opacity-90'
                  }`}
                >
                  <div className="flex items-center justify-between">
                    <div className="flex items-center gap-2">
                      <span style={{ background: t.accent }} className="w-2.5 h-2.5 rounded-full" />
                      <span className="text-xs font-bold">{t.name}</span>
                    </div>
                    {sel && <CheckCircle2 style={{ color: t.accent }} className="w-3.5 h-3.5" />}
                  </div>
                  <span style={{ color: t.muted }} className="text-[10px] line-clamp-1">
                    {t.desc}
                  </span>
                </button>
              );
            })}
          </div>
        </div>

        {/* Glass & Effect Sliders */}
        <div
          style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
          className="rounded-2xl border p-4 flex flex-col justify-between gap-3"
        >
          <div className="flex items-center gap-1.5 text-xs font-bold">
            <Sliders className="w-3.5 h-3.5 text-blue-500" />
            毛玻璃折射、壁纸透度与交互细节
          </div>

          <div className="flex flex-col gap-3 text-xs">
            <label className="flex flex-col gap-1">
              <div className="flex justify-between">
                <span style={{ color: 'var(--fg-secondary)' }}>侧栏与浮窗毛玻璃模糊 (backdrop-filter)</span>
                <span className="font-mono font-bold">{cdp.glassBlur ?? 18}px</span>
              </div>
              <input
                type="range"
                min="0"
                max="36"
                value={cdp.glassBlur ?? 18}
                onChange={(e) => updateCdpField({ glassBlur: Number(e.target.value) })}
                className="accent-blue-500 cursor-pointer"
              />
            </label>

            <label className="flex flex-col gap-1">
              <div className="flex justify-between">
                <span style={{ color: 'var(--fg-secondary)' }}>App 内嵌动态壁纸不透明度</span>
                <span className="font-mono font-bold">{cdp.wallpaperOpacity ?? 32}%</span>
              </div>
              <input
                type="range"
                min="5"
                max="85"
                value={cdp.wallpaperOpacity ?? 32}
                onChange={(e) => updateCdpField({ wallpaperOpacity: Number(e.target.value) })}
                className="accent-blue-500 cursor-pointer"
              />
            </label>

            <label className="flex flex-col gap-1">
              <div className="flex justify-between">
                <span style={{ color: 'var(--fg-secondary)' }}>主容器面板透明度 (surfaceAlpha)</span>
                <span className="font-mono font-bold">{cdp.surfaceAlpha ?? 78}%</span>
              </div>
              <input
                type="range"
                min="45"
                max="96"
                value={cdp.surfaceAlpha ?? 78}
                onChange={(e) => updateCdpField({ surfaceAlpha: Number(e.target.value) })}
                className="accent-blue-500 cursor-pointer"
              />
            </label>

            <label className="flex flex-col gap-1">
              <div className="flex justify-between">
                <span style={{ color: 'var(--fg-secondary)' }}>壁纸背景景深柔化模糊</span>
                <span className="font-mono font-bold">{cdp.wallpaperBlur ?? 4}px</span>
              </div>
              <input
                type="range"
                min="0"
                max="24"
                value={cdp.wallpaperBlur ?? 4}
                onChange={(e) => updateCdpField({ wallpaperBlur: Number(e.target.value) })}
                className="accent-blue-500 cursor-pointer"
              />
            </label>

            <div className="flex items-center justify-between pt-1">
              <span style={{ color: 'var(--fg-secondary)' }}>切换主题「领域展开」眩光动画</span>
              <input
                type="checkbox"
                checked={cdp.domainBurst !== false}
                onChange={(e) => updateCdpField({ domainBurst: e.target.checked })}
                className="w-4 h-4 accent-blue-500 cursor-pointer"
              />
            </div>

            <div className="flex items-center justify-between pt-1">
              <span style={{ color: 'var(--fg-secondary)' }}>圆润胶囊输入框 & 主题光标跟随</span>
              <input
                type="checkbox"
                checked={cdp.capsuleComposer !== false}
                onChange={(e) =>
                  updateCdpField({
                    capsuleComposer: e.target.checked,
                    smoothCaret: e.target.checked,
                  })
                }
                className="w-4 h-4 accent-blue-500 cursor-pointer"
              />
            </div>

            <div className="flex items-center justify-between">
              <span style={{ color: 'var(--fg-secondary)' }}>窗口失焦自动暂停视频壁纸 (0% GPU 省电)</span>
              <input
                type="checkbox"
                checked={cdp.pauseOnBlur !== false}
                onChange={(e) => updateCdpField({ pauseOnBlur: e.target.checked })}
                className="w-4 h-4 accent-blue-500 cursor-pointer"
              />
            </div>
          </div>
        </div>
      </div>

      {/* 3. Dynamic Video / Wallpaper Engine Gallery */}
      <div
        style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
        className="rounded-2xl border p-4 flex flex-col gap-3"
      >
        <div className="flex items-center justify-between gap-2 flex-wrap">
          <div>
            <span className="text-xs font-bold">App 内部动态视频 / 图片壁纸库（自动识别 Steam Wallpaper Engine）</span>
            <p style={{ color: 'var(--fg-muted)' }} className="text-[11px] mt-0.5">
              当前挂载: {cdp.wallpaperPath ? cdp.wallpaperPath.split(/[\\/]/).pop() : '纯色主题画布（未启用背景视频/图片）'}
            </p>
          </div>
          <div className="flex items-center gap-2">
            {cdp.wallpaperPath && (
              <button
                onClick={() => updateCdpField({ wallpaperPath: '' }, true)}
                style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)' }}
                className="px-3 py-1.5 rounded-xl border text-xs font-medium hover:opacity-80 cursor-pointer"
              >
                清除壁纸
              </button>
            )}
            <button
              onClick={handlePickWallpaper}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-strong)' }}
              className="px-3 py-1.5 rounded-xl border text-xs font-semibold flex items-center gap-1.5 hover:opacity-85 cursor-pointer"
            >
              <FolderOpen className="w-3.5 h-3.5 text-blue-500" />
              自选本地 MP4 / WebM / 图片
            </button>
          </div>
        </div>

        {wallpapers.length === 0 ? (
          <div
            style={{ background: 'var(--bg-pill)', color: 'var(--fg-muted)' }}
            className="rounded-xl p-4 text-xs text-center"
          >
            可点击右上角「自选本地 MP4 / WebM / 图片」将任意动态视频嵌入 Antigravity 或 Claude Desktop 内部背景。
          </div>
        ) : (
          <div className="grid grid-cols-4 gap-3 max-h-[220px] overflow-y-auto pr-1">
            {wallpapers.slice(0, 16).map((wp) => {
              const active = cdp.wallpaperPath === wp.filePath;
              return (
                <button
                  key={wp.id}
                  onClick={() => updateCdpField({ wallpaperPath: wp.filePath }, true)}
                  style={{
                    borderColor: active ? '#3b82f6' : 'var(--border-subtle)',
                    background: 'var(--bg-canvas)',
                  }}
                  className="group relative h-24 rounded-xl border-2 overflow-hidden text-left cursor-pointer"
                >
                  {wp.thumbUrl ? (
                    <img
                      src={wp.thumbUrl}
                      alt={wp.title}
                      className="w-full h-full object-cover group-hover:scale-105 transition duration-300"
                    />
                  ) : (
                    <div className="w-full h-full flex items-center justify-center bg-slate-800/40">
                      <Film className="w-5 h-5 text-blue-400" />
                    </div>
                  )}
                  <div className="absolute inset-x-0 bottom-0 p-2 bg-gradient-to-t from-black/80 via-black/45 to-transparent text-white">
                    <div className="flex items-center gap-1 text-[10px] font-semibold truncate">
                      {wp.kind === 'video' ? <Film className="w-3 h-3 shrink-0 text-cyan-400" /> : <ImageIcon className="w-3 h-3 shrink-0" />}
                      <span className="truncate">{wp.title}</span>
                    </div>
                  </div>
                </button>
              );
            })}
          </div>
        )}
      </div>
    </div>
  );
}
