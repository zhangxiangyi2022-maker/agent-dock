import { app, BrowserWindow, ipcMain, Tray, Menu, globalShortcut, dialog, clipboard, screen, nativeImage } from 'electron';
import path from 'node:path';
import fs from 'node:fs';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { Worker } from 'node:worker_threads';
import { loadSettings, saveSettings } from './services/settings-store.mjs';
import { collectSnapshot, buildSessionHandoffPack } from './services/telemetry-engine.mjs';
import { PtyManager } from './services/pty-manager.mjs';
import { WallpaperServer } from './services/wallpaper-server.mjs';
import { CdpBeautifier } from './services/cdp-beautifier.mjs';
import {
  syncWorkspaceRules,
  installMcpAndSkills,
  summarizeHandoffWithOllama,
} from './services/ecosystem-manager.mjs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT_DIR = path.resolve(__dirname, '..');
const PRELOAD_PATH = path.join(__dirname, 'preload.cjs');

process.on('uncaughtException', (err) => {
  try {
    const logDir = path.join(process.env.LOCALAPPDATA || ROOT_DIR, 'AgentDock');
    fs.mkdirSync(logDir, { recursive: true });
    fs.appendFileSync(path.join(logDir, 'crash.log'), `[${new Date().toISOString()}] ${err?.stack || err}\n`);
    dialog.showErrorBox('AgentDock 启动异常', String(err?.stack || err));
  } catch {}
});

function resolveIconPath(preferIco = false) {
  const candidates = preferIco
    ? [
        path.join(ROOT_DIR, 'public', 'agentdock.ico'),
        path.join(ROOT_DIR, 'dist', 'agentdock.ico'),
        path.join(ROOT_DIR, 'public', 'icon.png'),
        path.join(ROOT_DIR, 'dist', 'icon.png'),
      ]
    : [
        path.join(ROOT_DIR, 'public', 'icon.png'),
        path.join(ROOT_DIR, 'dist', 'icon.png'),
        path.join(ROOT_DIR, 'public', 'agentdock.ico'),
        path.join(ROOT_DIR, 'dist', 'agentdock.ico'),
      ];
  return candidates.find((p) => fs.existsSync(p)) || '';
}

let settings = loadSettings();
let mainWindow = null;
let islandWindow = null;
let tray = null;
let isQuitting = false;

const wallpaperServer = new WallpaperServer();
const cdpBeautifier = new CdpBeautifier(wallpaperServer);
const ptyManager = new PtyManager(
  (paneId, data) => {
    if (mainWindow && !mainWindow.isDestroyed()) {
      mainWindow.webContents.send('pty:data', { paneId, data });
    }
  },
  (paneId, exitCode) => {
    if (mainWindow && !mainWindow.isDestroyed()) {
      mainWindow.webContents.send('pty:exit', { paneId, exitCode });
    }
  }
);

function resolveAppUrl(query = '') {
  const devUrl = process.env.VITE_DEV_SERVER_URL;
  if (devUrl) {
    return `${devUrl}${query}`;
  }
  const indexHtml = path.join(ROOT_DIR, 'dist', 'index.html');
  return `${pathToFileURL(indexHtml).href}${query}`;
}

function broadcastSettings() {
  for (const win of [mainWindow, islandWindow]) {
    if (win && !win.isDestroyed()) {
      win.webContents.send('settings:changed', settings);
    }
  }
}

function createMainWindow() {
  if (mainWindow && !mainWindow.isDestroyed()) {
    if (mainWindow.isMinimized()) mainWindow.restore();
    mainWindow.show();
    mainWindow.focus();
    return mainWindow;
  }

  const winIcon = resolveIconPath(process.platform === 'win32');
  mainWindow = new BrowserWindow({
    width: 1320,
    height: 840,
    minWidth: 1020,
    minHeight: 640,
    frame: false,
    backgroundColor: settings.theme === 'frosted' ? '#F5F7FB' : '#0D0F14',
    icon: winIcon || undefined,
    show: false,
    webPreferences: {
      preload: PRELOAD_PATH,
      contextIsolation: true,
      nodeIntegration: false,
    },
  });

  mainWindow.loadURL(resolveAppUrl('?window=main'));
  const showMain = () => {
    if (mainWindow && !mainWindow.isDestroyed() && !process.argv.includes('--verify-ui')) {
      mainWindow.show();
      mainWindow.focus();
    }
  };
  mainWindow.once('ready-to-show', showMain);
  setTimeout(showMain, 800);

  mainWindow.on('close', (e) => {
    if (!isQuitting && !process.argv.includes('--verify-ui')) {
      e.preventDefault();
      mainWindow.hide();
    }
  });

  return mainWindow;
}

const ISLAND_COLLAPSED = { width: 580, height: 64 };
const ISLAND_EXPANDED = { width: 430, height: 475 };

function createIslandWindow() {
  if (islandWindow && !islandWindow.isDestroyed()) return islandWindow;

  const workArea = screen.getPrimaryDisplay().workArea;
  const x =
    settings.islandX >= workArea.x && settings.islandX <= workArea.x + workArea.width - 240
      ? settings.islandX
      : Math.round(workArea.x + (workArea.width - ISLAND_COLLAPSED.width) / 2);
  const y =
    settings.islandY >= workArea.y && settings.islandY <= workArea.y + workArea.height - 60
      ? settings.islandY
      : workArea.y + 8;

  islandWindow = new BrowserWindow({
    width: ISLAND_COLLAPSED.width,
    height: ISLAND_COLLAPSED.height,
    x,
    y,
    frame: false,
    transparent: true,
    resizable: false,
    alwaysOnTop: true,
    skipTaskbar: true,
    hasShadow: false,
    show: false,
    webPreferences: {
      preload: PRELOAD_PATH,
      contextIsolation: true,
      nodeIntegration: false,
    },
  });

  islandWindow.loadURL(resolveAppUrl('?window=island'));
  islandWindow.once('ready-to-show', () => {
    if (settings.islandVisible && !process.argv.includes('--verify-ui')) {
      islandWindow.showInactive();
    }
  });

  // Auto-collapse when focus leaves the Dynamic Island
  islandWindow.on('blur', () => {
    if (islandWindow && !islandWindow.isDestroyed() && !process.argv.includes('--verify-ui')) {
      islandWindow.webContents.send('island:collapse');
      resizeIsland(false);
    }
  });

  islandWindow.on('moved', () => {
    if (!islandWindow || islandWindow.isDestroyed()) return;
    const [nx, ny] = islandWindow.getPosition();
    settings.islandX = nx;
    settings.islandY = ny;
    saveSettings(settings);
  });

  return islandWindow;
}

function resizeIsland(expanded) {
  if (!islandWindow || islandWindow.isDestroyed()) return;
  const bounds = islandWindow.getBounds();
  const target = expanded ? ISLAND_EXPANDED : ISLAND_COLLAPSED;
  const centerX = bounds.x + Math.round(bounds.width / 2);
  const nextX = Math.max(8, centerX - Math.round(target.width / 2));
  islandWindow.setBounds({
    x: nextX,
    y: bounds.y,
    width: target.width,
    height: target.height,
  });
}

function setupTrayAndShortcuts() {
  if (process.argv.includes('--verify-ui')) return;
  try {
    const trayIconPath = resolveIconPath(process.platform === 'win32');
    const img = trayIconPath
      ? nativeImage.createFromPath(trayIconPath)
      : nativeImage.createEmpty();
    tray = new Tray(img);
    tray.setToolTip('AgentDock — 多 AI 分屏总控台 & App 美化注入中心');

    const rebuildMenu = () => {
      const menu = Menu.buildFromTemplate([
        {
          label: '打开多 AI 分屏总控台',
          click: () => {
            resizeIsland(false);
            if (islandWindow && !islandWindow.isDestroyed()) islandWindow.webContents.send('island:collapse');
            createMainWindow();
          },
        },
        {
          label: settings.islandVisible ? '隐藏桌面灵动岛 (Alt+Shift+A)' : '显示桌面灵动岛 (Alt+Shift+A)',
          click: () => {
            settings.islandVisible = !settings.islandVisible;
            saveSettings(settings);
            if (islandWindow && !islandWindow.isDestroyed()) {
              if (settings.islandVisible) islandWindow.show();
              else islandWindow.hide();
            }
            broadcastSettings();
            rebuildMenu();
          },
        },
        { type: 'separator' },
        {
          label: '退出 AgentDock',
          click: () => {
            isQuitting = true;
            ptyManager.killAll();
            wallpaperServer.stop();
            app.quit();
          },
        },
      ]);
      tray.setContextMenu(menu);
    };

    rebuildMenu();
    tray.on('double-click', () => createMainWindow());
  } catch {}

  try {
    globalShortcut.register('Alt+Shift+A', () => {
      if (!islandWindow || islandWindow.isDestroyed()) createIslandWindow();
      if (!islandWindow.isVisible()) {
        settings.islandVisible = true;
        saveSettings(settings);
        islandWindow.show();
        islandWindow.focus();
        broadcastSettings();
      } else {
        settings.islandVisible = false;
        saveSettings(settings);
        resizeIsland(false);
        islandWindow.hide();
        broadcastSettings();
      }
    });
  } catch {}
}

let cachedSnapshot = null;
let snapshotInFlight = null;
let telemetryWorker = null;
let workerReqSeq = 0;
const workerPending = new Map();

function ensureTelemetryWorker() {
  if (telemetryWorker) return telemetryWorker;
  try {
    telemetryWorker = new Worker(path.join(__dirname, 'services', 'telemetry-worker.mjs'));
    telemetryWorker.on('message', (msg) => {
      const cb = workerPending.get(msg?.id);
      if (cb) {
        workerPending.delete(msg.id);
        cb(msg?.ok ? msg.snap : null);
      }
    });
    telemetryWorker.on('error', () => {
      telemetryWorker = null;
    });
  } catch {
    telemetryWorker = null;
  }
  return telemetryWorker;
}

function getSnapshotOffThread() {
  if (snapshotInFlight) return snapshotInFlight;
  const w = ensureTelemetryWorker();
  if (!w) {
    cachedSnapshot = collectSnapshot(settings);
    return Promise.resolve(cachedSnapshot);
  }
  snapshotInFlight = new Promise((resolve) => {
    const id = ++workerReqSeq;
    const timer = setTimeout(() => {
      workerPending.delete(id);
      resolve(cachedSnapshot || collectSnapshot(settings));
    }, 8000);
    workerPending.set(id, (snap) => {
      clearTimeout(timer);
      if (snap) cachedSnapshot = snap;
      resolve(cachedSnapshot || { engines: [], sessions: [], ledger: { last14Days: [] } });
    });
    w.postMessage({ id, type: 'collect', settings });
  }).finally(() => {
    snapshotInFlight = null;
  });
  return snapshotInFlight;
}

function setupIpc() {
  ipcMain.handle('telemetry:snapshot', async () => {
    if (cachedSnapshot) {
      getSnapshotOffThread().catch(() => {});
      return cachedSnapshot;
    }
    return getSnapshotOffThread();
  });
  ipcMain.handle('settings:get', () => settings);
  ipcMain.handle('settings:update', (_ev, patch) => {
    settings = saveSettings({
      ...settings,
      ...patch,
      budgets5h: { ...settings.budgets5h, ...(patch?.budgets5h || {}) },
      cdp: {
        ...settings.cdp,
        ...(patch?.cdp || {}),
        customPaths: {
          ...(settings.cdp?.customPaths || {}),
          ...(patch?.cdp?.customPaths || {}),
        },
      },
    });
    if (mainWindow && !mainWindow.isDestroyed()) {
      mainWindow.setBackgroundColor(settings.theme === 'frosted' ? '#F7F5F0' : '#151514');
    }
    if (typeof patch?.islandVisible === 'boolean' && islandWindow && !islandWindow.isDestroyed()) {
      if (settings.islandVisible) islandWindow.showInactive();
      else islandWindow.hide();
    }
    broadcastSettings();
    return settings;
  });

  ipcMain.handle('dialog:pickDirectory', async () => {
    const res = await dialog.showOpenDialog(mainWindow, {
      properties: ['openDirectory'],
      defaultPath: settings.workspaceDir,
    });
    if (!res.canceled && res.filePaths[0]) {
      settings = saveSettings({ ...settings, workspaceDir: res.filePaths[0] });
      broadcastSettings();
      return res.filePaths[0];
    }
    return '';
  });

  ipcMain.handle('dialog:pickWallpaper', async () => {
    const res = await dialog.showOpenDialog(mainWindow, {
      properties: ['openFile'],
      filters: [{ name: 'Dynamic Video & Image Wallpapers', extensions: ['mp4', 'webm', 'mov', 'png', 'jpg', 'jpeg', 'webp', 'gif'] }],
    });
    if (!res.canceled && res.filePaths[0]) {
      settings = saveSettings({
        ...settings,
        cdp: { ...settings.cdp, wallpaperPath: res.filePaths[0] },
      });
      broadcastSettings();
      return res.filePaths[0];
    }
    return '';
  });

  ipcMain.handle('dialog:pickAppExe', async (_ev, appId) => {
    const res = await dialog.showOpenDialog(mainWindow, {
      properties: ['openFile'],
      filters: [{ name: 'Windows Executable', extensions: ['exe', 'cmd'] }],
    });
    if (!res.canceled && res.filePaths[0] && appId) {
      settings = saveSettings({
        ...settings,
        cdp: {
          ...settings.cdp,
          customPaths: {
            ...(settings.cdp?.customPaths || {}),
            [appId]: res.filePaths[0],
          },
        },
      });
      broadcastSettings();
      return res.filePaths[0];
    }
    return '';
  });

  ipcMain.handle('telemetry:handoff', async (_ev, { sessionId, goal }) => {
    const snap = cachedSnapshot || (await getSnapshotOffThread());
    return buildSessionHandoffPack(snap, sessionId, goal);
  });

  ipcMain.handle('clipboard:write', (_ev, text) => {
    clipboard.writeText(String(text || ''));
    return true;
  });

  // PTY & Multi-AI Orchestration
  ipcMain.handle('pty:create', (_ev, opts) =>
    ptyManager.createPane({ ...opts, cwd: opts?.cwd || settings.workspaceDir, settings })
  );
  ipcMain.on('pty:write', (_ev, { paneId, data }) => ptyManager.writePane(paneId, data));
  ipcMain.on('pty:resize', (_ev, { paneId, cols, rows }) => ptyManager.resizePane(paneId, cols, rows));
  ipcMain.handle('pty:kill', (_ev, paneId) => {
    ptyManager.killPane(paneId);
    return true;
  });
  ipcMain.handle('pty:broadcast', (_ev, { paneIds, promptText }) =>
    ptyManager.broadcastPrompt(paneIds || [], promptText || '')
  );
  ipcMain.handle('pty:relay', (_ev, payload) =>
    ptyManager.relayBetweenPanes({ ...payload, workspaceDir: settings.workspaceDir })
  );

  // CDP In-App Beautifier
  ipcMain.handle('cdp:scan', () => cdpBeautifier.scanTargets(settings.cdp?.customPaths || {}));
  ipcMain.handle('cdp:launch', (_ev, appId) =>
    cdpBeautifier.launchWithCdp(appId, settings.cdp?.customPaths || {})
  );
  ipcMain.handle('cdp:inject', async (_ev, { cdpConfig, appId }) => {
    if (cdpConfig) {
      settings = saveSettings({
        ...settings,
        cdp: {
          ...settings.cdp,
          ...cdpConfig,
          customPaths: {
            ...(settings.cdp?.customPaths || {}),
            ...(cdpConfig?.customPaths || {}),
          },
        },
      });
      broadcastSettings();
    }
    return cdpBeautifier.injectAll(settings.cdp, appId || 'all');
  });
  ipcMain.handle('cdp:revert', (_ev, appId) =>
    cdpBeautifier.revertAll(appId || 'all', settings.cdp?.customPaths || {})
  );
  ipcMain.handle('cdp:wallpapers', async () => {
    await wallpaperServer.start();
    return wallpaperServer.discoverLocalWallpapers();
  });

  // Ecosystem Sync, MCP Installer & Offline Ollama Summarizer
  ipcMain.handle('ecosystem:syncRules', (_ev, dir) =>
    syncWorkspaceRules(dir || settings.workspaceDir)
  );
  ipcMain.handle('ecosystem:installMcp', () => installMcpAndSkills());
  ipcMain.handle('ecosystem:summarize', (_ev, { text, model }) =>
    summarizeHandoffWithOllama(text || '', model || '')
  );

  // Window & Island Controls
  ipcMain.handle('window:control', (_ev, action) => {
    if (!mainWindow || mainWindow.isDestroyed()) return false;
    if (action === 'minimize') mainWindow.minimize();
    else if (action === 'maximize') {
      if (mainWindow.isMaximized()) mainWindow.unmaximize();
      else mainWindow.maximize();
    } else if (action === 'close') {
      mainWindow.hide();
    }
    return true;
  });

  ipcMain.handle('island:setExpanded', (_ev, expanded) => {
    resizeIsland(Boolean(expanded));
    return true;
  });

  ipcMain.handle('island:openMain', (_ev, targetTab) => {
    // Auto-collapse Dynamic Island whenever opening the Main Console!
    resizeIsland(false);
    if (islandWindow && !islandWindow.isDestroyed()) {
      islandWindow.webContents.send('island:collapse');
    }
    const win = createMainWindow();
    win.show();
    win.focus();
    if (targetTab) {
      win.webContents.send('nav:tab', targetTab);
    }
    return true;
  });

  ipcMain.handle('island:hide', () => {
    settings.islandVisible = false;
    saveSettings(settings);
    resizeIsland(false);
    if (islandWindow && !islandWindow.isDestroyed()) islandWindow.hide();
    broadcastSettings();
    return true;
  });
}

async function runVisualVerification(outDir) {
  fs.mkdirSync(outDir, { recursive: true });
  const wait = (ms) => new Promise((r) => setTimeout(r, ms));

  mainWindow.setSize(1320, 840);
  mainWindow.showInactive();
  await wait(1600);

  // 1. Capture Swiss Dark Split-Terminal Console
  settings = saveSettings({ ...settings, theme: 'swiss' });
  broadcastSettings();
  await wait(700);
  fs.writeFileSync(path.join(outDir, 'preview-dark.png'), (await mainWindow.webContents.capturePage()).toPNG());

  // 2. Capture Frosted Light Split-Terminal Console
  settings = saveSettings({ ...settings, theme: 'frosted' });
  broadcastSettings();
  await wait(700);
  fs.writeFileSync(path.join(outDir, 'preview-crystal-studio.png'), (await mainWindow.webContents.capturePage()).toPNG());

  // 3. Capture CDP In-App Beautifier Studio
  settings = saveSettings({ ...settings, theme: 'swiss' });
  broadcastSettings();
  mainWindow.webContents.send('nav:tab', 'beautifier');
  await wait(800);
  fs.writeFileSync(path.join(outDir, 'preview-collab.png'), (await mainWindow.webContents.capturePage()).toPNG());

  // 4. Capture 14-Day Quota & Precision Ledger
  mainWindow.webContents.send('nav:tab', 'quotas');
  await wait(700);
  fs.writeFileSync(path.join(outDir, 'preview-engines.png'), (await mainWindow.webContents.capturePage()).toPNG());

  // 5. Capture Floating Dynamic Island (Collapsed & Expanded in Frosted Light)
  settings = saveSettings({ ...settings, theme: 'frosted' });
  broadcastSettings();
  resizeIsland(false);
  islandWindow.showInactive();
  await wait(600);
  fs.writeFileSync(path.join(outDir, 'preview-island.png'), (await islandWindow.webContents.capturePage()).toPNG());

  await islandWindow.webContents.executeJavaScript('window.__forceIslandExpand && window.__forceIslandExpand(true)');
  resizeIsland(true);
  await wait(700);
  fs.writeFileSync(path.join(outDir, 'preview-flyout.png'), (await islandWindow.webContents.capturePage()).toPNG());

  // Restore clean default
  settings = saveSettings({ ...settings, theme: 'swiss' });
  isQuitting = true;
  ptyManager.killAll();
  wallpaperServer.stop();
  app.quit();
}

if (process.platform === 'win32') {
  app.setAppUserModelId('com.youzi.agentdock');
}

const gotSingleLock = process.argv.includes('--verify-ui') ? true : app.requestSingleInstanceLock();
if (!gotSingleLock) {
  app.quit();
} else {
  app.on('second-instance', () => {
    createMainWindow();
  });

  app.whenReady().then(async () => {
    await wallpaperServer.start();
    setupIpc();
    createMainWindow();
    createIslandWindow();
    setupTrayAndShortcuts();

    const verifyIdx = process.argv.indexOf('--verify-ui');
    if (verifyIdx !== -1 && process.argv[verifyIdx + 1]) {
      const outDir = path.resolve(process.argv[verifyIdx + 1]);
      mainWindow.webContents.once('did-finish-load', () => {
        runVisualVerification(outDir).catch((err) => {
          console.error(err);
          isQuitting = true;
          app.exit(1);
        });
      });
    }
  });
}

app.on('before-quit', () => {
  isQuitting = true;
  globalShortcut.unregisterAll();
  if (telemetryWorker) {
    telemetryWorker.terminate().catch(() => {});
    telemetryWorker = null;
  }
  ptyManager.killAll();
  wallpaperServer.stop();
});
