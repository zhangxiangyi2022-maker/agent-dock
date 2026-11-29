using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AgentDock
{
    public class SyncRuleTarget
    {
        public string fileName { get; set; }
        public string engineLabel { get; set; }
        public bool exists { get; set; }
        public long bytes { get; set; }
        public string shaShort { get; set; }
        public bool inSync { get; set; }
    }

    public class SyncMcpHostInfo
    {
        public string engine { get; set; }
        public string configPath { get; set; }
        public bool exists { get; set; }
        public List<string> serverNames { get; set; }
        public int skillCount { get; set; }

        public SyncMcpHostInfo()
        {
            serverNames = new List<string>();
        }
    }

    public class SyncReport
    {
        public string workspaceDir { get; set; }
        public string primaryRuleFile { get; set; }
        public string primaryRuleHash { get; set; }
        public List<SyncRuleTarget> ruleTargets { get; set; }
        public List<SyncMcpHostInfo> mcpHosts { get; set; }
        public List<string> allDiscoveredServers { get; set; }
        public string statusMessage { get; set; }

        public SyncReport()
        {
            ruleTargets = new List<SyncRuleTarget>();
            mcpHosts = new List<SyncMcpHostInfo>();
            allDiscoveredServers = new List<string>();
        }
    }

    // Mirrors Kasakir-AI/agent-sync capabilities natively inside AgentDock:
    // keeps project rules (AGENTS.md / CLAUDE.md / GEMINI.md / .cursorrules) and custom MCP servers aligned safely.
    public static class AgentSync
    {
        private static readonly string[] RuleCandidates = new string[]
        {
            "AGENTS.md",
            "CLAUDE.md",
            "GEMINI.md",
            ".cursorrules"
        };

        private static readonly string[] RuleLabels = new string[]
        {
            "通用 / Codex / AGY",
            "Claude Code",
            "Gemini CLI",
            "Cursor"
        };

        private static string ComputeShortSha256(string path)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                int offset = (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) ? 3 : 0;
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] h = sha.ComputeHash(bytes, offset, bytes.Length - offset);
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < 4 && i < h.Length; i++)
                    {
                        sb.Append(h[i].ToString("x2"));
                    }
                    return sb.ToString();
                }
            }
            catch { return ""; }
        }

        private static int CountSkillsInDir(string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) return 0;
                int md = Directory.GetFiles(dir, "*.md", SearchOption.AllDirectories).Length;
                return md;
            }
            catch { return 0; }
        }

        private static List<string> ReadJsonMcpServerNames(string jsonPath)
        {
            List<string> list = new List<string>();
            if (!File.Exists(jsonPath)) return list;
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                Dictionary<string, object> root = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(jsonPath, Encoding.UTF8));
                if (root != null && root.ContainsKey("mcpServers"))
                {
                    Dictionary<string, object> servers = root["mcpServers"] as Dictionary<string, object>;
                    if (servers != null)
                    {
                        foreach (string k in servers.Keys) list.Add(k);
                    }
                }
            }
            catch { }
            return list;
        }

        private static List<string> ReadCodexTomlMcpNames(string tomlPath)
        {
            List<string> list = new List<string>();
            if (!File.Exists(tomlPath)) return list;
            try
            {
                string txt = File.ReadAllText(tomlPath, Encoding.UTF8);
                MatchCollection mc = Regex.Matches(txt, "\\[mcp_servers\\.([A-Za-z0-9_\\-]+)\\]");
                for (int i = 0; i < mc.Count; i++)
                {
                    string name = mc[i].Groups[1].Value;
                    if (!list.Contains(name)) list.Add(name);
                }
            }
            catch { }
            return list;
        }

        public static SyncReport Inspect(string workspaceDir)
        {
            SyncReport rep = new SyncReport();
            rep.workspaceDir = workspaceDir ?? "";

            string primaryPath = "";
            string primaryHash = "";
            if (!string.IsNullOrEmpty(workspaceDir) && Directory.Exists(workspaceDir))
            {
                for (int i = 0; i < RuleCandidates.Length; i++)
                {
                    string p = Path.Combine(workspaceDir, RuleCandidates[i]);
                    if (File.Exists(p))
                    {
                        primaryPath = RuleCandidates[i];
                        primaryHash = ComputeShortSha256(p);
                        break;
                    }
                }
                rep.primaryRuleFile = primaryPath;
                rep.primaryRuleHash = primaryHash;

                for (int i = 0; i < RuleCandidates.Length; i++)
                {
                    string fn = RuleCandidates[i];
                    string full = Path.Combine(workspaceDir, fn);
                    SyncRuleTarget t = new SyncRuleTarget();
                    t.fileName = fn;
                    t.engineLabel = RuleLabels[i];
                    t.exists = File.Exists(full);
                    if (t.exists)
                    {
                        try { t.bytes = new FileInfo(full).Length; } catch { }
                        t.shaShort = ComputeShortSha256(full);
                        t.inSync = !string.IsNullOrEmpty(primaryHash) && t.shaShort == primaryHash;
                    }
                    rep.ruleTargets.Add(t);
                }
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            HashSet<string> unionSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Antigravity
            string agyMcp = Path.Combine(home, ".gemini", "config", "mcp_config.json");
            List<string> agyServers = ReadJsonMcpServerNames(agyMcp);
            string agyPluginMcp = Path.Combine(home, ".gemini", "config", "plugins", "agentdock", "mcp_config.json");
            List<string> agyPlugServers = ReadJsonMcpServerNames(agyPluginMcp);
            for (int i = 0; i < agyPlugServers.Count; i++) if (!agyServers.Contains(agyPlugServers[i])) agyServers.Add(agyPlugServers[i]);
            rep.mcpHosts.Add(new SyncMcpHostInfo
            {
                engine = "Antigravity",
                configPath = agyMcp,
                exists = File.Exists(agyMcp) || File.Exists(agyPluginMcp),
                serverNames = agyServers,
                skillCount = CountSkillsInDir(Path.Combine(home, ".gemini", "config", "plugins")) + CountSkillsInDir(Path.Combine(home, ".agents", "skills"))
            });

            // 2. Claude Code
            string claudeJson = Path.Combine(home, ".claude.json");
            List<string> claudeServers = ReadJsonMcpServerNames(claudeJson);
            rep.mcpHosts.Add(new SyncMcpHostInfo
            {
                engine = "Claude Code",
                configPath = claudeJson,
                exists = File.Exists(claudeJson),
                serverNames = claudeServers,
                skillCount = CountSkillsInDir(Path.Combine(home, ".claude", "commands")) + CountSkillsInDir(Path.Combine(home, ".claude", "skills"))
            });

            // 3. Codex CLI
            string codexToml = Path.Combine(home, ".codex", "config.toml");
            List<string> codexServers = ReadCodexTomlMcpNames(codexToml);
            rep.mcpHosts.Add(new SyncMcpHostInfo
            {
                engine = "Codex CLI",
                configPath = codexToml,
                exists = File.Exists(codexToml),
                serverNames = codexServers,
                skillCount = CountSkillsInDir(Path.Combine(home, ".codex", "skills"))
            });

            // 4. Gemini CLI
            string geminiJson = Path.Combine(home, ".gemini", "settings.json");
            List<string> geminiServers = ReadJsonMcpServerNames(geminiJson);
            rep.mcpHosts.Add(new SyncMcpHostInfo
            {
                engine = "Gemini CLI",
                configPath = geminiJson,
                exists = File.Exists(geminiJson),
                serverNames = geminiServers,
                skillCount = CountSkillsInDir(Path.Combine(home, ".gemini", "skills"))
            });

            for (int h = 0; h < rep.mcpHosts.Count; h++)
            {
                List<string> names = rep.mcpHosts[h].serverNames;
                for (int j = 0; j < names.Count; j++)
                {
                    if (unionSet.Add(names[j])) rep.allDiscoveredServers.Add(names[j]);
                }
            }

            int aligned = 0;
            for (int i = 0; i < rep.ruleTargets.Count; i++) if (rep.ruleTargets[i].inSync) aligned++;
            rep.statusMessage = string.IsNullOrEmpty(rep.primaryRuleFile)
                ? string.Format("当前目录暂无规则文件 · 已发现 {0} 个全局 MCP 服务", rep.allDiscoveredServers.Count)
                : string.Format("主规则 `{0}` ({1}) · {2}/{3} 规则端已对齐 · 共 {4} 个 MCP 服务", rep.primaryRuleFile, rep.primaryRuleHash, aligned, rep.ruleTargets.Count, rep.allDiscoveredServers.Count);
            return rep;
        }

        private static void BackupIfExists(string targetPath)
        {
            if (!File.Exists(targetPath)) return;
            try
            {
                string bakDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AgentDock", "sync-backups");
                Directory.CreateDirectory(bakDir);
                string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                string bakName = Path.GetFileName(targetPath) + "." + stamp + ".bak";
                File.Copy(targetPath, Path.Combine(bakDir, bakName), true);
            }
            catch { }
        }

        public static bool SyncWorkspaceRules(string workspaceDir, string sourceFileName, out string message)
        {
            if (string.IsNullOrEmpty(workspaceDir) || !Directory.Exists(workspaceDir))
            {
                message = "工作区目录无效，请先选择有效的项目文件夹。";
                return false;
            }

            string srcName = (sourceFileName ?? "").Trim();
            string srcPath = !string.IsNullOrEmpty(srcName) ? Path.Combine(workspaceDir, srcName) : "";
            if (string.IsNullOrEmpty(srcPath) || !File.Exists(srcPath))
            {
                for (int i = 0; i < RuleCandidates.Length; i++)
                {
                    string p = Path.Combine(workspaceDir, RuleCandidates[i]);
                    if (File.Exists(p))
                    {
                        srcName = RuleCandidates[i];
                        srcPath = p;
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(srcPath) || !File.Exists(srcPath))
            {
                message = "该目录下未找到 AGENTS.md / CLAUDE.md / GEMINI.md / .cursorrules 任意规则文件，无法同步。";
                return false;
            }

            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            string content = File.ReadAllText(srcPath, Encoding.UTF8);
            string srcHash = ComputeShortSha256(srcPath);
            int updatedCount = 0;

            for (int i = 0; i < RuleCandidates.Length; i++)
            {
                string fn = RuleCandidates[i];
                if (string.Equals(fn, srcName, StringComparison.OrdinalIgnoreCase)) continue;
                string dst = Path.Combine(workspaceDir, fn);
                if (File.Exists(dst) && ComputeShortSha256(dst) == srcHash) continue;
                BackupIfExists(dst);
                File.WriteAllText(dst, content, utf8NoBom);
                updatedCount++;
            }

            message = updatedCount > 0
                ? string.Format("已以 `{0}` 为基准对齐 {1} 个规则文件（原覆盖文件已自动备份至 LocalAppData\\AgentDock\\sync-backups）", srcName, updatedCount)
                : string.Format("工作区全部 4 端规则文件均已与 `{0}` 保持一致，无需覆盖。", srcName);
            return true;
        }

        // Safely propagates custom stdio/http MCP entries between JSON-based hosts (~/.claude.json <-> ~/.gemini/settings.json <-> ~/.gemini/config/mcp_config.json)
        public static bool SyncJsonMcpConfigs(out string message)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] jsonHosts = new string[]
            {
                Path.Combine(home, ".gemini", "config", "mcp_config.json"),
                Path.Combine(home, ".claude.json"),
                Path.Combine(home, ".gemini", "settings.json")
            };

            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> unionServers = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < jsonHosts.Length; i++)
            {
                if (!File.Exists(jsonHosts[i])) continue;
                try
                {
                    string raw = File.ReadAllText(jsonHosts[i], Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    Dictionary<string, object> root = js.Deserialize<Dictionary<string, object>>(raw);
                    if (root == null || !root.ContainsKey("mcpServers")) continue;
                    Dictionary<string, object> srvs = root["mcpServers"] as Dictionary<string, object>;
                    if (srvs == null) continue;
                    foreach (KeyValuePair<string, object> kv in srvs)
                    {
                        if (!unionServers.ContainsKey(kv.Key) && kv.Value != null)
                        {
                            unionServers[kv.Key] = kv.Value;
                        }
                    }
                }
                catch { }
            }

            if (unionServers.Count == 0)
            {
                message = "未在本地 JSON 宿主配置中检测到可同步的 MCP 服务条目。";
                return false;
            }

            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            int syncedHosts = 0;
            int addedEntries = 0;

            for (int i = 0; i < jsonHosts.Length; i++)
            {
                string hp = jsonHosts[i];
                try
                {
                    string dir = Path.GetDirectoryName(hp);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                    Dictionary<string, object> root = null;
                    if (File.Exists(hp))
                    {
                        string raw = File.ReadAllText(hp, utf8NoBom);
                        if (!string.IsNullOrWhiteSpace(raw)) root = js.Deserialize<Dictionary<string, object>>(raw);
                    }
                    if (root == null) root = new Dictionary<string, object>();

                    Dictionary<string, object> srvs = root.ContainsKey("mcpServers") ? root["mcpServers"] as Dictionary<string, object> : null;
                    if (srvs == null) srvs = new Dictionary<string, object>();

                    int addedHere = 0;
                    foreach (KeyValuePair<string, object> kv in unionServers)
                    {
                        if (!srvs.ContainsKey(kv.Key))
                        {
                            srvs[kv.Key] = kv.Value;
                            addedHere++;
                            addedEntries++;
                        }
                    }

                    if (addedHere > 0 || !File.Exists(hp))
                    {
                        BackupIfExists(hp);
                        root["mcpServers"] = srvs;
                        File.WriteAllText(hp, js.Serialize(root), utf8NoBom);
                        syncedHosts++;
                    }
                }
                catch { }
            }

            message = addedEntries > 0
                ? string.Format("已汇总 {0} 个 MCP 服务，并向 {1} 个宿主配置补齐了 {2} 处缺失条目（既有配置零破坏）。", unionServers.Count, syncedHosts, addedEntries)
                : string.Format("3 大 JSON 宿主（Antigravity / Claude Code / Gemini CLI）共 {0} 个 MCP 服务均已对齐。", unionServers.Count);
            return true;
        }
    }
}
