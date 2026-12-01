import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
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
const DIST_DIR = path.resolve(__dirname, '..', 'dist');
const PORT = Number(process.env.AGENTDOCK_PORT || 5188);

let settings = loadSettings();
const sseClients = new Set();

function broadcastEvent(type, payload) {
  const frame = `data: ${JSON.stringify({ type, payload })}\n\n`;
  for (const res of sseClients) {
    try {
      res.write(frame);
    } catch {
      sseClients.delete(res);
    }
  }
}

const wallpaperServer = new WallpaperServer();
const cdpBeautifier = new CdpBeautifier(wallpaperServer);
const ptyManager = new PtyManager(
  (paneId, data) => broadcastEvent('pty:data', { paneId, data }),
  (paneId, exitCode) => broadcastEvent('pty:exit', { paneId, exitCode })
);

const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'application/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.png': 'image/png',
  '.ico': 'image/x-icon',
  '.svg': 'image/svg+xml',
  '.json': 'application/json; charset=utf-8',
};

function readJson(req) {
  return new Promise((resolve) => {
    let body = '';
    req.on('data', (c) => (body += c));
    req.on('end', () => {
      try {
        resolve(body ? JSON.parse(body) : {});
      } catch {
        resolve({});
      }
    });
  });
}

function sendJson(res, obj, code = 200) {
  res.writeHead(code, {
    'Content-Type': 'application/json; charset=utf-8',
    'Cache-Control': 'no-store',
  });
  res.end(JSON.stringify(obj));
}

await wallpaperServer.start();

const server = http.createServer(async (req, res) => {
  const urlObj = new URL(req.url || '/', `http://127.0.0.1:${PORT}`);
  const p = urlObj.pathname;

  if (p === '/api/events') {
    res.writeHead(200, {
      'Content-Type': 'text/event-stream',
      'Cache-Control': 'no-cache',
      Connection: 'keep-alive',
    });
    res.write(':\n\n');
    sseClients.add(res);
    if (globalThis.__adDisconnectTimer) {
      clearTimeout(globalThis.__adDisconnectTimer);
      globalThis.__adDisconnectTimer = null;
    }
    globalThis.__adHadConn = true;
    req.on('close', () => {
      sseClients.delete(res);
      if (process.env.AGENTDOCK_AUTO_EXIT === '1' && globalThis.__adHadConn && sseClients.size === 0) {
        globalThis.__adDisconnectTimer = setTimeout(() => {
          if (sseClients.size === 0) {
            ptyManager.killAll();
            wallpaperServer.stop();
            process.exit(0);
          }
        }, 6000);
      }
    });
    return;
  }

  if (p === '/api/snapshot') return sendJson(res, collectSnapshot(settings));
  if (p === '/api/settings' && req.method === 'GET') return sendJson(res, settings);
  if (p === '/api/settings' && req.method === 'POST') {
    const patch = await readJson(req);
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
    broadcastEvent('settings:changed', settings);
    return sendJson(res, settings);
  }
  if (p === '/api/handoff' && req.method === 'POST') {
    const { sessionId, goal } = await readJson(req);
    return sendJson(res, buildSessionHandoffPack(collectSnapshot(settings), sessionId, goal));
  }
  if (p === '/api/pty/create' && req.method === 'POST') {
    const opts = await readJson(req);
    const out = await ptyManager.createPane({ ...opts, cwd: opts?.cwd || settings.workspaceDir, settings });
    return sendJson(res, out);
  }
  if (p === '/api/pty/write' && req.method === 'POST') {
    const { paneId, data } = await readJson(req);
    return sendJson(res, { ok: ptyManager.writePane(paneId, data) });
  }
  if (p === '/api/pty/resize' && req.method === 'POST') {
    const { paneId, cols, rows } = await readJson(req);
    ptyManager.resizePane(paneId, cols, rows);
    return sendJson(res, { ok: true });
  }
  if (p === '/api/pty/kill' && req.method === 'POST') {
    const { paneId } = await readJson(req);
    ptyManager.killPane(paneId);
    return sendJson(res, { ok: true });
  }
  if (p === '/api/pty/broadcast' && req.method === 'POST') {
    const { paneIds, promptText } = await readJson(req);
    return sendJson(res, ptyManager.broadcastPrompt(paneIds || [], promptText || ''));
  }
  if (p === '/api/pty/relay' && req.method === 'POST') {
    const body = await readJson(req);
    return sendJson(res, ptyManager.relayBetweenPanes({ ...body, workspaceDir: settings.workspaceDir }));
  }
  if (p === '/api/cdp/scan') return sendJson(res, await cdpBeautifier.scanTargets(settings.cdp?.customPaths || {}));
  if (p === '/api/cdp/launch' && req.method === 'POST') {
    const { appId } = await readJson(req);
    return sendJson(res, await cdpBeautifier.launchWithCdp(appId, settings.cdp?.customPaths || {}));
  }
  if (p === '/api/cdp/inject' && req.method === 'POST') {
    const { cdpConfig, appId } = await readJson(req);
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
      broadcastEvent('settings:changed', settings);
    }
    return sendJson(res, await cdpBeautifier.injectAll(settings.cdp, appId || 'all'));
  }
  if (p === '/api/cdp/revert' && req.method === 'POST') {
    const { appId } = await readJson(req);
    return sendJson(res, await cdpBeautifier.revertAll(appId || 'all', settings.cdp?.customPaths || {}));
  }
  if (p === '/api/cdp/wallpapers') {
    return sendJson(res, wallpaperServer.discoverLocalWallpapers());
  }
  if (p === '/api/ecosystem/sync' && req.method === 'POST') {
    const { dir } = await readJson(req);
    return sendJson(res, syncWorkspaceRules(dir || settings.workspaceDir));
  }
  if (p === '/api/ecosystem/install-mcp' && req.method === 'POST') {
    return sendJson(res, installMcpAndSkills());
  }
  if (p === '/api/ecosystem/summarize' && req.method === 'POST') {
    const { text, model } = await readJson(req);
    return sendJson(res, await summarizeHandoffWithOllama(text || '', model || ''));
  }

  // Serve static Vite bundle
  let rel = p === '/' ? 'index.html' : p.slice(1);
  let filePath = path.join(DIST_DIR, rel);
  if (!fs.existsSync(filePath) || fs.statSync(filePath).isDirectory()) {
    filePath = path.join(DIST_DIR, 'index.html');
  }
  if (!fs.existsSync(filePath)) {
    res.writeHead(404);
    res.end('Build not found');
    return;
  }
  const ext = path.extname(filePath).toLowerCase();
  res.writeHead(200, { 'Content-Type': MIME[ext] || 'application/octet-stream' });
  fs.createReadStream(filePath).pipe(res);
});

server.listen(PORT, '127.0.0.1', () => {
  console.log(`AGENTDOCK_BRIDGE_READY=http://127.0.0.1:${PORT}`);
});
