import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT_DIR = path.resolve(__dirname, '..');
const PORT = Number(process.env.AGENTDOCK_PORT || 5198);
const SELF_TEST = process.argv.includes('--self-test');

// Hide Node console window immediately when launched from Desktop shortcut
if (process.platform === 'win32' && !SELF_TEST && !process.env.AGENTDOCK_KEEP_CONSOLE) {
  try {
    const req = createRequire(import.meta.url);
    const localKoffi = path.join(ROOT_DIR, 'node_modules', 'koffi');
    const siblingKoffi = path.resolve(ROOT_DIR, '..', 'mirage-ai', 'node_modules', 'koffi');
    const koffi = req(fs.existsSync(localKoffi) ? 'koffi' : siblingKoffi);
    const k32 = koffi.load('kernel32.dll');
    const u32 = koffi.load('user32.dll');
    const GetConsoleWindow = k32.func('intptr __stdcall GetConsoleWindow()');
    const ShowWindow = u32.func('bool __stdcall ShowWindow(intptr hWnd, int nCmdShow)');
    const hCon = GetConsoleWindow();
    if (hCon) ShowWindow(hCon, 0);
  } catch {}
}

function findBrowserExe() {
  const candidates = [
    'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
    'C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe',
    path.join(process.env.LOCALAPPDATA || '', 'Microsoft\\Edge\\Application\\msedge.exe'),
    'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
  ];
  return candidates.find((p) => p && fs.existsSync(p)) || '';
}

function launchUiWindow() {
  const browserExe = findBrowserExe();
  if (!browserExe) return null;
  const profileDir = path.join(process.env.LOCALAPPDATA || os.tmpdir(), 'AgentDock', 'desktop-ui-profile');
  fs.mkdirSync(profileDir, { recursive: true });
  // On Windows 11 with Edge Startup Boost, the spawned stub hands off to the existing Edge process
  // and exits in ~50ms. Keep the Node server alive independently of the launcher stub!
  const child = spawn(
    browserExe,
    [
      `--app=http://127.0.0.1:${PORT}/?window=main`,
      `--user-data-dir=${profileDir}`,
      '--window-size=1340,850',
      '--no-first-run',
      '--no-default-browser-check',
    ],
    { detached: true, stdio: 'ignore', windowsHide: false }
  );
  child.unref();
  return child;
}

function checkExistingInstance() {
  return new Promise((resolve) => {
    const req = http.get(`http://127.0.0.1:${PORT}/api/settings`, { timeout: 500 }, (res) => {
      resolve(res.statusCode === 200);
      res.resume();
    });
    req.on('error', () => resolve(false));
    req.on('timeout', () => {
      req.destroy();
      resolve(false);
    });
  });
}

if (!SELF_TEST && (await checkExistingInstance())) {
  launchUiWindow();
  process.exit(0);
}

process.env.AGENTDOCK_PORT = String(PORT);
process.env.AGENTDOCK_AUTO_EXIT = '1';
await import('./bridge-server.mjs');

if (SELF_TEST) {
  console.log(`AGENTDOCK_DESKTOP_HOST_SELFTEST_OK=http://127.0.0.1:${PORT}`);
  process.exit(0);
}

launchUiWindow();
