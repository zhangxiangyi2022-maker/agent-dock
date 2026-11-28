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

- **Desktop 桌面客户端优先 + 终端 CLI 双模接力**：自动扫描并识别本机已安装的 **Antigravity IDE、Claude Desktop、ChatGPT / Codex Desktop、Gemini Desktop、DeepSeek 桌面窗** 与对应 CLI。点击「唤起桌面端 ↗」即可一键复制脱敏接管包并直接拉起目标桌面 App（`Ctrl+V` 即可无缝续写）；同时保留终端文件引导自动注入。
- **全量 Token 用量账单与 API 等值美金核算**：实时聚合本机跨引擎 **今日消耗 Token、历史累计总吞吐 (`All-Time Gross Tokens`)、近 7 日每日消耗趋势柱状图**，并按旗舰 API 定价自动折算等值美金账单与 Prompt Cache 缓存省钱金额。
- **本机离线小模型智能浓缩 (`Ollama` + `DeepSeek` 兜底)**：长对话一键调用本机免费离线小模型（如 `qwen2.5:3b` / `deepseek-r1`）提炼为 4 段高密度架构师交接简报，零隐私外泄、零 Token 成本。
- **全量工程现场热插拔接管（非残缺摘要）**：从本地会话 JSONL 与 Git 仓库实时编译完整 **《工程状态接管包》**——包含 **第 1 轮初始需求 + 历次关键转向指令脉络 + 本会话已触碰/修改的文件清单 + 未提交 `git diff` 代码片段 + 最近完整有效上下文**。
- **原生 Win11 DWM 真透明模糊 + `cc-switch` 极简双栏**：主界面与顶部悬浮条直接透出并高斯模糊真实桌面壁纸，内置 **极透 / 冰晶 / 柔雾 / 实底** 四档通透度一键切换，单一职责绝不堆砌冗余卡片。
- **默认本地隐私脱敏 & 零信任安全**：生成接管包前自动在本地打码 API Keys、GitHub Tokens、JWT、PEM 私钥、数据库连接串、邮箱与手机号；DeepSeek Key 采用 Windows `DPAPI` 本机加密存储。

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
