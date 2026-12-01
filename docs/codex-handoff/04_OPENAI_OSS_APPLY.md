# OpenAI「Codex for Open Source」免费 6 个月 ChatGPT Pro 申请攻略 & 英文填报模板

> 申请官网入口：**https://openai.com/form/codex-for-oss/**
> 权益内容：**6 个月免费 ChatGPT Pro（价值 \$1,200）+ Codex API 额度**
> 说明：OpenAI 官方 **没有硬性 GitHub Star 数量要求**，重点审核仓库真实代码质量、完整文档、实际发布版本（Releases）以及对开发者生态的实用性。

---

## 投递前最后 10 分钟检查清单

1. 确保已经在本机运行并实测通过，把最新的代码 & 便携 Release v1.0.0 推到 GitHub（仓库当前最新已推至 `af5be70`）。
2. 在 GitHub 仓库右上角勾选添加清晰的 Topics 标签：`codex`, `claude-code`, `antigravity`, `gemini-cli`, `mcp-server`, `developer-tools`, `windows`。
3. 最好顺手用 `AgentDock` 给 **Codex / Claude Code** 挂上 `/agentdock` 插件跑过一次真实跨端接手，截图贴进社交媒体或 README，申请通过率会大幅提升。

---

## 官方英文表单逐栏可直接复制填写模板

### 1. Project Name
`AgentDock`

### 2. Primary Repository URL
`https://github.com/zhangxiangyi2022-maker/agent-dock`

### 3. Brief Description of Your Open Source Project（项目简介 — 复制粘贴）
> **AgentDock** is a zero-dependency native Windows desktop hub, floating "Dynamic Island" quota radar, and cross-agent MCP session-handoff bridge supporting **OpenAI Codex CLI / ChatGPT Desktop**, **Claude Code / Desktop**, **Antigravity IDE**, **Gemini CLI**, and **DeepSeek**.
>
> Key engineering capabilities:
> 1. **6-Tool Native MCP Server (`--mcp`) & `/agentdock` Slash Plugin**: Lets Codex, Claude Code, and Antigravity query/take over isolated per-project sessions via Head+Tail indexing (~1.5s–2.0s cold even across multi-hundred-MB logs), invoke read-only peer consultations (`agentdock_ask_peer` with `codex exec --sandbox read-only`), and align rules/MCP configs (`agentdock_sync_configs`).
> 2. **5-Hour Quota Radar, 14-Day Precision Report Card & Dual-Engine PK**: Real-time 5h rolling limits, 15-min burn-rate ETA forecasting, a 14-day/monthly/cache-breakdown usage card with PNG export, concurrent side-by-side model comparison, and `Alt+Shift+A` Win32 hotkey.
> 3. **Zero-Admin LAN Mobile QR Companion & Local Redaction**: Strips API keys, JWTs, PEM keys, DB URIs, and PII before generating handoffs or serving MCP/LAN endpoints; protects optional keys via Windows DPAPI; and exposes an opt-in offline-QR LAN gateway guarded by constant-time random token auth.

### 4. How Will You Use ChatGPT Pro / Codex to Maintain & Grow This Project?（申请核心加分项 — 复制粘贴）
> I rely heavily on **OpenAI Codex** and **ChatGPT Pro** to:
> - Design and verify multi-agent JSONL session-format parsers (`~/.codex/sessions` rollout events alongside Claude/Gemini formats) so cross-agent session continuity preserves exact file diffs, constraints, and folder isolation without context corruption.
> - Review low-level Win32 DWM transparency compositing, DPI scaling, DPAPI secret handling, and JSON-RPC 2.0 MCP stdio edge cases across our automated self-test suite.
> - Expand open-source plugin compatibility (`plugins/agentdock` + native Codex CLI skill/MCP integration) and triage community issues/PRs cleanly.

### 5. Notable Links / Community Coverage（可选：等你投完量子位或发了 V2EX / Linux.do 后再补上链接更有说服力）
> - Latest Release (`MIT`, Portable ZIP + Automated Self-Tests): https://github.com/zhangxiangyi2022-maker/agent-dock/releases/latest
> - Includes bundled Codex/Antigravity/Claude MCP & Skill manifest under `plugins/agentdock/`.
