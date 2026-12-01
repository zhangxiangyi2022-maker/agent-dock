import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';

const DATA_DIR = path.join(process.env.LOCALAPPDATA || path.join(os.homedir(), '.agentdock'), 'AgentDock');
const SETTINGS_FILE = path.join(DATA_DIR, 'settings-v2.json');

export const DEFAULT_SETTINGS = {
  theme: 'swiss', // 'frosted' (液态磨砂浅色) | 'swiss' (瑞士精密深色)
  workspaceDir: process.cwd(),
  islandVisible: true,
  islandX: -1,
  islandY: -1,
  deepseekApiKey: '',
  deepseekModel: 'deepseek-chat',
  budgets5h: {
    claude: 800000,
    agy: 1200000,
    codex: 1000000,
    gemini: 1500000,
    deepseek: 3000000,
  },
  cdp: {
    preset: 'claude', // claude | obsidian | frosted | nord | catppuccin | rosepine | tokyo | emerald
    mode: 'dark', // dark | light
    glassBlur: 18,
    surfaceAlpha: 78,
    smoothCaret: true,
    capsuleComposer: true,
    wallpaperPath: '',
    wallpaperOpacity: 32,
    wallpaperBlur: 4,
    wallpaperDim: 42,
    pauseOnBlur: true,
    domainBurst: true,
    customPaths: {},
  },
};

export function loadSettings() {
  try {
    if (fs.existsSync(SETTINGS_FILE)) {
      const raw = JSON.parse(fs.readFileSync(SETTINGS_FILE, 'utf8'));
      return {
        ...DEFAULT_SETTINGS,
        ...raw,
        budgets5h: { ...DEFAULT_SETTINGS.budgets5h, ...(raw.budgets5h || {}) },
        cdp: {
          ...DEFAULT_SETTINGS.cdp,
          ...(raw.cdp || {}),
          customPaths: {
            ...DEFAULT_SETTINGS.cdp.customPaths,
            ...(raw.cdp?.customPaths || {}),
          },
        },
      };
    }
  } catch {
    // ignore corrupt config and use defaults
  }
  return structuredClone(DEFAULT_SETTINGS);
}

export function saveSettings(next) {
  try {
    fs.mkdirSync(DATA_DIR, { recursive: true });
    const tmp = `${SETTINGS_FILE}.tmp`;
    fs.writeFileSync(tmp, JSON.stringify(next, null, 2), 'utf8');
    fs.renameSync(tmp, SETTINGS_FILE);
  } catch {
    // ignore write race
  }
  return next;
}
