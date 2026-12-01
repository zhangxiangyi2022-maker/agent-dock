import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { spawn } from 'node:child_process';

export const CDP_THEMES = {
  claude: {
    id: 'claude',
    name: 'Claude 暖米羊皮纸',
    desc: '经典 Anthropic 温润人文质感与琥珀暖调',
    accent: '#D97757',
    canvas: '#191918',
    sidebar: '#141413',
    surface: 'rgba(34, 33, 31, 0.78)',
    fg: '#F5F4EF',
    muted: '#A6A39B',
    border: 'rgba(255, 248, 235, 0.10)',
  },
  obsidian: {
    id: 'obsidian',
    name: 'Obsidian 曜石精密',
    desc: '0DNANCY 默认冷冽深空蓝黑 + 高对比微光边',
    accent: '#60A5FA',
    canvas: '#0D1017',
    sidebar: '#090C12',
    surface: 'rgba(20, 25, 35, 0.76)',
    fg: '#F1F5F9',
    muted: '#94A3B8',
    border: 'rgba(148, 163, 184, 0.14)',
  },
  frosted: {
    id: 'frosted',
    name: 'Liquid 液态浅白磨砂',
    desc: 'Apple 瓷白透光毛玻璃 + 深炭墨阅读体验',
    accent: '#2563EB',
    canvas: '#F6F8FC',
    sidebar: '#EEF2F8',
    surface: 'rgba(255, 255, 255, 0.80)',
    fg: '#0F172A',
    muted: '#64748B',
    border: 'rgba(15, 23, 42, 0.09)',
  },
  nord: {
    id: 'nord',
    name: 'Nord 极地冰川',
    desc: '北欧低饱和冰蓝护眼配色，适合长时编码',
    accent: '#88C0D0',
    canvas: '#2E3440',
    sidebar: '#242933',
    surface: 'rgba(59, 66, 82, 0.78)',
    fg: '#ECEFF4',
    muted: '#D8DEE9',
    border: 'rgba(216, 222, 233, 0.12)',
  },
  catppuccin: {
    id: 'catppuccin',
    name: 'Catppuccin 摩卡星云',
    desc: '柔和薰衣草紫与丝绒深褐社区高人气主题',
    accent: '#CBA6F7',
    canvas: '#1E1E2E',
    sidebar: '#181825',
    surface: 'rgba(49, 50, 68, 0.76)',
    fg: '#CDD6F4',
    muted: '#A6ADC8',
    border: 'rgba(205, 214, 244, 0.12)',
  },
  rosepine: {
    id: 'rosepine',
    name: 'Rosé Pine 松烟玫瑰',
    desc: '低眩光暗紫松木底与暖金玫瑰点缀',
    accent: '#EBBCBA',
    canvas: '#191724',
    sidebar: '#1F1D2E',
    surface: 'rgba(38, 35, 58, 0.78)',
    fg: '#E0DEF4',
    muted: '#908CAA',
    border: 'rgba(224, 222, 244, 0.11)',
  },
  tokyo: {
    id: 'tokyo',
    name: 'Tokyo Night 东京霓虹',
    desc: '赛博靛蓝夜色与清透青紫语法高亮质感',
    accent: '#7AA2F7',
    canvas: '#1A1B26',
    sidebar: '#16161E',
    surface: 'rgba(36, 40, 59, 0.78)',
    fg: '#C0CAF5',
    muted: '#9AA5CE',
    border: 'rgba(192, 202, 245, 0.12)',
  },
  emerald: {
    id: 'emerald',
    name: 'Emerald 翡翠矩阵',
    desc: '深林墨绿与清透薄荷光晕',
    accent: '#34D399',
    canvas: '#0B1512',
    sidebar: '#070E0C',
    surface: 'rgba(16, 33, 27, 0.78)',
    fg: '#ECFDF5',
    muted: '#A7F3D0',
    border: 'rgba(52, 211, 153, 0.15)',
  },
};

function discoverMsixPackages(localAppData) {
  const pkgsDir = path.join(localAppData, 'Packages');
  const map = { claude: null, codex: null };
  if (!localAppData || !fs.existsSync(pkgsDir)) return map;

  try {
    const entries = fs.readdirSync(pkgsDir, { withFileTypes: true });
    for (const ent of entries) {
      if (!ent.isDirectory()) continue;
      if (ent.name.startsWith('Claude_') && !map.claude) {
        map.claude = {
          family: ent.name,
          aumid: `${ent.name}!Claude`,
          roaming: path.join(pkgsDir, ent.name, 'LocalCache', 'Roaming', 'Claude'),
        };
      } else if ((ent.name.startsWith('OpenAI.Codex_') || ent.name.startsWith('OpenAI.ChatGPT')) && !map.codex) {
        map.codex = {
          family: ent.name,
          aumid: `${ent.name}!App`,
          roaming: path.join(pkgsDir, ent.name, 'LocalCache', 'Roaming', 'Codex'),
          chatgptRoaming: path.join(pkgsDir, ent.name, 'LocalCache', 'Roaming', 'ChatGPT'),
        };
      }
    }
  } catch {
    // ignore read errors on sandboxed folder
  }
  return map;
}

export function findClientDefinitions(customPaths = {}) {
  const local = process.env.LOCALAPPDATA || '';
  const roaming = process.env.APPDATA || '';
  const prog = process.env.ProgramFiles || 'C:\\Program Files';
  const progX86 = process.env['ProgramFiles(x86)'] || 'C:\\Program Files (x86)';
  const home = os.homedir();
  const winApps = path.join(local, 'Microsoft', 'WindowsApps');
  const msix = discoverMsixPackages(local);

  return [
    {
      id: 'antigravity',
      name: 'Antigravity IDE',
      category: 'Agent IDE',
      defaultPort: 9222,
      keywords: ['antigravity', 'agy'],
      portFiles: [
        path.join(roaming, 'Antigravity', 'DevToolsActivePort'),
        path.join(home, '.gemini', 'antigravity', 'DevToolsActivePort'),
      ],
      exeCandidates: [
        customPaths.antigravity,
        path.join(local, 'Programs', 'Antigravity', 'Antigravity.exe'),
        path.join(prog, 'Antigravity', 'Antigravity.exe'),
      ],
      msixAumid: '',
    },
    {
      id: 'claude',
      name: 'Claude Desktop',
      category: 'Desktop Chat',
      defaultPort: 9223,
      keywords: ['claude'],
      portFiles: [
        path.join(roaming, 'Claude', 'DevToolsActivePort'),
        msix.claude ? path.join(msix.claude.roaming, 'DevToolsActivePort') : '',
      ],
      exeCandidates: [
        customPaths.claude,
        path.join(winApps, 'claude-desktop.exe'),
        msix.claude ? path.join(winApps, msix.claude.family, 'claude-desktop.exe') : '',
        path.join(local, 'AnthropicClaude', 'claude.exe'),
        path.join(local, 'Programs', 'Claude', 'Claude.exe'),
      ],
      msixAumid: msix.claude ? msix.claude.aumid : '',
    },
    {
      id: 'codex',
      name: 'Codex / ChatGPT',
      category: 'OpenAI Desktop',
      defaultPort: 9224,
      keywords: ['codex', 'chatgpt', 'openai'],
      portFiles: [
        msix.codex ? path.join(msix.codex.roaming, 'DevToolsActivePort') : '',
        msix.codex ? path.join(msix.codex.chatgptRoaming, 'DevToolsActivePort') : '',
        path.join(roaming, 'Codex', 'DevToolsActivePort'),
        path.join(roaming, 'ChatGPT', 'DevToolsActivePort'),
      ],
      exeCandidates: [
        customPaths.codex,
        path.join(winApps, 'chatgpt-desktop.exe'),
        path.join(winApps, 'codex-desktop.exe'),
        path.join(local, 'Programs', 'ChatGPT', 'ChatGPT.exe'),
        path.join(local, 'Programs', 'Codex', 'Codex.exe'),
      ],
      msixAumid: msix.codex ? msix.codex.aumid : '',
    },
    {
      id: 'cursor',
      name: 'Cursor IDE',
      category: 'AI Editor',
      defaultPort: 9225,
      keywords: ['cursor'],
      portFiles: [path.join(roaming, 'Cursor', 'DevToolsActivePort')],
      exeCandidates: [
        customPaths.cursor,
        path.join(local, 'Programs', 'cursor', 'Cursor.exe'),
        path.join(prog, 'Cursor', 'Cursor.exe'),
      ],
      msixAumid: '',
    },
    {
      id: 'windsurf',
      name: 'Windsurf IDE',
      category: 'AI Editor',
      defaultPort: 9226,
      keywords: ['windsurf'],
      portFiles: [path.join(roaming, 'Windsurf', 'DevToolsActivePort')],
      exeCandidates: [
        customPaths.windsurf,
        path.join(local, 'Programs', 'Windsurf', 'Windsurf.exe'),
        path.join(prog, 'Windsurf', 'Windsurf.exe'),
      ],
      msixAumid: '',
    },
    {
      id: 'trae',
      name: 'Trae IDE',
      category: 'AI Editor',
      defaultPort: 9227,
      keywords: ['trae'],
      portFiles: [path.join(roaming, 'Trae', 'DevToolsActivePort')],
      exeCandidates: [
        customPaths.trae,
        path.join(local, 'Programs', 'Trae', 'Trae.exe'),
        path.join(prog, 'Trae', 'Trae.exe'),
      ],
      msixAumid: '',
    },
    {
      id: 'vscode',
      name: 'VS Code',
      category: 'IDE Host',
      defaultPort: 9228,
      keywords: ['visual studio code', 'vscode'],
      portFiles: [path.join(roaming, 'Code', 'DevToolsActivePort')],
      exeCandidates: [
        customPaths.vscode,
        path.join(local, 'Programs', 'Microsoft VS Code', 'Code.exe'),
        path.join(prog, 'Microsoft VS Code', 'Code.exe'),
        path.join(progX86, 'Microsoft VS Code', 'Code.exe'),
      ],
      msixAumid: '',
    },
  ];
}

async function fetchJsonWithTimeout(url, timeoutMs = 600) {
  const ctrl = new AbortController();
  const timer = setTimeout(() => ctrl.abort(), timeoutMs);
  try {
    const res = await fetch(url, { signal: ctrl.signal });
    if (!res.ok) return null;
    return await res.json();
  } catch {
    return null;
  } finally {
    clearTimeout(timer);
  }
}

async function sendCdpCommand(wsUrl, commands) {
  return new Promise((resolve) => {
    let settled = false;
    const finish = (ok, err = '') => {
      if (settled) return;
      settled = true;
      resolve({ ok, error: err });
    };

    const timer = setTimeout(() => finish(false, 'CDP WebSocket timeout'), 3500);
    try {
      const ws = new WebSocket(wsUrl);
      let nextId = 1;
      const pending = new Map();

      ws.addEventListener('open', async () => {
        try {
          for (const cmd of commands) {
            const id = nextId++;
            const p = new Promise((resCmd) => pending.set(id, resCmd));
            ws.send(JSON.stringify({ id, method: cmd.method, params: cmd.params || {} }));
            await p;
          }
          clearTimeout(timer);
          ws.close();
          finish(true);
        } catch (e) {
          clearTimeout(timer);
          try { ws.close(); } catch {}
          finish(false, String(e));
        }
      });

      ws.addEventListener('message', (ev) => {
        try {
          const msg = JSON.parse(String(ev.data));
          if (msg.id && pending.has(msg.id)) {
            const fn = pending.get(msg.id);
            pending.delete(msg.id);
            fn(msg);
          }
        } catch {}
      });

      ws.addEventListener('error', () => {
        clearTimeout(timer);
        finish(false, 'WebSocket connection failed');
      });
    } catch (e) {
      clearTimeout(timer);
      finish(false, String(e));
    }
  });
}

function hexToRgba(hex, alpha) {
  const clean = String(hex || '#191918').replace('#', '');
  const full = clean.length === 3 ? clean.split('').map((c) => c + c).join('') : clean;
  const r = parseInt(full.slice(0, 2), 16) || 24;
  const g = parseInt(full.slice(2, 4), 16) || 24;
  const b = parseInt(full.slice(4, 6), 16) || 24;
  return `rgba(${r}, ${g}, ${b}, ${Math.min(1, Math.max(0.2, alpha)).toFixed(2)})`;
}

export function buildInjectionExpression(cdpCfg, mediaInfo) {
  const theme = CDP_THEMES[cdpCfg.preset] || CDP_THEMES.claude;
  const surfaceAlpha = Number(cdpCfg.surfaceAlpha ?? 78) / 100;
  const payload = JSON.stringify({
    theme,
    glassBlur: Number(cdpCfg.glassBlur ?? 18),
    surfaceAlpha,
    canvasTranslucent: hexToRgba(theme.canvas, surfaceAlpha),
    sidebarTranslucent: hexToRgba(theme.sidebar, Math.min(0.95, surfaceAlpha + 0.06)),
    smoothCaret: Boolean(cdpCfg.smoothCaret ?? true),
    capsuleComposer: Boolean(cdpCfg.capsuleComposer ?? true),
    domainBurst: Boolean(cdpCfg.domainBurst ?? true),
    wpUrl: mediaInfo?.url || '',
    wpKind: mediaInfo?.kind || 'none',
    wpOpacity: Number(cdpCfg.wallpaperOpacity ?? 32) / 100,
    wpBlur: Number(cdpCfg.wallpaperBlur ?? 4),
    wpDim: Number(cdpCfg.wallpaperDim ?? 42) / 100,
    pauseOnBlur: Boolean(cdpCfg.pauseOnBlur ?? true),
  });

  return `(function() {
    const cfg = ${payload};
    const t = cfg.theme;

    let styleEl = document.getElementById('agentdock-cdp-style');
    if (!styleEl) {
      styleEl = document.createElement('style');
      styleEl.id = 'agentdock-cdp-style';
      document.head.appendChild(styleEl);
    }

    const hasWp = Boolean(cfg.wpUrl && cfg.wpKind !== 'none');
    styleEl.textContent = \`
      :root {
        --ad-accent: \${t.accent} !important;
        --ad-canvas: \${t.canvas} !important;
        --ad-sidebar: \${t.sidebar} !important;
        --ad-fg: \${t.fg} !important;
        --ad-border: \${t.border} !important;
      }
      html, body, #root, #__next, #app {
        background-color: \${hasWp ? 'transparent' : t.canvas} !important;
        color: \${t.fg} !important;
      }
      .monaco-workbench, .monaco-workbench .part.editor, .monaco-workbench .part.sidebar, .monaco-workbench .part.panel, .monaco-workbench .part.auxiliarybar {
        background-color: \${hasWp ? cfg.canvasTranslucent : t.canvas} !important;
      }
      .monaco-workbench .part.activitybar, .monaco-workbench .part.titlebar, aside, nav {
        background-color: \${hasWp ? cfg.sidebarTranslucent : t.sidebar} !important;
      }
      #agentdock-wp-host {
        position: fixed !important;
        inset: 0 !important;
        z-index: -1 !important;
        pointer-events: none !important;
        overflow: hidden !important;
        background: \${t.canvas} !important;
      }
      #agentdock-wp-media {
        width: 100% !important;
        height: 100% !important;
        object-fit: cover !important;
        opacity: \${cfg.wpOpacity} !important;
        filter: blur(\${cfg.wpBlur}px) saturate(1.14) !important;
        transform: scale(1.03) !important;
        transition: opacity 0.35s ease !important;
      }
      #agentdock-wp-dim {
        position: absolute !important;
        inset: 0 !important;
        background: rgba(8, 10, 15, \${cfg.wpDim}) !important;
      }
      \${cfg.glassBlur > 0 ? \`
      aside, nav, [role="dialog"], .part.sidebar, .part.auxiliarybar, [class*="composer"], [class*="Composer"], [class*="Popover"], [class*="Thread"], [class*="sidebar"] {
        backdrop-filter: blur(\${cfg.glassBlur}px) saturate(165%) !important;
        -webkit-backdrop-filter: blur(\${cfg.glassBlur}px) saturate(165%) !important;
      }\` : ''}
      \${cfg.capsuleComposer ? \`
      textarea, [contenteditable="true"][role="textbox"] {
        border-radius: 16px !important;
        transition: box-shadow 0.2s ease, border-color 0.2s ease !important;
      }\` : ''}
      \${cfg.smoothCaret ? \`
      * { caret-color: \${t.accent} !important; }\` : ''}
    \`;

    let wpHost = document.getElementById('agentdock-wp-host');
    if (!hasWp) {
      if (wpHost) wpHost.remove();
    } else {
      if (!wpHost) {
        wpHost = document.createElement('div');
        wpHost.id = 'agentdock-wp-host';
        document.documentElement.prepend(wpHost);
      }
      const prevUrl = wpHost.getAttribute('data-url');
      if (prevUrl !== cfg.wpUrl) {
        wpHost.setAttribute('data-url', cfg.wpUrl);
        wpHost.replaceChildren();
        const media = document.createElement(cfg.wpKind === 'video' ? 'video' : 'img');
        media.id = 'agentdock-wp-media';
        media.src = cfg.wpUrl;
        if (cfg.wpKind === 'video') {
          media.autoplay = true;
          media.loop = true;
          media.muted = true;
          media.playsInline = true;
          media.play().catch(() => {});
        }
        const dim = document.createElement('div');
        dim.id = 'agentdock-wp-dim';
        wpHost.appendChild(media);
        wpHost.appendChild(dim);
      }
      if (cfg.wpKind === 'video' && cfg.pauseOnBlur && !window.__adWpBlurHooked) {
        window.__adWpBlurHooked = true;
        window.addEventListener('blur', () => {
          const v = document.getElementById('agentdock-wp-media');
          if (v && v.pause) v.pause();
        });
        window.addEventListener('focus', () => {
          const v = document.getElementById('agentdock-wp-media');
          if (v && v.play) v.play().catch(() => {});
        });
      }
    }

    if (cfg.domainBurst) {
      const oldBurst = document.getElementById('agentdock-domain-burst');
      if (oldBurst) oldBurst.remove();
      const burst = document.createElement('div');
      burst.id = 'agentdock-domain-burst';
      burst.style.cssText = 'position:fixed;inset:0;z-index:2147483640;pointer-events:none;opacity:0.42;transition:opacity 0.55s ease-out;background:radial-gradient(circle at center, ' + t.accent + '44 0%, transparent 68%);';
      document.documentElement.appendChild(burst);
      requestAnimationFrame(() => { burst.style.opacity = '0'; });
      setTimeout(() => { try { burst.remove(); } catch {} }, 600);
    }

    return { injected: true, theme: t.id, hasWp };
  })();`;
}

export const REVERT_EXPRESSION = `(function() {
  const s = document.getElementById('agentdock-cdp-style');
  if (s) s.remove();
  const w = document.getElementById('agentdock-wp-host');
  if (w) w.remove();
  const b = document.getElementById('agentdock-domain-burst');
  if (b) b.remove();
  return { reverted: true };
})();`;

export class CdpBeautifier {
  constructor(wallpaperServer) {
    this.wallpaperServer = wallpaperServer;
  }

  async scanTargets(customPaths = {}) {
    const defs = findClientDefinitions(customPaths);
    const candidatePorts = new Set([9222, 9223, 9224, 9225, 9226, 9227, 9228, 9229, 9230]);

    const appStates = defs.map((d) => {
      const exePath = d.exeCandidates.find((p) => p && fs.existsSync(p)) || '';
      const isMsix = Boolean(d.msixAumid && (!exePath || exePath.includes('WindowsApps')));
      let portFromFile = 0;
      for (const pf of d.portFiles) {
        if (pf && fs.existsSync(pf)) {
          try {
            const firstLine = fs.readFileSync(pf, 'utf8').split(/\r?\n/)[0].trim();
            const p = parseInt(firstLine, 10);
            if (p > 0 && p < 65536) {
              portFromFile = p;
              candidatePorts.add(p);
            }
          } catch {}
        }
      }
      return {
        ...d,
        installed: Boolean(exePath || d.msixAumid),
        installKind: isMsix ? 'msix' : exePath ? 'exe' : 'none',
        exePath,
        portFromFile,
        cdpReady: false,
        activePort: 0,
        pages: [],
      };
    });

    const portPages = new Map();
    await Promise.all(
      Array.from(candidatePorts).map(async (port) => {
        const list = await fetchJsonWithTimeout(`http://127.0.0.1:${port}/json/list`, 480);
        if (Array.isArray(list) && list.length > 0) {
          const pages = list.filter(
            (t) =>
              t &&
              t.webSocketDebuggerUrl &&
              (t.type === 'page' || t.type === 'app') &&
              !String(t.url || '').startsWith('devtools://') &&
              !String(t.title || '').includes('AgentDock') &&
              !String(t.title || '').includes('MirageAI')
          );
          if (pages.length > 0) {
            portPages.set(port, pages);
          }
        }
      })
    );

    for (const app of appStates) {
      if (app.portFromFile && portPages.has(app.portFromFile)) {
        app.cdpReady = true;
        app.activePort = app.portFromFile;
        app.pages = portPages.get(app.portFromFile);
        continue;
      }
      if (portPages.has(app.defaultPort)) {
        app.cdpReady = true;
        app.activePort = app.defaultPort;
        app.pages = portPages.get(app.defaultPort);
        continue;
      }
      for (const [port, pages] of portPages.entries()) {
        const hit = pages.some((p) => {
          const sig = `${p.title || ''} ${p.url || ''}`.toLowerCase();
          return app.keywords.some((kw) => sig.includes(kw));
        });
        if (hit) {
          app.cdpReady = true;
          app.activePort = port;
          app.pages = pages;
          break;
        }
      }
    }

    return {
      themes: Object.values(CDP_THEMES),
      apps: appStates.map((a) => ({
        id: a.id,
        name: a.name,
        category: a.category,
        installed: a.installed,
        installKind: a.installKind,
        exePath: a.exePath,
        msixAumid: a.msixAumid,
        defaultPort: a.defaultPort,
        cdpReady: a.cdpReady,
        activePort: a.activePort,
        pageCount: a.pages.length,
        pages: a.pages.map((p) => ({
          id: p.id,
          title: p.title || p.url || 'Window',
          wsUrl: p.webSocketDebuggerUrl,
        })),
      })),
    };
  }

  async launchWithCdp(appId, customPaths = {}) {
    const defs = findClientDefinitions(customPaths);
    const target = defs.find((d) => d.id === appId);
    if (!target) return { ok: false, message: `未知目标应用: ${appId}` };

    const exePath = target.exeCandidates.find((p) => p && fs.existsSync(p));
    if (exePath) {
      try {
        const child = spawn(exePath, [`--remote-debugging-port=${target.defaultPort}`], {
          detached: true,
          stdio: 'ignore',
        });
        child.unref();
        const msixHint = exePath.includes('WindowsApps')
          ? '（微软商店 MSIX 版若安全沙盒拦截调试参数，可退到顶部改选普通安装包或使用 MirageAI 独立透视舞台）'
          : '（若此前已有旧进程，请先完全退出旧窗口后再点此拉起）';
        return {
          ok: true,
          port: target.defaultPort,
          message: `已使用 CDP 端口 ${target.defaultPort} 拉起 ${target.name}${msixHint}`,
        };
      } catch (e) {
        if (!target.msixAumid) {
          return { ok: false, message: `启动失败: ${e.message}` };
        }
      }
    }

    if (target.msixAumid) {
      try {
        const child = spawn('explorer.exe', [`shell:AppsFolder\\${target.msixAumid}`], {
          detached: true,
          stdio: 'ignore',
        });
        child.unref();
        return {
          ok: true,
          port: target.defaultPort,
          message: `已唤醒微软商店版 ${target.name}（MSIX 应用由系统托管，若未暴露调试端口建议在菜单自选 .exe 或配合 MirageAI 透视）`,
        };
      } catch (e) {
        return { ok: false, message: `MSIX 启动失败: ${e.message}` };
      }
    }

    return { ok: false, message: `未在默认路径找到 ${target.name}，可点卡片右侧「定位程序」手动指定 .exe` };
  }

  async injectAll(cdpConfig, targetAppId = 'all') {
    await this.wallpaperServer.start();
    this.wallpaperServer.setActiveFile(cdpConfig.wallpaperPath || '');
    const mediaInfo = this.wallpaperServer.getActiveMediaInfo();
    const expr = buildInjectionExpression(cdpConfig, mediaInfo);

    const scan = await this.scanTargets(cdpConfig?.customPaths || {});
    let injectedPages = 0;
    const errors = [];

    for (const app of scan.apps) {
      if (targetAppId !== 'all' && app.id !== targetAppId) continue;
      if (!app.cdpReady) continue;
      for (const page of app.pages) {
        const res = await sendCdpCommand(page.wsUrl, [
          { method: 'Page.enable' },
          { method: 'Runtime.enable' },
          { method: 'Page.addScriptToEvaluateOnNewDocument', params: { source: expr } },
          { method: 'Runtime.evaluate', params: { expression: expr, returnByValue: true } },
        ]);
        if (res.ok) injectedPages++;
        else errors.push(`${app.name}: ${res.error}`);
      }
    }

    if (injectedPages === 0) {
      return {
        ok: false,
        injectedPages: 0,
        message: '暂未检测到已开启 CDP 调试端口的目标窗口，请先点卡片上的「以美化调试模式拉起」。',
        errors,
      };
    }

    return {
      ok: true,
      injectedPages,
      message: `已实时无损注入 ${injectedPages} 个窗口（主题: ${(CDP_THEMES[cdpConfig.preset] || CDP_THEMES.claude).name}）`,
    };
  }

  async revertAll(targetAppId = 'all', customPaths = {}) {
    const scan = await this.scanTargets(customPaths);
    let revertedPages = 0;
    for (const app of scan.apps) {
      if (targetAppId !== 'all' && app.id !== targetAppId) continue;
      if (!app.cdpReady) continue;
      for (const page of app.pages) {
        const res = await sendCdpCommand(page.wsUrl, [
          { method: 'Runtime.enable' },
          { method: 'Runtime.evaluate', params: { expression: REVERT_EXPRESSION, returnByValue: true } },
        ]);
        if (res.ok) revertedPages++;
      }
    }
    return {
      ok: true,
      revertedPages,
      message: revertedPages > 0 ? `已无损还原 ${revertedPages} 个窗口的原生外观` : '未发现需要还原的活动窗口',
    };
  }
}
