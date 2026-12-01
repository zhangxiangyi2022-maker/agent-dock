# AgentDock 全网竞品调研与 X 灵感拆解（NPM / GitHub / Reddit / X）

## 一、主流同类项目盘点与差异化定位

| 类别 | 代表项目 / 来源 | 核心能力 | 主要局限 / 缺口 |
| :--- | :--- | :--- | :--- |
| **CLI 用量统计与燃速预警** | `ccusage` (npm)、`claude-pace` (`Astro-Han`)、`Claude-Code-Usage-Monitor` | 按 5 小时滚动计费块统计 Token/费用、`burn-rate` 燃速预警、状态栏百分比 | 仅限单个或少数 CLI 终端查看，不支持跨 AI 会话交接或一键换端 |
| **Mac 刘海/菜单栏/Win 托盘** | `Usagebar`、`Openbar` (`MF-DEEV`)、`Claude-Usage-Tracker`、`Codex Minibar`、`claude-codex-taskbar` | 在菜单栏/刘海/托盘展示 5h 限额进度条、重置倒计时、部分支持换号 | 多为 macOS 原生独占；只“看进度”，不解决“撞墙后把上下文无损递给另一家继续写” |
| **API 配置与多模型切换** | `cc-switch` (`farion1231`, ~157k★)、`ai-coding-kit` | 多供应商 Key/网关一键切换、本地代理、MCP/Skills 配置同步 | 管理静态配置与路由，不做活体对话追踪与跨工具接管 |
| **跨 Agent 上下文交接** | `samemind` (~3.3k★)、`agent-intern`、`AppHandoff` | 通过仓库内 Git Markdown 包（Hooks）或子进程代理跨工具共享状态 | 有的会往业务仓库注入同步文件；普遍缺乏本地 PII/密钥强制脱敏与真桌面客户端联动 |

---

## 二、用户输入的 12 条 X 推文情报与吸收情况

> 已通过内置浏览器实际读取以下 12 条链接（HTTP 200），已吸收进 `AgentDock`（提交 `af5be70`）：

1. **`@cheery9998`（四件套核心对标）** — `https://x.com/cheery9998/status/2126604762091307065?s=20`
   - `Kasakir-AI/agent-sync` → 已内置实现为 [AgentSync.cs](file:///e:/YouziAAA/antigravity%201/agent-dock/src/AgentSync.cs) + `agentdock_sync_configs`
   - `19zbhy/antigravity-codex` → 已内置实现为 [PeerRunner.cs](file:///e:/YouziAAA/antigravity%201/agent-dock/src/PeerRunner.cs) + `agentdock_ask_peer`
   - `lopes-felipe/f5` → 已内置实现为并发双引擎 PK（`RunParallelCompare` + `/api/peer/compare`）
   - `oscarka/pocketagents` → 已内置实现为无管理员 LAN 网关 + [QrEncoder.cs](file:///e:/YouziAAA/antigravity%201/agent-dock/src/QrEncoder.cs) 手机端响应控制台
2. **`@chasen_liao`** — `https://x.com/chasen_liao/status/2126677092100362521?s=20`：`google-gemini/gemini-frontend-design` 克制前端原则（控字号与层级，禁卡片套卡片/装饰标签墙，交付前截图目检）→ 已在桌面端 & Web UI 遵循。
3. **`@DZhao63405`** — `https://x.com/DZhao63405/status/2126541521264775457?s=20`：AppBench 移动 UI 工作台规范（tokens 约束 + 截图核对思路）。
4. **`@1nhkjltx`** — `https://x.com/1nhkjltx/status/2126543883471626617?s=20`：`lieflat-less-ai-tone`（去“不是……而是…… / 值得注意的是 / 真正的意义在于”等 AI 腔调）→ 用于撰写和润色投稿稿。
5. **`@addyosmani`** — `https://x.com/addyosmani/status/2117512471930167377?s=20`：Multi-agent 工作流中的批判性核对思维 → 已融入 `PeerRunner` 的 Git Diff 摘要与核对清单（`verifyChecklist`）。
6. **其余创意/视频/算力参考链接（供宣传与内容包装参考）**：
   - `@WasimShips`（AI 动画库：`remotion`, `motion-canvas`, `gifenc`）：`https://x.com/WasimShips/status/2126356476700610837?s=20`
   - `@HeLi8866`（代码生成视频 / 相关项目）：`https://x.com/HeLi8866/status/2126553748701102353?s=20` & `https://x.com/HeLi8866/status/2126521014733648244?s=20`
   - `@leaf_sanren`（`gflow-cli` / `google-colab-cli`）：`https://x.com/leaf_sanren/status/2126317638058115170?s=20`
   - `@bencongyyds`：`https://x.com/bencongyyds/status/2126545118891299052?s=20`
   - `@0xMovez`：`https://x.com/0xMovez/status/2125577359269019791?s=20`
   - `@miles_mazy`：`https://x.com/miles_mazy/status/2126308956998172842?s=20`

---

## 三、待人工确认的外部 X 贴线索（未实时抓取到具体 status URL）
- 用户要求查找最早上传的截图中两位博主在 X 上的原帖：
  - `开源小新`（截图显示 `@DDdxx6`，网页线索也出现过 `@DDdxx666` / T3 星尘版）
  - `野生变量`（截图显示 `@WildVaria...`，内容为 `ChatGPT Pro` 200 刀/月免费六个月，对应官方入口 `https://openai.com/form/codex-for-oss/`）
- **状态**：此前浏览器子代理报告 `BLOCKED / BROWSER_UNAVAILABLE`（无连接浏览器窗口），`search_web` 也未返回直达 `status` URL。**请 Codex 与后续协作者不要编造这两个帖子的精确 URL。**
