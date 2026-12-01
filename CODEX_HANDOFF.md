# AgentDock v2.0 — Codex 工程交接文档（Electron + React + Tailwind 重构版）

> **工作目录**：`<REPO_ROOT>`
> **技术栈**：Electron 45 + Node.js (ESM) + React 19 + Vite 7 + Tailwind CSS v4 + `@xterm/xterm` + `@lydell/node-pty`（**已彻底移除旧版 PowerShell/WPF 壳子**，旧文件仅作本地未追踪备份存于 `_legacy_backup/` 并已加入 `.gitignore`）。

---

## 1. 当前架构与目录地图

- **`electron/main.mjs`**：Electron 主进程入口，管理无边框主窗口（`1320×840`）、透明常驻桌面灵动岛窗口（`?window=island`，失焦或打开主界面自动收起，`Alt+Shift+A` 全局唤起，系统托盘驻留）以及全部 IPC 通道。
- **`electron/preload.cjs`**：`contextBridge` 安全暴露 `window.agentdock` API。
- **`electron/bridge-server.mjs` + `src/bridge-client.js`**：独立本地 HTTP + SSE 调试/预览桥（`http://127.0.0.1:5188`），支持在外部浏览器或自动化环境中以完全一致的功能运行。
- **`electron/mcp-server.mjs`**：纯 Node.js JSON-RPC 2.0 stdio MCP 服务（`agentdock_list_sessions` / `agentdock_read_session_handoff` / `agentdock_check_quotas`）。
- **`electron/services/`**：
  - `pty-manager.mjs`：基于 `@lydell/node-pty`（含 `child_process` 管道兜底）管理多路交互式 CLI 分屏终端（`claude` / `codex` / `gemini` / `deepseek` / `opencode` / `cursor-agent` / `shell`），维护输出环形缓冲以支持**多窗同步广播**与**跨屏脱敏转交审查（`relayBetweenPanes`）**。
  - `telemetry-engine.mjs`：Head+Tail 极速只读解析 Claude（含 MSIX 沙盒目录）/ Codex（含 MSIX）/ Antigravity / Gemini 本地 JSONL（剥离 `deepseek-*` 模型账本），使用本地时区日期汇总 **5h 剩余可用 %**、**时间基准竖线比例 (`timeLeftFrac`)**、活跃引擎智能过滤（`isActive`）与 **14 天 Token 精密战报**。零私有接口轮询，无账号风控风险。
  - `cdp-beautifier.mjs` + `wallpaper-server.mjs`：借鉴 `0DNANCY/agy-claude-style`，自动探测 **7 款桌面端**（Antigravity / Claude Desktop MSIX·EXE / OpenAI Codex MSIX / Cursor / Windsurf / Trae / VS Code，支持手动定位 `.exe`），通过原生 WebSocket CDP 实时无损注入 8 套主题色板、真毛玻璃（含 `surfaceAlpha`）、领域展开炫光与本地 HTTP 206 Range 视频壁纸（自动扫描本机 Steam Wallpaper Engine 目录），支持一键无损还原（`REVERT_EXPRESSION`）。
  - `redactor.mjs` & `settings-store.mjs`：出站密钥/PII 正则脱敏与原子化 JSON 配置存储。
- **`src/`**：
  - `App.jsx` / `styles.css`：主壳层与 `瑞士精密 (swiss)` 深色 ↔ `液态磨砂 (frosted)` 浅色双套 CSS 变量体系。
  - `components/SplitConsoleView.jsx` & `TerminalPane.jsx`：多标签 + `1 / 2 / 3 / 4` 分屏 `xterm.js` 真终端总控台与底部卡兹克协同派单栏。
  - `components/CdpStudioView.jsx`：App 内部无损美化与动态壁纸注入中心。
  - `components/QuotaLedgerView.jsx`：14 天消费战报与 5 引擎时间基准矩阵。
  - `components/DynamicIsland.jsx`：独立圆润灵动岛与 `✦ 模型额度` 弹出层。
- **`test/core.test.mjs`**：`node:test` 核心引擎自动化单测。
- **`docs/codex-handoff/`**：保留了竞品调研、量子位投稿草稿与 OpenAI OSS 申请资料供后续更新参考。

---

## 2. 常用命令（Windows 下使用 `npm.cmd` 或 `cmd /c`）

| 操作 | 命令 |
|---|---|
| 前端构建 | `cmd /c "npm run build:web"` |
| 核心引擎测试 | `node --test test/core.test.mjs` |
| 启动桌面应用 | `cmd /c "npm start"` 或直接运行打包后的 `release\win-unpacked\AgentDock.exe` |
| 打包独立 `.exe` 目录 | `cmd /c "npm run pack:dir"` |
| 启动 Web 预览桥 | `node electron/bridge-server.mjs` |

---

## 3. 设计红线与注意事项

1. **禁止恢复 PowerShell 启动器**；打包配置保持 `"asar": false` 以确保 `@lydell/node-pty` 的 Windows `conpty.dll` / `.node` 原生模块正常加载。
2. **CDP 注入保持零文件篡改与零私有风控轮询**：仅通过 `Page.addScriptToEvaluateOnNewDocument` 与 `Runtime.evaluate` 注入 DOM 样式与壁纸节点，绝不修改宿主安装目录 `resources/app.asar`，绝不提取宿主私有 `--csrf_token`。
3. **出站脱敏**：所有跨分屏转交（`relayBetweenPanes`）、群发（`broadcastPrompt`）与会话接管包必须经过 `redactText`。

---

## 4. 待你接手后跟进 / 人工实测项

- 在真实 Windows 桌面双击 `AgentDock.exe`（或桌面快捷方式 `AgentDock.lnk`）验证托盘图标、`Alt+Shift+A` 全局热键与透明灵动岛在多显示器 DPI 下的拖动体验；
- 在 `App 内嵌美化中心` 点击「以美化调试模式拉起」测试对本机 Antigravity / Claude Desktop 注入主题与 Wallpaper Engine MP4 壁纸后的实际观感；
- 满意后可将 `v2.0` 提交推送到 GitHub，并同步刷新 `docs/codex-handoff/03_QBITAI_PITCH_ARTICLE.md` 中的技术栈描述（从旧版 WPF 更新为新版 Electron + 多分屏协同 + CDP 美化）。
