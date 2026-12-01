# 量子位公众号投稿成稿（v2.0 Electron 重构版 · 可直接微调投递）

> **投稿通道备忘**：量子位常见投稿邮箱为 `news@qbitai.com` 或通过「量子位」官方微信后台菜单投稿/联系编辑，建议随正文附上一份 3~5 句话的项目亮点摘要和 GitHub 链接，配图按下方标记位置直接插入 `agent-dock/assets/` 下已渲染好的高清无隐私实机图（`preview-dark.png`、`preview-light.png`、`preview-collab.png`、`preview-engines.png`、`preview-island.png`、`preview-flyout.png`）与交互动图 **`assets/demo-agentdock.gif`**。

---

## 候选标题（3 选 1，推荐第 1 个）

1. **Claude Code 又限流、多个终端切到手抽筋？我把 7 款 AI 客户端 + 分屏协同 + 动态壁纸焊进了一块「桌面灵动岛」**
2. **告别手动 Ctrl+V 传上下文！这个开源 Electron 多 AI 总控台，让 Claude、Codex、Gemini、DeepSeek 同屏接力还自带无损 CDP 换肤**
3. **不想被 5 小时滚动窗口卡断思路：开源桌面端 `AgentDock v2.0`，一边并排派单写代码，一边给 7 家 AI 客户端贴上动态壁纸**

---

## 正文成稿

写代码写到最顺手的时候，最怕两件事：

第一，屏幕突然跳出一行冷冰冰的提示：**5-hour usage limit reached**；
第二，桌面上同时开着 **Claude Code、Codex CLI、Gemini CLI、Antigravity IDE、Cursor** 五六个黑框和客户端，每轮改动要靠手动 Ctrl+C / Ctrl+V 互传上下文——不是漏了未提交的 `git diff`，就是不小心把带 Key 的配置贴给了另一家模型。

为了彻底解决“多 AI 割裂 + 5h 限流断档”的工程痛点，一位个人开发者用 **Electron 45 + React 19 + Tailwind CSS v4 + `@xterm/xterm` + Windows ConPTY (`@lydell/node-pty`)** 开源了 **AgentDock v2.0**（零 PowerShell 依赖，支持免安装便携运行与桌面托盘常驻）：

平时它是一枚悬浮桌面顶端的圆润 **「AI 灵动岛」**（`Alt+Shift+A` 一键呼出、自动隐藏零消耗空闲引擎），点开之后直接变成一台 **“多 AI 分屏协同总控台 + App 内部无损 CDP 美化注入中心 + 14 天精密战报账本”**。

* GitHub 开源地址：https://github.com/zhangxiangyi2022-maker/agent-dock （MIT 协议）

> **【建议开篇插图：`assets/demo-agentdock.gif` — 多 AI 分屏总控台（深浅双主题）→ 7 款客户端 CDP 美化中心 → 14 天 Token 精密战报实机轮播】**

---

### 市面上已有 `ccusage`、`cc-switch`、`samemind`，AgentDock 解决的究竟是哪个盲区？

作者在调研了 NPM、GitHub 与 Reddit 上的同类热门方案后，刻意避开重复造轮子，精准切中了当前桌面开发者的三重盲区：
- **`ccusage` / `claude-pace` / Mac 刘海组件**：只负责“看用了多少、何时重置”，不提供真正的交互式多 AI 协同终端，也不会在限流后自动把上下文递给另一家引擎续写；
- **`cc-switch`**：强在 API Key、代理与供应商配置文件管理；而 AgentDock 聚焦 **“多引擎同台编排 + 跨会话脱敏接力 + 桌面客户端外观联动”**，两者天然互补；
- **`samemind` 等记忆工具**：往往需要向用户仓库侵入式注入 Hooks 或状态文件；AgentDock 对用户代码库**零入侵**，只读解析本机原生 JSONL 会话日志，并通过本地正则隐私防火墙强制打码后流转。

---

### 一、多标签 / 1·2·3·4 分屏真终端 + 跨屏脱敏协同（卡兹克式流水线）

很多多模型工具只是“套壳聊天框”，没法调用真实 CLI 的工具链与读写权限。AgentDock v2.0 直接把基于 **Windows ConPTY + `xterm.js`** 的真实交互式终端矩阵搬进了桌面主控台：

> **【建议此处插图 1：`assets/preview-dark.png` — 瑞士精密（深色）多 AI 分屏总控台，左屏 Claude Code + 右屏 Codex CLI 并行协同与底部群发栏】**

- **6+1 路 CLI 一键编排**：单个工作台里支持按 **`1 / 2 / 3 / 4` 宫格** 自由分屏与新建多标签组，原生适配 **`Claude Code`、`Codex CLI`、`Gemini CLI`、`DeepSeek CLI`（兼容层）、`OpenCode CLI`、`Cursor Agent`** 与本地 Git PowerShell；
- **一键同步群发 & 跨屏对抗审查**：底部派单栏支持勾选任意多个分屏同步发号施令；或者点击快捷按钮 **`P1 规划 → P2 执行编码`**、**`P1 产出 → P2 严苛审查`**——系统会自动抓取隔壁终端最近输出与实时 `git diff --stat`，先经过本地隐私脱敏，再推送到邻屏让另一家模型挑刺排雷；
- **「瑞士精密（深）」↔「液态磨砂（浅）」真双主题同步**：不仅外壳换色，所有在线 `xterm.js` 终端画布和桌面灵动岛会在同一毫秒无损跟着切换日夜高对比配色。

> **【建议此处插图 2：`assets/preview-light.png` — 液态磨砂（浅色）分屏总控台实机效果】**

---

### 二、App 内部无损美化与动态壁纸中心：7 款桌面端一键换肤 + MSIX 商店版适配

写代码不仅要高效，桌面也要赏心悦目。借鉴开源项目 `0DNANCY/agy-claude-style` 的灵感并彻底剔除任何私有接口轮询，AgentDock 内置了 **App 内部无损美化注入中心 (CDP Live Studio)**：

> **【建议此处插图 3：`assets/preview-collab.png` — 7 款桌面端（含 MSIX 商店版 Claude / Codex）雷达 + 8 套主题色板 + Steam Wallpaper Engine 动态壁纸】**

- **覆盖 7 款主流桌面 AI 客户端与 IDE**：自动识别 **`Antigravity IDE`、`Claude Desktop`（同时兼容微软商店 MSIX 与传统 EXE）、`OpenAI Codex / ChatGPT`（兼容 MSIX）、`Cursor IDE`、`Windsurf IDE`、`Trae IDE`、`VS Code`**，也支持手动定位任意便携版 `.exe`；
- **零篡改安装包，随时一键还原**：通过原生 **Chrome DevTools Protocol (CDP) WebSocket** 向已开启调试端口的客户端注入 DOM 样式与本地 **`127.0.0.1` HTTP 206 Range 动态视频流**，不修改任何官方 `app.asar` 或二进制文件，点击「一键无损还原」立即恢复原貌；
- **自动联动 Steam Wallpaper Engine + 8 套设计主题**：自动扫描电脑里订阅的 Wallpaper Engine 视频/图片壁纸，也支持自选本地 MP4/WebM；实时调节毛玻璃模糊度（`backdrop-filter`）、面板透光度（`surfaceAlpha`）、壁纸景深虚化、切换“领域展开”炫光动画，并在窗口失焦时自动暂停视频省电（0% GPU 占用）。

---

### 三、丝滑圆润「桌面灵动岛」与 14 天精密消费账本

> **【建议此处插图 4：`assets/preview-island.png` 与 `assets/preview-flyout.png` — 灵动岛胶囊态（自动隐藏零消耗引擎 + `切Codex` 预警）与展开态】**

- **智能过滤“伪忙碌”**：没有启动且今日零消耗的引擎会自动收敛折叠，灵动岛胶囊只保留活跃模型（例如 `Claude 0% · Codex 100% · AGY 100%`），配合显眼的 **`×`** 托盘隐藏按钮与 **`Alt+Shift+A`** 全局快捷键；点开主控台或失焦时展开卡片自动收回，绝不遮挡编码视野；
- **竖线为时间基准**：进度条上的竖直刻度线实时标出 5h 滚动窗口剩余时间比例——进度条落在竖线左侧说明“烧得比时间还快”，灵动岛右侧立刻亮出琥珀色 **`⚡ 切 Codex`** 建议；
- **14 天 Token 精密战报 & `<50ms` 纯 Node MCP**：只读解析多端本地 JSONL 日志，单独剥离 `deepseek-*` 消费不污染 Claude 额度，给出今日/7天/本月/累计与缓存省钱估算；同时附带极速 stdio MCP 服务（`agentdock_list_sessions`、`agentdock_read_session_handoff`、`agentdock_check_quotas`），在任意 IDE 里一句话即可直读隔壁 AI 会话上下文。

> **【建议此处插图 5：`assets/preview-engines.png` — 14 天 Token 精密消费战报与 5 引擎时间基准矩阵】**

---

### 四、本地隐私防火墙与开源地址

为了保障工程代码安全，AgentDock 严格遵守三项安全守则：
- **出站全量打码**：所有跨屏转交（`relayBetweenPanes`）、群发指令、MCP 会话接管包在离开本机作用域前都会经过 `redactor.mjs`，自动剥离 `sk-*` API Key、GitHub Token、JWT、PEM 私钥、私人邮箱与手机号；
- **零私有风控轮询**：绝不提取客户端私有 `--csrf_token` 或登录 Cookie，完全依靠本地目录只读统计与标准 CDP 协议工作；
- **原生 Windows 独立打包**：使用 `"asar": false` 直出独立桌面端与 `rcedit` 图标封装，解压双击即可上桌体验。

目前项目已在 GitHub 完整开源（附核心引擎单测与跨工具协同文档）：

- 项目主页：https://github.com/zhangxiangyi2022-maker/agent-dock
- 便携版发布页：https://github.com/zhangxiangyi2022-maker/agent-dock/releases/latest
