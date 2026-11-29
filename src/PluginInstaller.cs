using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AgentDock
{
    public class PluginInstallStatus
    {
        public bool antigravityInstalled { get; set; }
        public bool claudeInstalled { get; set; }
        public bool codexInstalled { get; set; }
        public bool geminiInstalled { get; set; }
        public string summaryText { get; set; }
    }

    // One-click installs /agentdock native slash-command Skill & MCP server config into:
    // 1. Antigravity (~/.gemini/config/plugins/agentdock/)
    // 2. Claude Code (~/.claude.json + ~/.claude/commands/agentdock.md)
    // 3. Codex CLI (~/.codex/config.toml + ~/.codex/skills/agentdock/SKILL.md)
    // 4. Gemini CLI (~/.gemini/settings.json)
    public static class PluginInstaller
    {
        private const string SkillBodyMarkdown =
@"---
name: agentdock
description: >-
  Use whenever the user invokes /agentdock or asks to inspect, peek, or take over a previous AI coding
  conversation from Claude Code, Codex, Antigravity, Gemini CLI, or DeepSeek across sessions or engines.
---

# AgentDock Cross-Agent Session Takeover

You have direct read-only MCP access to the user's local AI coding sessions via **AgentDock**.

## Mandatory Isolation Rules

1. **Always check folder isolation first**: Pass `workspace_dir` (the current project's folder name or absolute path) to `agentdock_list_sessions` unless the user explicitly asks to search another folder or all repos.
2. **Never hallucinate context**: Always inspect the retrieved `touched_files`, `keyMilestones`, and real source files on disk before resuming edits.

## Workflow

1. **Cross-Agent Takeover**: Call `agentdock_list_sessions(workspace_dir=..., engine=...)` matching what the user asked (e.g., *""/agentdock 请查看 Claude 里改 XXX 的 session 接着干""*), then call `agentdock_read_session_handoff(session_id=..., depth=""deep"")` and `agentdock_peek_session_turns` if earlier turns are needed.
2. **Direct Peer Second Opinion (`/codex`, `/claude`, `/gemini`)**: When the user asks to consult or ping another engine directly inside this workspace without switching windows (e.g., *""/agentdock 让 Codex 看一下这段锁逻辑""*), call `agentdock_ask_peer(engine=""codex"", prompt=..., workspace_dir=...)` (read-only sandboxed consultation).
3. **Config & Rule Sync (`agent-sync`)**: When the user asks to align `AGENTS.md`/`CLAUDE.md`/`GEMINI.md`/`.cursorrules` or MCP configs across engines, call `agentdock_sync_configs(action=""status""|""sync_rules""|""sync_mcp"", workspace_dir=...)`.
4. Always verify referenced files and diffs on disk before applying edits.
";

        private static string GetAgentDockScriptPath()
        {
            string root = Environment.GetEnvironmentVariable("AGENTDOCK_ROOT");
            if (string.IsNullOrEmpty(root)) root = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(Path.GetFullPath(root), "AgentDock.ps1");
        }

        public static PluginInstallStatus GetStatus()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            PluginInstallStatus st = new PluginInstallStatus();

            st.antigravityInstalled = File.Exists(Path.Combine(home, ".gemini", "config", "plugins", "agentdock", "mcp_config.json"));
            st.claudeInstalled = CheckJsonHasAgentDockMcp(Path.Combine(home, ".claude.json"))
                && File.Exists(Path.Combine(home, ".claude", "commands", "agentdock.md"));

            string codexToml = Path.Combine(home, ".codex", "config.toml");
            if (File.Exists(codexToml))
            {
                try
                {
                    string txt = File.ReadAllText(codexToml, Encoding.UTF8);
                    st.codexInstalled = txt.IndexOf("[mcp_servers.agentdock]", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                catch { }
            }

            st.geminiInstalled = CheckJsonHasAgentDockMcp(Path.Combine(home, ".gemini", "settings.json"));

            List<string> ready = new List<string>();
            if (st.antigravityInstalled) ready.Add("Antigravity");
            if (st.claudeInstalled) ready.Add("Claude");
            if (st.codexInstalled) ready.Add("Codex");
            if (st.geminiInstalled) ready.Add("Gemini");

            st.summaryText = ready.Count > 0
                ? ("已在 " + string.Join(" / ", ready.ToArray()) + " 激活 /agentdock 插件与 MCP 互读")
                : "点击右侧按钮，一键将 /agentdock 斜杠指令 + MCP 跨端直连装进全部本机 AI 工具";
            return st;
        }

        private static bool CheckJsonHasAgentDockMcp(string jsonPath)
        {
            if (!File.Exists(jsonPath)) return false;
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                Dictionary<string, object> root = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(jsonPath, Encoding.UTF8));
                if (root == null || !root.ContainsKey("mcpServers")) return false;
                Dictionary<string, object> mcp = root["mcpServers"] as Dictionary<string, object>;
                return mcp != null && mcp.ContainsKey("agentdock");
            }
            catch { return false; }
        }

        public static bool InstallEverywhere(out string message)
        {
            string ps1 = GetAgentDockScriptPath();
            if (!File.Exists(ps1))
            {
                message = "未找到 AgentDock.ps1，请确认运行目录完整。";
                return false;
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;

            List<string> installedTargets = new List<string>();

            // 1. Install Antigravity Native Plugin (~/.gemini/config/plugins/agentdock/)
            try
            {
                string agyPluginDir = Path.Combine(home, ".gemini", "config", "plugins", "agentdock");
                string agySkillDir = Path.Combine(agyPluginDir, "skills", "agentdock");
                Directory.CreateDirectory(agySkillDir);

                File.WriteAllText(Path.Combine(agyPluginDir, "plugin.json"),
                    "{\n  \"name\": \"agentdock\",\n  \"displayName\": \"AgentDock\",\n  \"version\": \"1.1.0\",\n  \"description\": \"Cross-agent Session Takeover MCP & 5h Quota Radar\",\n  \"license\": \"MIT\",\n  \"keywords\": [\"mcp\", \"handoff\", \"quota\"]\n}\n", utf8NoBom);

                string mcpJson = js.Serialize(new Dictionary<string, object>
                {
                    { "mcpServers", new Dictionary<string, object>
                        {
                            { "agentdock", BuildMcpEntry(ps1) }
                        }
                    }
                });
                File.WriteAllText(Path.Combine(agyPluginDir, "mcp_config.json"), mcpJson, utf8NoBom);
                File.WriteAllText(Path.Combine(agySkillDir, "SKILL.md"), SkillBodyMarkdown, utf8NoBom);
                MergeAgyPluginEnabled(Path.Combine(home, ".gemini", "config", "config.json"), js);
                installedTargets.Add("Antigravity (/agentdock + MCP)");
            }
            catch { }

            // 2. Install into Claude Code (~/.claude.json + ~/.claude/commands/agentdock.md)
            try
            {
                string claudeJson = Path.Combine(home, ".claude.json");
                MergeMcpServerIntoJsonFile(claudeJson, ps1, js);
                string claudeCmdDir = Path.Combine(home, ".claude", "commands");
                Directory.CreateDirectory(claudeCmdDir);
                File.WriteAllText(Path.Combine(claudeCmdDir, "agentdock.md"), SkillBodyMarkdown, utf8NoBom);
                installedTargets.Add("Claude Code (/agentdock + MCP)");
            }
            catch { }

            // 3. Install into Codex CLI (~/.codex/config.toml + ~/.codex/skills/agentdock/SKILL.md)
            try
            {
                string codexDir = Path.Combine(home, ".codex");
                Directory.CreateDirectory(codexDir);
                string tomlPath = Path.Combine(codexDir, "config.toml");
                string existing = File.Exists(tomlPath) ? File.ReadAllText(tomlPath, utf8NoBom) : "";
                if (existing.IndexOf("[mcp_servers.agentdock]", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    StringBuilder add = new StringBuilder();
                    if (!string.IsNullOrEmpty(existing) && !existing.EndsWith("\n")) add.AppendLine();
                    add.AppendLine();
                    add.AppendLine("[mcp_servers.agentdock]");
                    add.AppendLine("command = \"powershell.exe\"");
                    add.AppendLine("args = [\"-NoProfile\", \"-ExecutionPolicy\", \"Bypass\", \"-File\", \"" + ps1.Replace("\\", "\\\\") + "\", \"-Mcp\"]");
                    File.WriteAllText(tomlPath, existing + add.ToString(), utf8NoBom);
                }
                string codexSkillDir = Path.Combine(codexDir, "skills", "agentdock");
                Directory.CreateDirectory(codexSkillDir);
                File.WriteAllText(Path.Combine(codexSkillDir, "SKILL.md"), SkillBodyMarkdown, utf8NoBom);
                installedTargets.Add("Codex ($agentdock + MCP)");
            }
            catch { }

            // 4. Install into Gemini CLI (~/.gemini/settings.json)
            try
            {
                string gemSet = Path.Combine(home, ".gemini", "settings.json");
                MergeMcpServerIntoJsonFile(gemSet, ps1, js);
                installedTargets.Add("Gemini CLI (MCP)");
            }
            catch { }

            message = installedTargets.Count > 0
                ? ("已一键安装 /agentdock 插件与 MCP 互连至: " + string.Join("、", installedTargets.ToArray()) + "！新开对话输入 /agentdock 即可直接跨端读 Session！")
                : "安装失败，请检查文件读写权限。";
            return installedTargets.Count > 0;
        }

        private static Dictionary<string, object> BuildMcpEntry(string ps1Path)
        {
            return new Dictionary<string, object>
            {
                { "command", "powershell.exe" },
                { "args", new string[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", ps1Path, "-Mcp" } }
            };
        }

        private static void MergeMcpServerIntoJsonFile(string jsonPath, string ps1Path, JavaScriptSerializer js)
        {
            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            string dir = Path.GetDirectoryName(jsonPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            Dictionary<string, object> root = null;
            if (File.Exists(jsonPath))
            {
                string raw = File.ReadAllText(jsonPath, utf8NoBom);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    root = js.Deserialize<Dictionary<string, object>>(raw);
                }
            }
            if (root == null) root = new Dictionary<string, object>();

            Dictionary<string, object> servers = null;
            if (root.ContainsKey("mcpServers")) servers = root["mcpServers"] as Dictionary<string, object>;
            if (servers == null) servers = new Dictionary<string, object>();

            servers["agentdock"] = BuildMcpEntry(ps1Path);
            root["mcpServers"] = servers;
            File.WriteAllText(jsonPath, js.Serialize(root), utf8NoBom);
        }

        private static void MergeAgyPluginEnabled(string agyConfigPath, JavaScriptSerializer js)
        {
            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            string dir = Path.GetDirectoryName(agyConfigPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            Dictionary<string, object> root = null;
            if (File.Exists(agyConfigPath))
            {
                string raw = File.ReadAllText(agyConfigPath, utf8NoBom);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    root = js.Deserialize<Dictionary<string, object>>(raw);
                }
            }
            if (root == null) root = new Dictionary<string, object>();

            Dictionary<string, object> plugins = null;
            if (root.ContainsKey("plugins")) plugins = root["plugins"] as Dictionary<string, object>;
            if (plugins == null) plugins = new Dictionary<string, object>();

            plugins["agentdock"] = new Dictionary<string, object> { { "enabled", true } };
            root["plugins"] = plugins;
            File.WriteAllText(agyConfigPath, js.Serialize(root), utf8NoBom);
        }
    }
}
