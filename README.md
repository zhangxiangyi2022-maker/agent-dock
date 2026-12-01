<div align="center">
  <img src="public/icon.png" alt="AgentDock Icon" width="88" />
  <h1>AgentDock v2.0</h1>
  <p><strong>Unified Multi-AI Split-Terminal Control Plane · Floating Quota Dynamic Island · 5-Tool MCP Bridge · Zero-Patch CDP In-App Beautifier</strong></p>
  <p>
    <em>专为多模型重度开发者打造的 Windows 桌面 AI 总控台：同屏并排统御 Claude Code · OpenAI Codex · Gemini CLI · Antigravity · Cursor · DeepSeek，内置跨屏脱敏转交审查、5h 灵动岛额度雷达、四端规则双向对齐与无损动态壁纸注入。</em>
  </p>
  <p>
    <a href="https://github.com/zhangxiangyi2022-maker/agent-dock/releases/latest"><img src="https://img.shields.io/github/v/release/zhangxiangyi2022-maker/agent-dock?style=flat-square&color=2563eb" alt="Latest Release" /></a>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0ea5e9?style=flat-square" alt="Platform" />
    <img src="https://img.shields.io/badge/Runtime-Electron%20%2B%20Node%20ConPTY-10b981?style=flat-square" alt="Runtime" />
    <img src="https://img.shields.io/badge/PowerShell-Zero%20Dependency-8b5cf6?style=flat-square" alt="Zero PowerShell" />
    <a href="./LICENSE"><img src="https://img.shields.io/badge/License-MIT-f59e0b?style=flat-square" alt="MIT License" /></a>
  </p>
</div>

<p align="center">
  <img src="assets/demo-agentdock.gif" alt="AgentDock v2.0 Live Demo" width="900" />
</p>

---

## Why AgentDock v2.0? / 核心亮点

### 1. Multi-Agent Split-Terminal Matrix (多模型真终端分屏总控台)
- Built on real **`@xterm/xterm` + Windows ConPTY (`@lydell/node-pty`)** with **1 / 2 / 3 / 4-pane** split layouts and workspace tabs.
- Pre-configured profiles for **`Claude Code`**, **`Codex CLI`**, **`Gemini CLI`**, **`DeepSeek`**, **`OpenCode CLI`**, **`Cursor Agent`**, and local Git shell.
- **1-Click Broadcast & Redacted Cross-Pane Review (`P1 规划 → P2 执行编码` / `P1 产出 → P2 严苛审查`)**: Automatically captures peer terminal output + live `git diff --stat`, scrubs API keys / JWTs / PII locally via `redactor.mjs`, and dispatches directly into the target agent pane.

### 2. Zero-Patch In-App CDP Beautifier (7 款客户端无损美化与动态壁纸注入 · 含微软商店 MSIX)
- Auto-detects **`Antigravity IDE`**, **`Claude Desktop` (incl. Microsoft Store MSIX)**, **`OpenAI Codex / ChatGPT Desktop` (incl. MSIX)**, **`Cursor`**, **`Windsurf`**, **`Trae`**, and **`VS Code`**, plus custom `.exe` path binding.
- Injects live **8 curated glass themes**, adjustable sidebar/editor translucency (`surfaceAlpha`), `backdrop-filter` blur, **"Domain Expansion" (`领域展开`)** theme-switch burst, and **Steam Wallpaper Engine (`AppID 431960`)** / local `MP4 / WebM / GIF` video backgrounds via Chrome DevTools Protocol WebSocket + local `HTTP 206 Range` streaming — **modifying zero bytes of official app installations** with 1-click lossless revert.

### 3. Floating Quota Dynamic Island & 14-Day Token Ledger (桌面灵动岛 & 14 天额度账本)
- Standalone frameless transparent Chromium Dynamic Island (`Alt+Shift+A` global shortcut) with active-engine filtering, **5-hour rolling remaining % + time-baseline tick**, and **14-day token consumption breakdown**.
- Instant dual-theme sync between **Swiss Precision Dark (`深色精密`)** and **Liquid Frosted Light (`液态浅色`)** across console, terminals, and Dynamic Island.

### 4. Cross-Agent Ecosystem Sync & 5-Tool Pure Node MCP (`<50ms` Cold Start)
- **AgentSync**: Bidirectionally aligns `AGENTS.md` ↔ `CLAUDE.md` ↔ `GEMINI.md` ↔ `.cursorrules` with automatic `.agentdock.bak` backups.
- **1-Click `/agentdock` MCP & Skill Installer**: Registers `electron/mcp-server.mjs` across Claude Code, Codex CLI (`config.toml`), Cursor, Gemini CLI, and Antigravity:
  - `agentdock_list_sessions` · `agentdock_read_session_handoff` · `agentdock_check_quotas` · `agentdock_sync_configs` · `agentdock_ask_peer`
- **Offline Ollama Session Summarizer**: Optional `127.0.0.1:11434` local LLM compression so zero code or history leaves your machine.

---

## Screenshots / 界面预览

| Swiss Precision Dark (分屏总控台 · 深色) | Liquid Frosted Light (CDP 无损美化 · 浅色) |
| :---: | :---: |
| ![Dark Console](assets/preview-dark.png) | ![Light CDP Studio](assets/preview-light.png) |

| Cross-Agent Quota Ledger (14 天额度战报) | Floating Dynamic Island (桌面灵动岛 `Alt+Shift+A`) |
| :---: | :---: |
| ![Quota Ledger](assets/preview-engines.png) | ![Dynamic Island](assets/preview-flyout.png) |

---

## Download & Quick Start / 下载与快速运行

### Option A: Portable Windows Release (免安装便携版)
1. Download **`AgentDock-v2.0.0-win-x64.zip`** from [**GitHub Releases**](https://github.com/zhangxiangyi2022-maker/agent-dock/releases/latest), unzip, and run `AgentDock.exe`.
2. **Windows SmartScreen 首次启动说明 (First-Launch Note)**:
   > Because this independent open-source binary is not signed with a commercial EV certificate yet, Windows Defender SmartScreen may show *"Windows protected your PC / Windows 已保护你的电脑"* on first launch. Click **`More info (更多信息)`** → **`Run anyway (仍要运行)`** once to start, or run directly from source below.

### Option B: Run or Pack from Source (源码运行与打包)
```bash
# 1. Install dependencies
npm install

# 2. Run automated core unit tests (Redactor, Telemetry, HTTP 206, ConPTY, AgentSync & 5-Tool MCP)
npm test

# 3. Build web bundle & launch Electron desktop app
npm start

# 4. Package standalone portable directory -> release/win-unpacked/AgentDock.exe
npm run pack:dir
```

---

## Companion Project / 姊妹项目

Want OS-level hardware-accelerated transparent dynamic video skins behind **any** desktop AI window (even without CDP debug flags)? Check out [**MirageAI v2.0**](https://github.com/zhangxiangyi2022-maker/mirage-ai).

## License

Released under the [MIT License](./LICENSE).
