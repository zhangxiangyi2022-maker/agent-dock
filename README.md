# AgentDock v2.0

**Unified Multi-AI Split-Terminal Control Plane · Floating Quota Island · Zero-Patch CDP In-App Beautifier**

> Built with **Electron + Node.js + React 19 + Tailwind CSS v4 + `@xterm/xterm` + Windows ConPTY (`@lydell/node-pty`)** — **Zero PowerShell**.

---

## 核心特性 (v2.0 全面重构)

1. **多标签 / 1·2·3·4 分屏真终端总控台（对标数字生命卡兹克多模型协同工作流）**
   - 内置真实 `xterm.js + ConPTY` 交互式终端分屏矩阵，同屏并排操控 **`Claude Code`（统筹主脑）**、**`Codex CLI`（硬核执行与审查）**、**`Gemini CLI`（长文发散顾问）**、**`DeepSeek`**、**`OpenCode CLI`**、**`Cursor Agent`** 与本地 Git 终端。
   - **一键同步群发**与**跨屏脱敏转交审查（`P1 规划 → P2 执行编码` / `P1 产出 → P2 严苛审查`）**：自动提取隔壁分屏最近输出并附带工作区实时 `git diff --stat`，经本地密钥/PII 防火墙（`redactor.mjs`）脱敏后直接推入目标分屏。

2. **App 内部无损美化与动态壁纸注入中心（支持 7 款桌面端，含 MSIX 商店版）**
   - 自动探测 **`Antigravity IDE`、`Claude Desktop`（含微软商店 MSIX）、`OpenAI Codex / ChatGPT`（含 MSIX）、`Cursor`、`Windsurf`、`Trae`、`VS Code`**，并支持手动定位自定义 `.exe`。
   - 基于 **Chrome DevTools Protocol (CDP) WebSocket 实时注入** + 本地 `127.0.0.1` **HTTP 206 Range 动态视频流服务器**（`wallpaper-server.mjs`），**不修改任何一行官方安装包文件**，支持随时**一键无损还原**。
   - 内置 **8 套精选内嵌主题色板**、侧栏与主容器透光度（`surfaceAlpha`）+ `backdrop-filter` 真毛玻璃调节、「领域展开」切换炫光动画，并**自动扫描本机 Steam Wallpaper Engine 工坊视频/图片壁纸**嵌入客户端背景（失焦自动暂停视频 0% GPU 省电）。

3. **丝滑全圆角桌面灵动岛 & 「✦ 模型额度」面板**
   - 独立透明 Chromium 灵动岛小窗（全局快捷键 **`Alt+Shift+A`**，自带显眼 `×` 隐藏至托盘按钮，打开总控台或失焦时自动收回展开层）。
   - **智能识别活跃引擎**：未启动且零消耗的应用自动隐藏，拒绝满屏 `0%`；支持 **5h 剩余可用 % + 竖线时间基准** 与 **14 天 Token 精密消费战报**。
   - **「液态磨砂 (浅)」↔「瑞士精密 (深)」真双主题同步瞬切**：总控台、终端分屏与桌面灵动岛实时同步切换。

4. **极速纯 Node MCP 服务（`<50ms` 冷启动）**
   - `node electron/mcp-server.mjs` 提供标准 `JSON-RPC 2.0` stdio 工具（`agentdock_list_sessions`、`agentdock_read_session_handoff`、`agentdock_check_quotas`）。

---

## 快速运行与打包

```bash
# 安装依赖
npm install

# 运行核心引擎自动化测试
npm test

# 构建前端并启动桌面客户端
npm start

# 打包独立 Windows 免安装目录 (生成 release/win-unpacked/AgentDock.exe)
npm run pack:dir
```

## License

[MIT](./LICENSE)
