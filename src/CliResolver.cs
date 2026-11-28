using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AgentDock
{
    public class ResolvedEngineBinary
    {
        public string id { get; set; }
        public string name { get; set; }
        public string shortName { get; set; }
        public bool available { get; set; }
        public string executablePath { get; set; }
        public string scriptPath { get; set; }
        public string displayPath { get; set; }
        public string version { get; set; }
    }

    public static class CliResolver
    {
        private static readonly object VersionLock = new object();
        private static readonly Dictionary<string, string> VersionCache = new Dictionary<string, string>();
        private static readonly HashSet<string> VersionProbing = new HashSet<string>();

        private static string FindOnPath(string[] names)
        {
            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            string[] dirs = pathEnv.Split(';');
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i].Trim();
                if (string.IsNullOrEmpty(dir)) continue;
                for (int j = 0; j < names.Length; j++)
                {
                    string candidate = Path.Combine(dir, names[j]);
                    if (File.Exists(candidate)) return candidate;
                }
            }
            return null;
        }

        private static string FirstExisting(string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!string.IsNullOrEmpty(candidates[i]) && File.Exists(candidates[i]))
                {
                    return candidates[i];
                }
            }
            return null;
        }

        private static string ResolveNodeExe()
        {
            string p = FindOnPath(new string[] { "node.exe" });
            if (p != null) return p;
            return FirstExisting(new string[] {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "nodejs", "node.exe")
            });
        }

        public static ResolvedEngineBinary ResolveEngine(string id)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            ResolvedEngineBinary res = new ResolvedEngineBinary();
            res.id = id;

            if (id == "agy")
            {
                res.name = "Antigravity (agy)";
                res.shortName = "AGY";
                string p = FirstExisting(new string[] {
                    Path.Combine(localApp, "agy", "bin", "agy.exe"),
                    FindOnPath(new string[] { "agy.exe" })
                });
                res.executablePath = p;
                res.displayPath = p ?? "";
                res.available = p != null;
            }
            else if (id == "claude")
            {
                res.name = "Claude Code";
                res.shortName = "Claude";
                string p = FirstExisting(new string[] {
                    Path.Combine(appData, "npm", "node_modules", "@anthropic-ai", "claude-code", "bin", "claude.exe"),
                    FindOnPath(new string[] { "claude.exe" })
                });
                res.executablePath = p;
                res.displayPath = p ?? "";
                res.available = p != null;
            }
            else if (id == "codex")
            {
                res.name = "Codex CLI";
                res.shortName = "Codex";
                string node = ResolveNodeExe();
                string js = FirstExisting(new string[] {
                    Path.Combine(appData, "npm", "node_modules", "@openai", "codex", "bin", "codex.js")
                });
                if (node != null && js != null)
                {
                    res.executablePath = node;
                    res.scriptPath = js;
                    res.displayPath = js;
                    res.available = true;
                }
                else
                {
                    string exe = FindOnPath(new string[] { "codex.exe" });
                    res.executablePath = exe;
                    res.displayPath = exe ?? "";
                    res.available = exe != null;
                }
            }
            else if (id == "gemini")
            {
                res.name = "Gemini CLI";
                res.shortName = "Gemini";
                string node = ResolveNodeExe();
                string js = FirstExisting(new string[] {
                    Path.Combine(appData, "npm", "node_modules", "@google", "gemini-cli", "bundle", "gemini.js")
                });
                if (node != null && js != null)
                {
                    res.executablePath = node;
                    res.scriptPath = js;
                    res.displayPath = js;
                    res.available = true;
                }
                else
                {
                    string exe = FindOnPath(new string[] { "gemini.exe" });
                    res.executablePath = exe;
                    res.displayPath = exe ?? "";
                    res.available = exe != null;
                }
            }

            if (res.available)
            {
                res.version = GetCachedVersion(res);
            }
            else
            {
                res.version = "";
            }
            return res;
        }

        private static string TryReadNpmPackageVersion(string scriptPath)
        {
            if (string.IsNullOrEmpty(scriptPath)) return null;
            try
            {
                string dir = Path.GetDirectoryName(scriptPath);
                for (int i = 0; i < 3 && !string.IsNullOrEmpty(dir); i++)
                {
                    string pkg = Path.Combine(dir, "package.json");
                    if (File.Exists(pkg))
                    {
                        string text = File.ReadAllText(pkg, Encoding.UTF8);
                        Match m = Regex.Match(text, "\"version\"\\s*:\\s*\"([^\"]+)\"");
                        if (m.Success) return m.Groups[1].Value;
                    }
                    dir = Path.GetDirectoryName(dir);
                }
            }
            catch
            {
            }
            return null;
        }

        private static string GetCachedVersion(ResolvedEngineBinary bin)
        {
            lock (VersionLock)
            {
                string cached;
                if (VersionCache.TryGetValue(bin.id, out cached)) return cached;

                // Fast path (<1ms): read package.json version directly for npm-based CLIs (codex, gemini)
                string pkgVer = TryReadNpmPackageVersion(bin.scriptPath);
                if (!string.IsNullOrEmpty(pkgVer))
                {
                    VersionCache[bin.id] = pkgVer;
                    return pkgVer;
                }

                // Non-blocking background version probe so startup/UI never stalls 8-10s
                if (!VersionProbing.Contains(bin.id))
                {
                    VersionProbing.Add(bin.id);
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate
                    {
                        string ver = "";
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo();
                            psi.FileName = bin.executablePath;
                            psi.Arguments = bin.scriptPath != null
                                ? QuoteArg(bin.scriptPath) + " --version"
                                : "--version";
                            psi.UseShellExecute = false;
                            psi.CreateNoWindow = true;
                            psi.RedirectStandardOutput = true;
                            psi.RedirectStandardError = true;
                            using (Process proc = Process.Start(psi))
                            {
                                if (proc != null)
                                {
                                    string outStr = proc.StandardOutput.ReadToEnd();
                                    proc.WaitForExit(3500);
                                    ver = (outStr ?? "").Trim();
                                    if (ver.Length > 48) ver = ver.Substring(0, 48);
                                }
                            }
                        }
                        catch
                        {
                            ver = "";
                        }
                        lock (VersionLock)
                        {
                            VersionCache[bin.id] = ver;
                            VersionProbing.Remove(bin.id);
                        }
                    });
                }
            }
            return "";
        }

        public static bool IsProcessRunning(string id)
        {
            try
            {
                if (id == "agy")
                {
                    return Process.GetProcessesByName("agy").Length > 0;
                }
                if (id == "claude")
                {
                    return Process.GetProcessesByName("claude").Length > 0;
                }
                if (id == "codex")
                {
                    return Process.GetProcessesByName("codex").Length > 0;
                }
                if (id == "gemini")
                {
                    return Process.GetProcessesByName("gemini").Length > 0;
                }
            }
            catch
            {
            }
            return false;
        }

        public static string QuoteArg(string arg)
        {
            if (arg == null) return "\"\"";
            return "\"" + arg.Replace("\"", "\\\"") + "\"";
        }

        public static bool LaunchInteractiveHandoff(string engineId, string workspaceDir, string handoffPrompt, out string message)
        {
            ResolvedEngineBinary bin = ResolveEngine(engineId);
            if (!bin.available)
            {
                message = "未检测到该工具的本地 CLI 可执行文件: " + engineId;
                return false;
            }

            string safeCwd = (!string.IsNullOrEmpty(workspaceDir) && Directory.Exists(workspaceDir))
                ? workspaceDir
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            string tempDir = Path.Combine(Path.GetTempPath(), "AgentDock");
            if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);

            string idSuffix = DateTime.UtcNow.Ticks.ToString();
            string promptFile = Path.Combine(tempDir, "handoff-" + idSuffix + ".txt");
            string runnerPs1 = Path.Combine(tempDir, "launch-" + idSuffix + ".ps1");

            File.WriteAllText(promptFile, handoffPrompt ?? "", new UTF8Encoding(false));

            StringBuilder ps = new StringBuilder();
            ps.AppendLine("$OutputEncoding = [Console]::OutputEncoding = [System.Text.Encoding]::UTF8");
            ps.AppendLine("Set-Location -LiteralPath '" + safeCwd.Replace("'", "''") + "'");
            ps.AppendLine("$prompt = Get-Content -LiteralPath '" + promptFile.Replace("'", "''") + "' -Raw -Encoding UTF8");
            ps.AppendLine("Write-Host '=== AgentDock Cross-Agent Handoff ===' -ForegroundColor Cyan");
            if (bin.scriptPath != null)
            {
                if (engineId == "codex")
                {
                    ps.AppendLine("& '" + bin.executablePath.Replace("'", "''") + "' '" + bin.scriptPath.Replace("'", "''") + "' $prompt");
                }
                else if (engineId == "gemini")
                {
                    ps.AppendLine("& '" + bin.executablePath.Replace("'", "''") + "' '" + bin.scriptPath.Replace("'", "''") + "' -i $prompt");
                }
            }
            else if (engineId == "agy")
            {
                ps.AppendLine("& '" + bin.executablePath.Replace("'", "''") + "' --prompt-interactive $prompt");
            }
            else if (engineId == "claude")
            {
                ps.AppendLine("& '" + bin.executablePath.Replace("'", "''") + "' $prompt");
            }

            File.WriteAllText(runnerPs1, ps.ToString(), new UTF8Encoding(true));

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                string wtPath = FindOnPath(new string[] { "wt.exe" });
                string pwsh = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
                if (!File.Exists(pwsh)) pwsh = "powershell.exe";

                if (wtPath != null)
                {
                    psi.FileName = wtPath;
                    psi.Arguments = "-d " + QuoteArg(safeCwd) + " " + QuoteArg(pwsh) + " -NoExit -ExecutionPolicy Bypass -File " + QuoteArg(runnerPs1);
                }
                else
                {
                    psi.FileName = pwsh;
                    psi.Arguments = "-NoExit -ExecutionPolicy Bypass -File " + QuoteArg(runnerPs1);
                    psi.WorkingDirectory = safeCwd;
                }
                psi.UseShellExecute = true;
                Process.Start(psi);
                message = "已在终端启动 " + bin.name + " 并自动注入交接上下文";
                return true;
            }
            catch (Exception ex)
            {
                message = "启动终端失败: " + ex.Message;
                return false;
            }
        }

        public static void ReadGitWorkspaceSummary(string workspaceDir, out string branch, out List<string> changedFiles)
        {
            branch = "";
            changedFiles = new List<string>();
            if (string.IsNullOrEmpty(workspaceDir) || !Directory.Exists(workspaceDir)) return;

            try
            {
                string gitExe = FindOnPath(new string[] { "git.exe" });
                if (gitExe == null) return;

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = gitExe;
                psi.Arguments = "-C " + QuoteArg(workspaceDir) + " status --porcelain=v1 -b";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;

                using (Process proc = Process.Start(psi))
                {
                    if (proc == null) return;
                    string output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(2000);
                    if (proc.ExitCode != 0 || string.IsNullOrEmpty(output)) return;

                    string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i];
                        if (line.StartsWith("## "))
                        {
                            string b = line.Substring(3).Trim();
                            int dots = b.IndexOf("...");
                            branch = dots > 0 ? b.Substring(0, dots) : b;
                        }
                        else
                        {
                            changedFiles.Add(line.Trim());
                            if (changedFiles.Count >= 20) break;
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static string ExtractEdgeOrChromePath()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return FirstExisting(new string[] {
                Path.Combine(pf86, "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(pf, "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(pf, "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(pf86, "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(local, "Google", "Chrome", "Application", "chrome.exe")
            });
        }
    }
}
