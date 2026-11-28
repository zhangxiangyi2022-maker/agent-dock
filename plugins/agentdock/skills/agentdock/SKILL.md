---
name: agentdock
description: >-
  Use whenever the user invokes /agentdock or asks to inspect, peek, or continue a session from
  Claude Code, Codex, Antigravity, Gemini CLI, or DeepSeek without manual copy-paste.
---

# AgentDock Cross-Agent Session Takeover

Use the bundled `agentdock` MCP tools to inspect sessions across AI coding tools with strict folder isolation:

1. Call `agentdock_list_sessions` with `workspace_dir` set to the current repository folder name or path, plus `engine` (e.g. `"claude"`, `"codex"`, `"agy"`, `"gemini"`, `"deepseek"`, or `"all"`).
2. Call `agentdock_read_session_handoff` on the exact `session_id` (`depth="deep"` when taking over active coding).
3. Use `agentdock_peek_session_turns` if earlier messages are needed, and verify code directly on disk before editing.
