# OpenAI「Codex for Open Source」免费 6 个月 ChatGPT Pro 申请攻略 & 英文填报模板 (v2.0 对齐版)

> 申请官网入口：**https://openai.com/form/codex-for-oss/**
> 权益内容：**6 个月免费 ChatGPT Pro（价值 \$1,200）+ Codex API 额度**
> 说明：OpenAI 官方 **没有硬性 GitHub Star 数量要求**，重点审核仓库真实代码质量、架构一致性、完整中英文档、实际发布版本（`v2.0.0` Releases）以及对 Codex 开发者生态的实用性。

---

## 投递前最后检查清单（已为你对齐就绪）

1. 仓库最新 `v2.0.0` 架构（Electron + Node ConPTY 分屏矩阵 + 5 工具 MCP + 跨端规则同步 + 7 端无损 CDP 美化）与 GitHub Release 便携包完全一致。
2. GitHub 仓库描述与 Topics 标签已配置：`codex`, `claude-code`, `antigravity`, `gemini-cli`, `mcp-server`, `electron`, `developer-tools`, `windows`。
3. 下面英文模板与仓库真实源码文件（`electron/mcp-server.mjs`、`electron/services/pty-manager.mjs`、`electron/services/telemetry-engine.mjs`、`electron/services/ecosystem-manager.mjs`）100% 对应，审核工程师点进仓库核验时严丝合缝。

---

## 官方英文表单逐栏可直接复制填写模板

### 1. Project Name
`AgentDock`

### 2. Primary Repository URL
`https://github.com/zhangxiangyi2022-maker/agent-dock`

### 3. Brief Description of Your Open Source Project（项目简介 — 直接复制粘贴）
> **AgentDock** is an open-source (MIT) Windows multi-AI control plane, floating "Dynamic Island" quota radar, and cross-agent MCP bridge built with Electron, Node.js, React 19, and Windows ConPTY (`@lydell/node-pty`), with first-class support for **OpenAI Codex CLI**, **OpenAI Codex / ChatGPT Desktop (including Microsoft Store MSIX)**, **Claude Code**, **Gemini CLI**, **Antigravity IDE**, and **Cursor**.
>
> Key engineering capabilities in `v2.0.0`:
> 1. **Multi-Agent Split-Terminal Matrix & Redacted Cross-Pane Review**: Runs 1-to-4 interactive ConPTY terminal panes side-by-side (`Codex CLI` paired with `Claude Code` / `Gemini CLI`), featuring 1-click prompt broadcast and automated cross-pane code-review handoffs (`git diff --stat` + terminal context scrubbed by our local `redactor.mjs` secret/PII firewall).
> 2. **5-Tool Pure Node.js MCP Server & `AgentSync` Config Alignment**: Provides a `<50ms` cold-start JSON-RPC 2.0 stdio server (`electron/mcp-server.mjs`) and `/agentdock` skill (`agentdock_list_sessions`, `agentdock_read_session_handoff`, `agentdock_check_quotas`, `agentdock_sync_configs`, and read-only `agentdock_ask_peer` via `codex exec`), plus 1-click alignment across `AGENTS.md`, `CLAUDE.md`, `GEMINI.md`, and `.cursorrules`.
> 3. **5-Hour Quota Dynamic Island, 14-Day Token Ledger & Zero-Patch CDP Studio**: Tracks local Codex/Claude/Gemini JSONL session rollouts in real time (`Alt+Shift+A` floating overlay + 14-day ledger) and provides lossless Chrome DevTools Protocol glass/wallpaper customization with 1-click revert.

### 4. How Will You Use ChatGPT Pro / Codex to Maintain & Grow This Project?（申请核心加分项 — 直接复制粘贴）
> I use **OpenAI Codex** and **ChatGPT Pro** daily as both a core target runtime inside AgentDock and my primary engineering co-maintainer to:
> - Maintain and stress-test our `~/.codex/sessions` and MSIX package log parsers alongside Claude/Gemini session formats so cross-agent handoff packs preserve exact touched files, user milestones, and git diffs without context drift.
> - Harden cross-pane ConPTY lifecycle management, MCP JSON-RPC 2.0 tool schemas (`agentdock_ask_peer` non-destructive `codex exec` workflows), and local regex secret/PII redaction across our `node:test` suite.
> - Expand open-source Codex CLI + Desktop workflow templates, review community PRs, and ship signed Windows release pipelines.

### 5. Notable Links / Community Coverage（附加链接 — 直接复制粘贴）
> - Latest v2.0.0 Release (MIT, Portable Windows x64 Build + Automated Test Suite): https://github.com/zhangxiangyi2022-maker/agent-dock/releases/latest
> - Bundled `/agentdock` MCP & Skill Manifest for Codex CLI / Claude / Antigravity: https://github.com/zhangxiangyi2022-maker/agent-dock/tree/main/plugins/agentdock
> - Companion Open-Source Desktop Compositor (`MirageAI v2.0`): https://github.com/zhangxiangyi2022-maker/mirage-ai
