using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AgentDock
{
    // Standard JSON-RPC 2.0 MCP Server over stdio (zero BOM UTF-8, newline delimited).
    // Allows Antigravity, Claude Code, Codex CLI, and Gemini CLI to directly query and pull
    // any cross-agent session state via /agentdock without manual copy-paste!
    public static class McpServer
    {
        public static int Run()
        {
            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            Console.InputEncoding = utf8NoBom;
            Console.OutputEncoding = utf8NoBom;

            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;

            using (StreamReader reader = new StreamReader(Console.OpenStandardInput(), utf8NoBom))
            using (StreamWriter writer = new StreamWriter(Console.OpenStandardOutput(), utf8NoBom))
            {
                writer.AutoFlush = true;
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string response = ProcessJsonRpcLine(js, line);
                    if (!string.IsNullOrEmpty(response))
                    {
                        writer.WriteLine(response);
                    }
                }
            }
            return 0;
        }

        public static string ProcessJsonRpcLine(JavaScriptSerializer js, string rawLine)
        {
            object idObj = null;
            try
            {
                Dictionary<string, object> req = js.Deserialize<Dictionary<string, object>>(rawLine);
                if (req == null) return "";
                if (req.ContainsKey("id")) idObj = req["id"];
                string method = req.ContainsKey("method") && req["method"] != null ? req["method"].ToString() : "";

                // Notifications (no id) require zero output per JSON-RPC 2.0
                if (idObj == null && method.StartsWith("notifications/")) return "";

                if (method == "initialize")
                {
                    Dictionary<string, object> p = req.ContainsKey("params") ? req["params"] as Dictionary<string, object> : null;
                    string proto = (p != null && p.ContainsKey("protocolVersion") && p["protocolVersion"] != null)
                        ? p["protocolVersion"].ToString()
                        : "2024-11-05";

                    return js.Serialize(new Dictionary<string, object>
                    {
                        { "jsonrpc", "2.0" },
                        { "id", idObj },
                        { "result", new Dictionary<string, object>
                            {
                                { "protocolVersion", proto },
                                { "capabilities", new Dictionary<string, object> { { "tools", new Dictionary<string, object>() } } },
                                { "serverInfo", new Dictionary<string, object> { { "name", "agentdock" }, { "version", "1.4.0" } } }
                            }
                        }
                    });
                }

                if (method == "ping")
                {
                    return js.Serialize(new Dictionary<string, object>
                    {
                        { "jsonrpc", "2.0" },
                        { "id", idObj },
                        { "result", new Dictionary<string, object>() }
                    });
                }

                if (method == "tools/list")
                {
                    object[] tools = new object[]
                    {
                        MakeToolSchema(
                            "agentdock_list_sessions",
                            "List local AI coding sessions across Claude Code, Codex, Antigravity, Gemini CLI, and DeepSeek. Always filter by workspace_dir when taking over a task inside a specific project folder so unrelated folders never mix.",
                            new Dictionary<string, object>
                            {
                                { "workspace_dir", MakeProp("string", "Optional repo folder path or folder name to isolate sessions from that exact project") },
                                { "engine", MakeProp("string", "Optional engine filter: all | claude | codex | agy | gemini | deepseek") },
                                { "query", MakeProp("string", "Optional keyword to match title, summary, or touched filenames") },
                                { "limit", MakeProp("integer", "Maximum sessions to return (default 12)") }
                            },
                            new string[0]
                        ),
                        MakeToolSchema(
                            "agentdock_read_session_handoff",
                            "Compile and return a redacted Full-State Session Takeover Pack for a specific session_id (initial mission, user steering milestones, touched code files, uncommitted git diff in that session's repo, and recent substantive turns).",
                            new Dictionary<string, object>
                            {
                                { "session_id", MakeProp("string", "Exact session ID from agentdock_list_sessions (e.g. claude:<uuid>, codex:<id>, agy:<id>, gemini:<id>)") },
                                { "depth", MakeProp("string", "standard (default) or deep (up to 28 substantive turns + larger git diff)") },
                                { "include_git", MakeProp("boolean", "Whether to include uncommitted git diff from the session's workspace (default true)") }
                            },
                            new string[] { "session_id" }
                        ),
                        MakeToolSchema(
                            "agentdock_peek_session_turns",
                            "Read earlier full conversation turns from a specific session_id (supports slicing backwards from the end of history) after secret & PII redaction.",
                            new Dictionary<string, object>
                            {
                                { "session_id", MakeProp("string", "Exact session ID") },
                                { "offset_from_end", MakeProp("integer", "Skip N newest turns before slicing (default 0)") },
                                { "limit", MakeProp("integer", "Number of turns to return (default 10, max 30)") }
                            },
                            new string[] { "session_id" }
                        ),
                        MakeToolSchema(
                            "agentdock_check_quotas",
                            "Inspect real-time 5-hour quota pressure, reset countdowns, burn rate, and today/all-time token + API USD usage across all 5 local AI engines.",
                            new Dictionary<string, object>(),
                            new string[0]
                        ),
                        MakeToolSchema(
                            "agentdock_ask_peer",
                            "Directly invoke another local AI CLI engine (codex, claude, gemini, or deepseek) in read-only sandboxed mode for a second opinion, code review, or bug check in the target workspace without switching windows (antigravity-codex parity).",
                            new Dictionary<string, object>
                            {
                                { "engine", MakeProp("string", "Target peer engine: codex | claude | gemini | deepseek") },
                                { "prompt", MakeProp("string", "Clear question or code review instruction") },
                                { "workspace_dir", MakeProp("string", "Optional workspace folder path") }
                            },
                            new string[] { "engine", "prompt" }
                        ),
                        MakeToolSchema(
                            "agentdock_sync_configs",
                            "Inspect or synchronize workspace rules (AGENTS.md <-> CLAUDE.md <-> GEMINI.md <-> .cursorrules) and JSON MCP server definitions across local AI hosts safely with automatic backups (agent-sync parity).",
                            new Dictionary<string, object>
                            {
                                { "action", MakeProp("string", "status (default) | sync_rules | sync_mcp") },
                                { "workspace_dir", MakeProp("string", "Workspace folder containing rule files") },
                                { "source_rule", MakeProp("string", "Optional source filename when action=sync_rules (e.g. AGENTS.md)") }
                            },
                            new string[0]
                        )
                    };

                    return js.Serialize(new Dictionary<string, object>
                    {
                        { "jsonrpc", "2.0" },
                        { "id", idObj },
                        { "result", new Dictionary<string, object> { { "tools", tools } } }
                    });
                }

                if (method == "tools/call")
                {
                    Dictionary<string, object> p = req.ContainsKey("params") ? req["params"] as Dictionary<string, object> : null;
                    string toolName = (p != null && p.ContainsKey("name") && p["name"] != null) ? p["name"].ToString() : "";
                    Dictionary<string, object> args = (p != null && p.ContainsKey("arguments")) ? p["arguments"] as Dictionary<string, object> : null;
                    if (args == null) args = new Dictionary<string, object>();

                    string outText = ExecuteToolCall(js, toolName, args);
                    return js.Serialize(new Dictionary<string, object>
                    {
                        { "jsonrpc", "2.0" },
                        { "id", idObj },
                        { "result", new Dictionary<string, object>
                            {
                                { "content", new object[] { new Dictionary<string, object> { { "type", "text" }, { "text", outText } } } },
                                { "isError", false }
                            }
                        }
                    });
                }

                return js.Serialize(new Dictionary<string, object>
                {
                    { "jsonrpc", "2.0" },
                    { "id", idObj },
                    { "error", new Dictionary<string, object> { { "code", -32601 }, { "message", "Method not found: " + method } } }
                });
            }
            catch (Exception ex)
            {
                return js.Serialize(new Dictionary<string, object>
                {
                    { "jsonrpc", "2.0" },
                    { "id", idObj },
                    { "error", new Dictionary<string, object> { { "code", -32603 }, { "message", ex.Message } } }
                });
            }
        }

        private static string ArgStr(Dictionary<string, object> d, string k, string fallback)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return fallback;
            return d[k].ToString();
        }

        private static int ArgInt(Dictionary<string, object> d, string k, int fallback)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return fallback;
            try { return Convert.ToInt32(d[k]); } catch { return fallback; }
        }

        private static bool ArgBool(Dictionary<string, object> d, string k, bool fallback)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return fallback;
            try { return Convert.ToBoolean(d[k]); } catch { return fallback; }
        }

        private static string ExecuteToolCall(JavaScriptSerializer js, string toolName, Dictionary<string, object> args)
        {
            if (toolName == "agentdock_list_sessions")
            {
                string ws = ArgStr(args, "workspace_dir", "");
                string eng = ArgStr(args, "engine", "all");
                string query = ArgStr(args, "query", "");
                int limit = ArgInt(args, "limit", 12);

                List<SessionSummary> found = TelemetryScanner.QuerySessions(ws, eng, query, limit);
                List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
                for (int i = 0; i < found.Count; i++)
                {
                    SessionSummary s = found[i];
                    rows.Add(new Dictionary<string, object>
                    {
                        { "session_id", s.id },
                        { "engine", s.engine },
                        { "title", s.title },
                        { "cwd", s.cwd ?? "" },
                        { "model", s.model ?? "" },
                        { "updated_iso", s.updatedIso ?? "" },
                        { "message_count", s.messageCount },
                        { "touched_files", s.touchedFiles ?? new List<string>() }
                    });
                }
                return js.Serialize(new Dictionary<string, object>
                {
                    { "count", rows.Count },
                    { "workspace_filter", ws },
                    { "engine_filter", eng },
                    { "sessions", rows }
                });
            }

            if (toolName == "agentdock_read_session_handoff")
            {
                string sid = ArgStr(args, "session_id", "");
                string depth = ArgStr(args, "depth", "standard");
                bool incGit = ArgBool(args, "include_git", true);

                AppSettings settings = SettingsStore.Load();
                string hintEng = "all";
                int colonIdx = !string.IsNullOrEmpty(sid) ? sid.IndexOf(':') : -1;
                if (colonIdx > 0) hintEng = sid.Substring(0, colonIdx).ToLowerInvariant();
                List<SessionSummary> match = TelemetryScanner.QuerySessions("", hintEng, "", 200);
                SessionSummary targetSum = null;
                for (int i = 0; i < match.Count; i++)
                {
                    if (string.Equals(match[i].id, sid, StringComparison.OrdinalIgnoreCase))
                    {
                        targetSum = match[i];
                        break;
                    }
                }
                if (targetSum == null)
                {
                    TelemetryScanner.EnsureRecentSessionsIndexed(140, hintEng);
                    match = TelemetryScanner.QuerySessions("", hintEng, "", 500);
                    for (int i = 0; i < match.Count; i++)
                    {
                        if (string.Equals(match[i].id, sid, StringComparison.OrdinalIgnoreCase))
                        {
                            targetSum = match[i];
                            break;
                        }
                    }
                }

                DesktopSnapshot snap = new DesktopSnapshot();
                snap.workspaceDir = (targetSum != null && !string.IsNullOrEmpty(targetSum.cwd))
                    ? targetSum.cwd
                    : (settings != null ? settings.workspaceDir : "");
                if (incGit && !string.IsNullOrEmpty(snap.workspaceDir))
                {
                    string branch;
                    List<string> changedFiles;
                    CliResolver.ReadGitWorkspaceSummary(snap.workspaceDir, out branch, out changedFiles);
                    snap.gitBranch = branch;
                    snap.gitChangedFiles = changedFiles;
                }
                if (targetSum != null) snap.sessions.Add(targetSum);

                RedactionResult rr = TelemetryScanner.BuildHandoffBriefWithDepth(snap, sid, incGit, "", depth);
                return rr.text ?? "未找到指定会话";
            }

            if (toolName == "agentdock_peek_session_turns")
            {
                string sid = ArgStr(args, "session_id", "");
                int offset = ArgInt(args, "offset_from_end", 0);
                int limit = ArgInt(args, "limit", 10);
                return TelemetryScanner.ReadSessionTurnSlice(sid, offset, limit);
            }

            if (toolName == "agentdock_check_quotas")
            {
                DesktopSnapshot snap = TelemetryScanner.CollectSnapshot(SettingsStore.Load());
                return js.Serialize(new Dictionary<string, object>
                {
                    { "ledger", snap.ledger },
                    { "engines", snap.engines }
                });
            }

            if (toolName == "agentdock_ask_peer")
            {
                string eng = ArgStr(args, "engine", "codex");
                string prompt = ArgStr(args, "prompt", "");
                string ws = ArgStr(args, "workspace_dir", "");
                AppSettings s = SettingsStore.Load();
                if (string.IsNullOrEmpty(ws)) ws = s.workspaceDir;
                PeerRunResult res = PeerRunner.RunSinglePeer(eng, ws, prompt, s, 45000);
                return js.Serialize(new Dictionary<string, object>
                {
                    { "ok", res.ok },
                    { "engine", res.engineId },
                    { "mode_used", res.modeUsed ?? "" },
                    { "elapsed_ms", res.elapsedMs },
                    { "output", res.output ?? "" }
                });
            }

            if (toolName == "agentdock_sync_configs")
            {
                string action = ArgStr(args, "action", "status").ToLowerInvariant();
                string ws = ArgStr(args, "workspace_dir", "");
                string srcRule = ArgStr(args, "source_rule", "");
                AppSettings s = SettingsStore.Load();
                if (string.IsNullOrEmpty(ws)) ws = s.workspaceDir;

                if (action == "sync_rules")
                {
                    string msg;
                    bool ok = AgentSync.SyncWorkspaceRules(ws, srcRule, out msg);
                    return js.Serialize(new Dictionary<string, object> { { "ok", ok }, { "message", msg }, { "status", AgentSync.Inspect(ws) } });
                }
                if (action == "sync_mcp")
                {
                    string msg;
                    bool ok = AgentSync.SyncJsonMcpConfigs(out msg);
                    return js.Serialize(new Dictionary<string, object> { { "ok", ok }, { "message", msg }, { "status", AgentSync.Inspect(ws) } });
                }
                return js.Serialize(AgentSync.Inspect(ws));
            }

            return "Unknown tool: " + toolName;
        }

        private static Dictionary<string, object> MakeProp(string type, string desc)
        {
            return new Dictionary<string, object> { { "type", type }, { "description", desc } };
        }

        private static Dictionary<string, object> MakeToolSchema(
            string name,
            string desc,
            Dictionary<string, object> properties,
            string[] required)
        {
            return new Dictionary<string, object>
            {
                { "name", name },
                { "description", desc },
                { "inputSchema", new Dictionary<string, object>
                    {
                        { "type", "object" },
                        { "properties", properties },
                        { "required", required }
                    }
                }
            };
        }
    }
}
