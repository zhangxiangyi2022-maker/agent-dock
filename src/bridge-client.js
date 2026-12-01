// Seamless HTTP + SSE polyfill when opened in standalone browser / preview mode outside Electron preload
if (typeof window !== 'undefined' && !window.agentdock) {
  const listeners = {
    'pty:data': new Set(),
    'pty:exit': new Set(),
    'settings:changed': new Set(),
    'nav:tab': new Set(),
    'island:collapse': new Set(),
  };

  try {
    const es = new EventSource('/api/events');
    es.onmessage = (ev) => {
      try {
        const { type, payload } = JSON.parse(ev.data);
        if (listeners[type]) {
          for (const fn of listeners[type]) fn(payload);
        }
      } catch {}
    };
  } catch {}

  const post = async (url, body = {}) => {
    const r = await fetch(url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    });
    return r.json();
  };

  window.agentdock = {
    getSnapshot: () => fetch('/api/snapshot').then((r) => r.json()),
    getSettings: () => fetch('/api/settings').then((r) => r.json()),
    updateSettings: (patch) => post('/api/settings', patch),
    pickDirectory: async () => '',
    pickWallpaperFile: async () => '',
    pickAppExe: async () => '',
    buildHandoff: (sessionId, goal) => post('/api/handoff', { sessionId, goal }),
    copyText: async (text) => {
      try { await navigator.clipboard.writeText(text); } catch {}
      return true;
    },
    createPty: (opts) => post('/api/pty/create', opts),
    writePty: (paneId, data) => void post('/api/pty/write', { paneId, data }),
    resizePty: (paneId, cols, rows) => void post('/api/pty/resize', { paneId, cols, rows }),
    killPty: (paneId) => post('/api/pty/kill', { paneId }),
    broadcastPrompt: (paneIds, promptText) => post('/api/pty/broadcast', { paneIds, promptText }),
    relayPanes: (payload) => post('/api/pty/relay', payload),
    scanCdpApps: () => fetch('/api/cdp/scan').then((r) => r.json()),
    launchAppWithCdp: (appId) => post('/api/cdp/launch', { appId }),
    injectCdp: (cdpConfig, appId) => post('/api/cdp/inject', { cdpConfig, appId }),
    revertCdp: (appId) => post('/api/cdp/revert', { appId }),
    listWallpapers: () => fetch('/api/cdp/wallpapers').then((r) => r.json()),
    syncRules: (dir) => post('/api/ecosystem/sync', { dir }),
    installMcp: () => post('/api/ecosystem/install-mcp', {}),
    summarizeHandoff: (text, model) => post('/api/ecosystem/summarize', { text, model }),
    windowControl: async () => true,
    setIslandExpanded: async () => true,
    openMainFromIsland: async () => {
      window.location.href = '/?window=main';
      return true;
    },
    hideIsland: async () => true,
    onPtyData: (cb) => {
      listeners['pty:data'].add(cb);
      return () => listeners['pty:data'].delete(cb);
    },
    onPtyExit: (cb) => {
      listeners['pty:exit'].add(cb);
      return () => listeners['pty:exit'].delete(cb);
    },
    onSettingsChanged: (cb) => {
      listeners['settings:changed'].add(cb);
      return () => listeners['settings:changed'].delete(cb);
    },
    onSwitchTab: (cb) => {
      listeners['nav:tab'].add(cb);
      return () => listeners['nav:tab'].delete(cb);
    },
    onIslandCollapse: (cb) => {
      listeners['island:collapse'].add(cb);
      return () => listeners['island:collapse'].delete(cb);
    },
  };
}
