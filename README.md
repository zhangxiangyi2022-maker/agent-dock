<div align="center">
  <img src="public/icon.png" alt="AgentDock Icon" width="88" />
  <h1>AgentDock</h1>
  <p><strong>Windows 原生透明桌面多 AI 状态条 · 5h 容量监控 · 全量工程现场热插拔接管</strong></p>
  <p><em>Native Win11 DWM Transparent Status Bar, 5h Quota Radar &amp; Full-State Session Takeover Hub for Antigravity, Claude Code, Codex, Gemini &amp; DeepSeek</em></p>

  <p>
    <a href="https://github.com/zhangxiangyi2022-maker/agent-dock/releases/latest">
      <img src="https://img.shields.io/badge/Download-Portable_ZIP_(Zero_Install)-18181b?style=for-the-badge" alt="Download Portable ZIP" />
    </a>
    <img src="https://img.shields.io/badge/Platform-Windows_10%2F11-2563eb?style=for-the-badge" alt="Windows 10/11" />
    <img src="https://img.shields.io/badge/Dependencies-Zero_(Native_.NET_%2B_WPF)-10b981?style=for-the-badge" alt="Zero Dependencies" />
    <img src="https://img.shields.io/badge/License-MIT-71717a?style=for-the-badge" alt="MIT License" />
  </p>
</div>

---

## 简介

同时使用 **Antigravity (`agy`)**、**Claude Code**、**Codex CLI**、**Gemini CLI** 时，最常见的痛点有两个：
1. **聊到一半突然撞上 5 小时窗口限流**，不知道哪个工具当前空闲、多久后重置；
2. **切工具时上下文断层**：想让另一个 CLI 接着改当前仓库，手动复制历史对话既麻烦又容易泄露 API Key。

**AgentDock** 是一个直接基于 Windows 系统内置原生组件运行的轻量级桌面工具（**零 Node/Python 依赖、无几百 MB 的 Electron 体积、解压双击即用**）：
- 默认采用类 **`cc-switch` / `shadcn` 极简双栏分割线架构**（无卡片堆砌、默认 **0% 后台动效开销**，专注信息密度与效率）；
- 同时内置可选的 **iOS 26 液态玻璃皮肤**（支持 60/120Hz 光标追随边缘折射与 Force Touch 三段式物理按压反馈，右上角一键切换）。

---

## 界面预览

### 0. 一图看懂全流程交互（桌面灵动岛预警 → 展开接管 → Crystal 工作台 → 5h 燃速账单）
<p align="center">
  <img src="assets/demo-agentdock.gif" alt="AgentDock End-to-End Walkthrough" width="92%" />
</p>

### 1. 原生 Windows DWM 真透明桌面主窗口（实时 MCP 4/4 徽章 + 4 档通透度一键调节）
<p align="center">
  <img src="assets/preview-crystal-studio.png" alt="AgentDock Native DWM Transparent Crystal Studio" width="100%" />
</p>

### 2. 桌面顶部透明悬浮条 & 下拉面板 (Native WPF DWM Blur)
<p align="center">
  <img src="assets/preview-island.png" alt="AgentDock Sheer Desktop Bar" width="540" />
</p>
<p align="center">
  <img src="assets/preview-flyout.png" alt="AgentDock Sheer Desktop Popover" width="460" />
</p>

### 3. 14 天精密战报、跨端同步 & 手机扫码控制台
<p align="center">
  <img src="assets/preview-engines.png" alt="AgentDock 14-Day Token Precision Report and 5h Quota List" width="100%" />
</p>
<p align="center">
  <img src="assets/preview-collab.png" alt="AgentDock AgentSync and Offline LAN Mobile QR" width="100%" />
</p>

### 4. 纯净实底 `cc-switch` 极简双栏模式（浅色 / 深色）
<p align="center">
  <img src="assets/preview-light.png" alt="AgentDock Clean Minimal Handoff View" width="100%" />
</p>
<p align="center">
  <img src="assets/preview-dark.png" alt="AgentDock Clean Dark Mode" width="100%" />
</p>

---

## 核心功能

- **`/agentdock` 原生 6 工具 MCP + 跨引擎点名外援（对标 `antigravity-codex` + `agent-sync`）**：内置零依赖标准 `JSON-RPC 2.0 stdio MCP` 服务（`AgentDock.ps1 -Mcp`），一键部署到 **Antigravity、Claude Code、Codex、Gemini CLI**。既可在新对话敲 `/agentdock 请接手 Claude 某个对话接着干`，也可直接让它调用 `agentdock_ask_peer` 在当前目录只读沙箱里直问 Codex / Claude / Gemini 第二意见；针对数百 MB 历史 JSONL 采用 **Head+Tail Seek 断点读取**，全引擎首次冷扫约 **1.5–2.0 秒**、热查询 **~20 ms**。
- **🔄 AgentSync + ⚖️ 双模并发 PK + 📱 手机局域网 QR 控制台（一包顶四套）**：
  - **`AgentSync`**：一键对齐 `AGENTS.md` / `CLAUDE.md` / `GEMINI.md` / `.cursorrules` 与 JSON 宿主 MCP，写入前自动异地备份；
  - **双模并发 PK**：同屏并发让两个模型带着真实未提交 `git diff` 同台作答与对比，避免“盲信失真”；
  - **Pocket 手机扫码控制台**：默认严守 `127.0.0.1` 零外网，手动开启零管理员权限局域网网关后生成纯离线 QR 码，同 Wi-Fi / Tailscale 下手机随时查 5h 额度、调 PK、看会话（全 API 强制一次性 Token 鉴权）。
- **桌面「灵动岛」主动限流预警 + 14 天精密战报卡 + `Alt+Shift+A`**：顶部悬浮胶囊实时监控 5 大工具 5h 水位与最近 15 分钟**燃速触顶预测（如 `~42k/m · 约2m触顶`）**；支持随时 **`Alt+Shift+A`** 全局呼出，下拉即看 **14 天趋势柱状图、今日/7天/本月/累计 4 栏、缓存读取/未缓存输入/总输出拆解**，并可一键复制文字战报或导出高清战报图 PNG。
- **全量 5 工具真解析 + DeepSeek 独立剥离 + 本机 Ollama 离线浓缩**：将 `deepseek-*` 消费从 Claude 官方 5h 账本完全剥离；长对话可一键调用本机离线 `Ollama` 小模型浓缩；接管包与 MCP 出站均经过本地私钥/邮箱/手机号正则脱敏，DeepSeek Key 走 Windows `DPAPI` 本机加密。

---

## 30 秒快速开始（免安装）

1. 在 [**Releases**](https://github.com/zhangxiangyi2022-maker/agent-dock/releases/latest) 下载 **`AgentDock-v1.0.0-win.zip`** 并解压到任意目录。
2. 双击 **`Install-Desktop-Shortcut.cmd`**（自动创建桌面快捷方式并启动），或直接双击 **`AgentDock.vbs`** 无黑框运行。

---

## 从源码自检与打包

无需安装 Visual Studio、Node.js 或 Python，直接在 PowerShell 运行：

```powershell
git clone https://github.com/zhangxiangyi2022-maker/agent-dock.git
cd agent-dock
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

## License

[MIT](./LICENSE)
