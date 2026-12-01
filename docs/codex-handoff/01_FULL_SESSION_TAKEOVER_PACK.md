# AgentDock 全量工程状态接管包（Session Takeover Pack）

> 本文件由 `AgentDock` 自带接管引擎扫描当前会话（`agy:9ae9aaa9-6923-48fc-adbb-7c7d1f140956`，共 310+ 轮交互）生成，并补充了与 `AgentDock` 直接相关的工程演进脉络、踩坑记录与设计决策，供 **Codex** 无缝接手开发与验收。

---

## 1. 会话现场概览
- **前序引擎**: Antigravity IDE（`agi` / `agy` 会话 `9ae9aaa9-6923-48fc-adbb-7c7d1f140956`）
- **核心项目目录**: `<REPO_ROOT>`
- **父工作区目录**: `e:\YouziAAA\antigravity 1`（同工作区另有暂停维护的 [mirage-ai](file:///e:/YouziAAA/antigravity%201/mirage-ai/README.md) `v0.1.0` 动态壁纸皮肤工具，以及根目录历史 Chrome/Edge 扩展 `ai-chat-relay`；`AGENTS.md` 规定长期协作五条沟通规矩）
- **线上仓库与发布**:
  - GitHub: `https://github.com/zhangxiangyi2022-maker/agent-dock`
  - 分支 / HEAD: `main` @ `af5be70`
  - 最新 Release: `v1.0.0`（便携包 `dist\AgentDock-v1.0.0-win.zip`，`250,404` 字节）

---

## 2. 用户目标与历次关键决策脉络（防失忆锚点）

按时间线还原用户在本项目的核心诉求与拍板决策：
1. **初始动机（开源 + 申领 OpenAI Codex for OSS 会员）**：看到 X 上开发者用开源 AI 工具申请 OpenAI「Codex for Open Source」（免费 6 个月 ChatGPT Pro，入口 `https://openai.com/form/codex-for-oss/`），决定把真正高频刚需的本地工具做成高质量开源项目。
2. **明确差异化定位**：不只做网页端扩展，而是要做 **Windows 原生桌面客户端可用、可联动真实桌面端（Antigravity / Claude Desktop / ChatGPT Desktop / Gemini / DeepSeek）** 的「桌面 AI 灵动岛 + 跨工具接力中枢」；另一个桌面动态壁纸项目 `MirageAI` 发完 `v0.1.0` 后先待避，集中打磨 `AgentDock`。
3. **投稿量子位（QbitAI）目标**：完善项目后准备投稿「量子位」公众号，因此极度重视 **真机可用性、零隐私泄露演示图/GIF、可量化性能指标、以及全网差异化护城河**。
4. **第一轮竞品调研与性能硬改造（已合并推送 `711ba54` → `519f2de`）**：
   - 研究 NPM/GitHub/Reddit 上的 `ccusage`、`claude-pace`、`Usagebar`、`Openbar`、`cc-switch`、`samemind`；
   - 新增原生 `JSON-RPC 2.0 stdio` MCP（`/agentdock` 插件）、按仓库目录与 `Session` 隔离、超大 JSONL 头尾断点读取（`ReadHeadAndTailLines` + `FastFileCache`）、5h 15分钟燃速预测（`burnTokensPerMin` / `etaMinutesLeft` / `paceLabel`）、Win32 全局热键 `Alt+Shift+A`、5 帧无隐私循环演示动图 `assets/demo-agentdock.gif`。
5. **吸收 12 条 X 爆款帖子，拍板「4 合 1 全面升级」（已合并推送 `af5be70`）**：
   - 用户提供 12 条 X 贴，重点对标 `@cheery9998` 推荐的四件套（`agent-sync`、`antigravity-codex`、`f5`、`pocketagents`），决定让 AgentDock **「别人装 4 个工具，我们 1 个单包全包」**：
     1. `AgentSync`（规则 + JSON MCP 互同步 + 本地备份）
     2. Read-only Peer Query（`agentdock_ask_peer`，通过 MCP/UI 在当前目录只读沙箱直问外援）
     3. Dual-Engine Parallel PK（左右并发对照 + Git Diff 与核对清单，吸收 `@addyosmani` 核对思路）
     4. Pocket 零管理员权限局域网 QR 手机控制台（`TcpListener` 网关 + 离线 QR + Token 鉴权）
   - 界面纪律吸收 `@chasen_liao` / `@DZhao63405` 的克制排版（禁花哨标签墙/卡片套卡片），文案吸收 `@1nhkjltx`（去 AI 味）。
6. **吸收用户暗色「14 天 Token 精密战报卡」实拍需求（已合并推送 `af5be70`）**：
   - 按用户发来的暗色浮卡截图，在灵动岛展开面板和 Crystal Studio「用量与账单」页实现 **14 天双色趋势柱状图（白柱 + 当天青柱）、今日 / 近 7 天 / 本月 / 累计 4 栏、缓存读取 / 未缓存输入 / 总输出拆解、活跃天数、总请求数、`复制战报` 与 `导出战报图 PNG`**。
7. **未尽事宜与交接目的**：
   - 用户要求检索最开始发的「领会员 / `@DDdxx6`（开源小新） & `野生变量`」两篇 X 原帖链接（因当时浏览器扩展未连接，未能实时抓到具体 status URL，需严谨告知勿编造）；
   - 将整个工程与配套投稿/申领材料打包交接给 **Codex**，便于后续真机验收、继续维护和开源发布。

---

## 3. 核心工程坑点与已落地解法（改代码前必看）

1. **`AgentSync` 哈希误报 UTF-8 BOM 漂移**
   - 现象：Windows 上某些编辑器保存的 `AGENTS.md` / `CLAUDE.md` 带 UTF-8 BOM（`EF BB BF`），而 `AgentSync` 按无 BOM UTF-8 写入后，按全文件字节算 SHA-256 会被判定为 `inSync = false`。
   - 已修复：`AgentSync.ComputeShortSha256` 会检测并跳过前 3 字节 `EF BB BF`，仅对正文字节算摘要。后续修改同步逻辑时请保持正文对齐语义。
2. **Windows 非管理员无法用 `HttpListener` 直接监听局域网 IP**
   - 现象：`HttpListener` 监听 `http://+:port/` 或局域网 IP 需要管理员运行 `netsh http add urlacl`，否则直接抛 `HttpListenerException`（拒绝访问），违背“便携免安装零 UAC”原则。
   - 已修复：`LocalWebServer` 始终让 `HttpListener` 仅监听 `127.0.0.1:<_port>`；仅在用户手动开启局域网模式时，额外起一个无需管理员权限的 `TcpListener(IPAddress.Any, 0)`，在 `ForwardLanClient` 中解析 HTTP 头、**重写 `Host: 127.0.0.1:<_port>` 与 `Connection: close`** 后转发到本地回环。切勿改回 `http://+:`。
3. **DeepSeek 消费污染 Claude 5h 额度**
   - 现象：用户在 Claude Code 中配置兼容接口跑 `deepseek-chat` / `deepseek-reasoner`，日志文件仍落在 `~/.claude/projects/` 下。
   - 已修复：`TelemetryScanner` 在解析事件层按 `IsDeepSeekModel` 剥离，将 DeepSeek 消费单列到 `deepseek` 引擎，防止误报 Claude 官网 5h 限流。
4. **超长历史日志冷扫卡顿 & 热翻页深度平衡**
   - 机制：`TelemetryScanner` 对大文件采用 `ReadHeadAndTailLines` + `FastFileCache`（冷查 `< 2s`），需要完整翻页历史时升级全文件读取。修改解析器时注意不要在 `agentdock_list_sessions` / 冷启动路径引入阻塞式全盘全文件扫描。
5. **UI 与隐私红线**
   - Web 前端严禁 `innerHTML`；所有出站交接包、MCP 返回、`LocalWebServer` 返回 Settings 复制件（`CreateSanitizedCopyForWeb`）均不得包含真实 Key / 密文 / 私人邮箱 / 手机号 / 项目敏感路径。

---

## 4. `AgentDock` 核心文件变更清单（截至 `af5be70`）

- 核心新增：`src\AgentSync.cs`、`src\PeerRunner.cs`、`src\QrEncoder.cs`
- 核心修改：`AgentDock.ps1`（`$csNames`）、`src\Models.cs`、`src\SettingsStore.cs`、`src\TelemetryScanner.cs`、`src\LocalWebServer.cs`、`src\McpServer.cs`（`1.4.0`，6 工具）、`src\PluginInstaller.cs`、`src\TrayAppContext.cs`、`src\WpfDockWindow.cs`、`src\WpfStudioWindow.cs`、`src\SelfTests.cs`、`public\app.js`、`public\app.css`、`README.md`
- 演示与插件资产：`assets\demo-agentdock.gif`（5 帧循环）、`assets\preview-flyout.png`、`assets\preview-engines.png`、`assets\preview-collab.png`、`assets\preview-crystal-studio.png`、`assets\preview-island.png`、`assets\preview-light.png`、`assets\preview-dark.png`、`plugins\agentdock\plugin.json`、`plugins\agentdock\skills\agentdock\SKILL.md`
- 本地用户入口：`%USERPROFILE%\Desktop\AgentDock.lnk`
