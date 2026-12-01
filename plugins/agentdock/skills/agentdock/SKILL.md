---
name: agentdock
description: >-
  Use whenever the user invokes /agentdock or asks to inspect, peek, take over, check quotas, sync rules, or consult a peer across
  Claude Code, Codex, Antigravity, Gemini CLI, Cursor, or DeepSeek without manual copy-paste.
---

# AgentDock v2.0 Cross-Agent Control & Session Takeover

Use the `agentdock` stdio MCP server tools (zero PowerShell, local auto-redacted) to coordinate across AI coding tools:

1. `agentdock_list_sessions`: List local sessions filtered by `engine` (`"all"`, `"claude"`, `"codex"`, `"agy"`, `"gemini"`, `"deepseek"`) and `query` (workspace path or keyword).
2. `agentdock_read_session_handoff`: Compile a redacted Full-State Session Takeover Pack (`session_id`, optional `goal`) containing user milestones, touched files, git diff summary, and active context.
3. `agentdock_check_quotas`: Inspect real-time 5-hour remaining quota percentages, reset timers, and the 14-day token ledger across engines before dispatching heavy tasks.
4. `agentdock_sync_configs`: Bidirectionally align `AGENTS.md`, `CLAUDE.md`, `GEMINI.md`, and `.cursorrules` in `workspace_dir` with automatic `.agentdock.bak` backups.
5. `agentdock_ask_peer`: Consult a local peer CLI (`"codex"`, `"claude"`, or `"gemini"`) in non-destructive read-only mode for a second architectural or code-review opinion.
