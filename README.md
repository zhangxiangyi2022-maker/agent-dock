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

### 3. 纯净实底 `cc-switch` 极简双栏模式（浅色 / 引擎列表 / 深色）
<p align="center">
  <img src="assets/preview-light.png" alt="AgentDock Clean Minimal Handoff View" width="100%" />
</p>
<p align="center">
  <img src="assets/preview-engines.png" alt="AgentDock Engines and 5h Quota List" width="100%" />
</p>
<p align="center">
  <img src="assets/preview-dark.png" alt="AgentDock Clean Dark Mode" width="100%" />
</p>

---

## 核心功能

- **`/agentdock` 原生斜杠插件 + MCP 跨端直读（彻底告别手动 Ctrl+V）**：内置零依赖标准 `JSON-RPC 2.0 stdio MCP` 服务（`AgentDock.ps1 -Mcp`），一键部署到 **Antigravity、Claude Code、Codex、Gemini CLI**。切工具时只需在新对话敲一句 **`/agentdock 请接手 Claude 某个对话接着干`**，即可按当前仓库 `cwd` 严格隔离检索并拉取精准工程状态（初始目标、指令脉络、已改文件、Git Diff 与脱敏上下文）；针对数百 MB 的超长历史 JSONL 采用 **Head+Tail Seek 断点读取**，全引擎首次冷扫压至 **1.5 秒内**、热查询 **~20 ms**。
- **桌面「灵动岛」主动限流预警 + 5h 燃速预测 + 全局热键 `Alt+Shift+A`**：顶部悬浮胶囊实时监控 5 大工具 5h 限流窗口与最近 15 分钟**燃速预测（如 `~42k/m · 约2m触顶`）**；任意引擎逼近上限（`≥ 85%` 或预计 25 分钟内触顶）自动亮出 **「⚡ 切空闲引擎」** 快捷胶囊，并支持随时按 **`Alt+Shift+A`** 全局唤起或收起灵动岛，一键直达目标 **Desktop 桌面客户端**（Antigravity IDE / Claude Desktop / ChatGPT / Gemini / DeepSeek）。
- **全量 5 工具真解析 + DeepSeek 独立剥离**：原生只读解析 Antigravity (`transcript.jsonl` 自动反推仓库目录)、Claude Code、Codex CLI 与 **Gemini CLI (`session-*.jsonl` + `.project_root`)**；将兼容套壳调用的 `deepseek-*` 用量从 Claude 官方 5h 账本中独立剥离。
- **全量 Token 用量账单与本机 Ollama 离线浓缩**：聚合今日吞吐、历史共计总吞吐、7 日柱状图与 API 等值美金核算；长对话可一键调用本机免费离线 `Ollama` 小模型浓缩为 4 段高密度架构师交接简报。
- **原生 Win11 DWM 真透明模糊 + `cc-switch` 极简双栏 + 零信任安全**：仅绑定 `127.0.0.1` 随机端口，接管包与 MCP 出站均经过本地私钥/邮箱/手机号正则脱敏，DeepSeek Key 走 Windows `DPAPI` 本机加密。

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
