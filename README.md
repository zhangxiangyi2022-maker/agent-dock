<div align="center">
  <img src="public/icon.png" alt="AgentDock Icon" width="88" />
  <h1>AgentDock</h1>
  <p><strong>Windows 桌面多 AI 状态条 · 5h 容量监控 · 跨端无损上下文接力</strong></p>
  <p><em>Clean Native Desktop Status Bar, 5h Quota Radar &amp; Privacy-First Context Handoff for Antigravity, Claude Code, Codex CLI &amp; Gemini CLI</em></p>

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

### 1. 原生 Windows DWM 真透明桌面主窗口（直接透出真实桌面壁纸，支持 4 档通透度一键调节）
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

- **四大本地 CLI 统一监控**：自动识别本机 `agy`、`claude`、`codex`、`gemini` 可执行文件、运行状态与活跃模型，本地统计 5h 滚动窗口消耗、重置倒计时与今日缓存命中省流（`Cache Read`）。
- **跨工具一键无损接力**：自动提取任意历史对话上下文 + 当前工作区 `git status` 分支与未提交变更，支持 **一键复制简报** 或 **直接拉起目标 CLI 终端注入上下文继续对话**。
- **默认本地隐私脱敏**：生成交接简报前，100% 在本地自动识别并打码 API Keys (`sk-*` / `sk-ant-*` / `AIza*`)、GitHub Tokens、JWT、PEM 私钥、数据库连接串、邮箱与手机号。
- **纯本地零信任安全**：仅绑定 `127.0.0.1` 随机端口 + 一次性会话鉴权 Token；只读取公开会话 JSONL 日志，绝不触碰任何登录态或密钥环，零外网请求。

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
