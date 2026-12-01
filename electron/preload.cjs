const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('agentdock', {
  // Telemetry & Settings
  getSnapshot: () => ipcRenderer.invoke('telemetry:snapshot'),
  getSettings: () => ipcRenderer.invoke('settings:get'),
  updateSettings: (patch) => ipcRenderer.invoke('settings:update', patch),
  pickDirectory: () => ipcRenderer.invoke('dialog:pickDirectory'),
  pickWallpaperFile: () => ipcRenderer.invoke('dialog:pickWallpaper'),
  pickAppExe: (appId) => ipcRenderer.invoke('dialog:pickAppExe', appId),
  buildHandoff: (sessionId, goal) => ipcRenderer.invoke('telemetry:handoff', { sessionId, goal }),
  copyText: (text) => ipcRenderer.invoke('clipboard:write', text),

  // Multi-Pane PTY Terminal & Khazix Orchestration
  createPty: (opts) => ipcRenderer.invoke('pty:create', opts),
  writePty: (paneId, data) => ipcRenderer.send('pty:write', { paneId, data }),
  resizePty: (paneId, cols, rows) => ipcRenderer.send('pty:resize', { paneId, cols, rows }),
  killPty: (paneId) => ipcRenderer.invoke('pty:kill', paneId),
  broadcastPrompt: (paneIds, promptText) => ipcRenderer.invoke('pty:broadcast', { paneIds, promptText }),
  relayPanes: (payload) => ipcRenderer.invoke('pty:relay', payload),

  // CDP In-App Beautifier (0DNANCY/agy-claude-style inspired)
  scanCdpApps: () => ipcRenderer.invoke('cdp:scan'),
  launchAppWithCdp: (appId) => ipcRenderer.invoke('cdp:launch', appId),
  injectCdp: (cdpConfig, appId) => ipcRenderer.invoke('cdp:inject', { cdpConfig, appId }),
  revertCdp: (appId) => ipcRenderer.invoke('cdp:revert', appId),
  listWallpapers: () => ipcRenderer.invoke('cdp:wallpapers'),

  // Ecosystem Sync, 1-Click MCP & Offline Ollama
  syncRules: (dir) => ipcRenderer.invoke('ecosystem:syncRules', dir),
  installMcp: () => ipcRenderer.invoke('ecosystem:installMcp'),
  summarizeHandoff: (text, model) => ipcRenderer.invoke('ecosystem:summarize', { text, model }),

  // Window & Dynamic Island Controls
  windowControl: (action) => ipcRenderer.invoke('window:control', action),
  setIslandExpanded: (expanded) => ipcRenderer.invoke('island:setExpanded', expanded),
  openMainFromIsland: (targetTab) => ipcRenderer.invoke('island:openMain', targetTab),
  hideIsland: () => ipcRenderer.invoke('island:hide'),

  // Live Event Subscriptions
  onPtyData: (cb) => {
    const handler = (_ev, payload) => cb(payload);
    ipcRenderer.on('pty:data', handler);
    return () => ipcRenderer.removeListener('pty:data', handler);
  },
  onPtyExit: (cb) => {
    const handler = (_ev, payload) => cb(payload);
    ipcRenderer.on('pty:exit', handler);
    return () => ipcRenderer.removeListener('pty:exit', handler);
  },
  onSettingsChanged: (cb) => {
    const handler = (_ev, next) => cb(next);
    ipcRenderer.on('settings:changed', handler);
    return () => ipcRenderer.removeListener('settings:changed', handler);
  },
  onSwitchTab: (cb) => {
    const handler = (_ev, tab) => cb(tab);
    ipcRenderer.on('nav:tab', handler);
    return () => ipcRenderer.removeListener('nav:tab', handler);
  },
  onIslandCollapse: (cb) => {
    const handler = () => cb();
    ipcRenderer.on('island:collapse', handler);
    return () => ipcRenderer.removeListener('island:collapse', handler);
  },
});
