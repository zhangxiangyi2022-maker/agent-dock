using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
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
        public bool cliAvailable { get; set; }
        public bool desktopAvailable { get; set; }
        public string desktopAppName { get; set; }
        public string desktopAppTarget { get; set; }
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

        private static readonly object DesktopAppsLock = new object();
        private static Dictionary<string, KeyValuePair<string, string>> DesktopAppsCache;
        private static DateTime DesktopAppsCacheTime = DateTime.MinValue;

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

        // Discovers installed Windows Desktop AI GUI apps (Microsoft Store MSIX / Win32 Start Menu apps) via Shell.Application COM
        private static Dictionary<string, KeyValuePair<string, string>> GetInstalledDesktopApps()
        {
            lock (DesktopAppsLock)
            {
                if (DesktopAppsCache != null && (DateTime.UtcNow - DesktopAppsCacheTime).TotalSeconds < 60)
                {
                    return DesktopAppsCache;
                }
            }

            Dictionary<string, KeyValuePair<string, string>> map = new Dictionary<string, KeyValuePair<string, string>>();
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            // Direct Win32 path check for Antigravity IDE
            string agyIdeExe = Path.Combine(localApp, "Programs", "Antigravity", "Antigravity.exe");
            if (File.Exists(agyIdeExe))
            {
                map["agy"] = new KeyValuePair<string, string>("Antigravity IDE", "exe:" + agyIdeExe);
            }

            try
            {
                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType != null)
                {
                    object shell = Activator.CreateInstance(shellType);
                    object folder = shellType.InvokeMember("NameSpace", BindingFlags.InvokeMethod, null, shell, new object[] { "shell:AppsFolder" });
                    if (folder != null)
                    {
                        object items = folder.GetType().InvokeMember("Items", BindingFlags.InvokeMethod, null, folder, null);
                        if (items != null)
                        {
                            int count = Convert.ToInt32(items.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, items, null));
                            for (int i = 0; i < count; i++)
                            {
                                object item = items.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, items, new object[] { i });
                                if (item == null) continue;
                                Type it = item.GetType();
                                string name = Convert.ToString(it.InvokeMember("Name", BindingFlags.GetProperty, null, item, null) ?? "");
                                string appId = Convert.ToString(it.InvokeMember("Path", BindingFlags.GetProperty, null, item, null) ?? "");
                                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(appId)) continue;

                                if (!map.ContainsKey("agy") && (name.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) >= 0))
                                {
                                    map["agy"] = new KeyValuePair<string, string>(name, "appid:" + appId);
                                }
                                else if (!map.ContainsKey("claude") && name.Equals("Claude", StringComparison.OrdinalIgnoreCase))
                                {
                                    map["claude"] = new KeyValuePair<string, string>("Claude Desktop", "appid:" + appId);
                                }
                                else if (!map.ContainsKey("codex") && (appId.IndexOf("OpenAI.Codex", StringComparison.OrdinalIgnoreCase) >= 0 || name.Equals("ChatGPT", StringComparison.OrdinalIgnoreCase) || name.Equals("Codex", StringComparison.OrdinalIgnoreCase)))
                                {
                                    map["codex"] = new KeyValuePair<string, string>(name + " Desktop", "appid:" + appId);
                                }
                                else if (!map.ContainsKey("gemini") && name.Equals("Gemini", StringComparison.OrdinalIgnoreCase))
                                {
                                    map["gemini"] = new KeyValuePair<string, string>("Gemini Desktop", "appid:" + appId);
                                }
                                else if (!map.ContainsKey("deepseek") && name.IndexOf("DeepSeek", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    map["deepseek"] = new KeyValuePair<string, string>(name, "appid:" + appId);
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            lock (DesktopAppsLock)
            {
                DesktopAppsCache = map;
                DesktopAppsCacheTime = DateTime.UtcNow;
            }
            return map;
        }

        public static ResolvedEngineBinary ResolveEngine(string id)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            Dictionary<string, KeyValuePair<string, string>> desktopMap = GetInstalledDesktopApps();

            ResolvedEngineBinary res = new ResolvedEngineBinary();
            res.id = id;

            KeyValuePair<string, string> deskInfo;
            if (desktopMap.TryGetValue(id, out deskInfo))
            {
                res.desktopAvailable = true;
                res.desktopAppName = deskInfo.Key;
                res.desktopAppTarget = deskInfo.Value;
            }

            if (id == "agy")
            {
                res.name = "Antigravity";
                res.shortName = "AGY";
                string p = FirstExisting(new string[] {
                    Path.Combine(localApp, "agy", "bin", "agy.exe"),
                    FindOnPath(new string[] { "agy.exe" })
                });
                res.executablePath = p;
                res.cliAvailable = p != null;
                res.displayPath = res.desktopAvailable ? res.desktopAppName : (p ?? "");
                res.available = res.cliAvailable || res.desktopAvailable;
            }
            else if (id == "claude")
            {
                res.name = "Claude";
                res.shortName = "Claude";
                string p = FirstExisting(new string[] {
                    Path.Combine(appData, "npm", "node_modules", "@anthropic-ai", "claude-code", "bin", "claude.exe"),
                    FindOnPath(new string[] { "claude.exe" })
                });
                res.executablePath = p;
                res.cliAvailable = p != null;
                res.displayPath = res.desktopAvailable ? res.desktopAppName : (p ?? "");
                res.available = res.cliAvailable || res.desktopAvailable;
            }
            else if (id == "codex")
            {
                res.name = "Codex / ChatGPT";
                res.shortName = "Codex";
                string node = ResolveNodeExe();
                string js = FirstExisting(new string[] {
                    Path.Combine(appData, "npm", "node_modules", "@openai", "codex", "bin", "codex.js")
                });
                if (node != null && js != null)
                {
                    res.executablePath = node;
                    res.scriptPath = js;
                    res.cliAvailable = true;
                }
                else
                {
                    string exe = FindOnPath(new string[] { "codex.exe" });
                    res.executablePath = exe;
                    res.cliAvailable = exe != null;
                }
                res.displayPath = res.desktopAvailable ? res.desktopAppName : (res.scriptPath ?? res.executablePath ?? "");
                res.available = res.cliAvailable || res.desktopAvailable;
            }
            else if (id == "gemini")
            {
                res.name = "Gemini";
                res.shortName = "Gemini";
                string node = ResolveNodeExe();
                string js = FirstExisting(new string[] {
                    Path.Combine(appData, "npm", "node_modules", "@google", "gemini-cli", "bundle", "gemini.js")
                });
                if (node != null && js != null)
                {
                    res.executablePath = node;
                    res.scriptPath = js;
                    res.cliAvailable = true;
                }
                else
                {
                    string exe = FindOnPath(new string[] { "gemini.exe" });
                    res.executablePath = exe;
                    res.cliAvailable = exe != null;
                }
                res.displayPath = res.desktopAvailable ? res.desktopAppName : (res.scriptPath ?? res.executablePath ?? "");
                res.available = res.cliAvailable || res.desktopAvailable;
            }
            else if (id == "deepseek")
            {
                res.name = "DeepSeek";
                res.shortName = "DeepSeek";
                ResolvedEngineBinary claudeBin = ResolveEngine("claude");
                res.executablePath = claudeBin.cliAvailable ? claudeBin.executablePath : "https://chat.deepseek.com/";
                res.cliAvailable = claudeBin.cliAvailable;
                if (!res.desktopAvailable)
                {
                    res.desktopAvailable = true;
                    res.desktopAppName = "DeepSeek 桌面窗";
                    res.desktopAppTarget = "webapp:https://chat.deepseek.com/";
                }
                res.displayPath = res.desktopAppName;
                res.available = true;
                res.version = res.desktopAvailable ? "Desktop+CLI" : "Web";
                return res;
            }

            if (res.cliAvailable)
            {
                res.version = GetCachedVersion(res);
            }
            else
            {
                res.version = res.desktopAvailable ? "Desktop" : "";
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
            catch { }
            return null;
        }

        private static string GetCachedVersion(ResolvedEngineBinary bin)
        {
            lock (VersionLock)
            {
                string cached;
                if (VersionCache.TryGetValue(bin.id, out cached)) return cached;

                string pkgVer = TryReadNpmPackageVersion(bin.scriptPath);
                if (!string.IsNullOrEmpty(pkgVer))
                {
                    VersionCache[bin.id] = pkgVer;
                    return pkgVer;
                }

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
                        catch { ver = ""; }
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
                    return Process.GetProcessesByName("Antigravity").Length > 0 || Process.GetProcessesByName("agy").Length > 0;
                }
                if (id == "claude")
                {
                    return Process.GetProcessesByName("claude").Length > 0 || Process.GetProcessesByName("Claude").Length > 0;
                }
                if (id == "codex")
                {
                    return Process.GetProcessesByName("codex").Length > 0 || Process.GetProcessesByName("Codex").Length > 0 || Process.GetProcessesByName("ChatGPT").Length > 0;
                }
                if (id == "gemini")
                {
                    return Process.GetProcessesByName("gemini").Length > 0;
                }
            }
            catch { }
            return false;
        }

        public static string QuoteArg(string arg)
        {
            if (arg == null) return "\"\"";
            return "\"" + arg.Replace("\"", "\\\"") + "\"";
        }

        private static void CopyToClipboardSta(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                if (System.Threading.Thread.CurrentThread.GetApartmentState() == System.Threading.ApartmentState.STA)
                {
                    System.Windows.Forms.Clipboard.SetText(text);
                    return;
                }
                System.Threading.ManualResetEvent done = new System.Threading.ManualResetEvent(false);
                System.Threading.Thread t = new System.Threading.Thread(new System.Threading.ThreadStart(delegate
                {
                    try { System.Windows.Forms.Clipboard.SetText(text); }
                    catch { }
                    finally { done.Set(); }
                }));
                t.SetApartmentState(System.Threading.ApartmentState.STA);
                t.Start();
                done.WaitOne(1500);
            }
            catch { }
        }

        // Launches or focuses the native Windows Desktop App (Antigravity IDE, Claude Desktop, ChatGPT/Codex Desktop, Gemini Desktop, DeepSeek App)!
        public static bool LaunchDesktopAppHandoff(string engineId, string workspaceDir, string handoffPrompt, AppSettings settings, out string message)
        {
            CopyToClipboardSta(handoffPrompt ?? "");
            ResolvedEngineBinary bin = ResolveEngine(engineId);
            string safeCwd = (!string.IsNullOrEmpty(workspaceDir) && Directory.Exists(workspaceDir))
                ? workspaceDir
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (bin.desktopAvailable && !string.IsNullOrEmpty(bin.desktopAppTarget))
            {
                try
                {
                    if (bin.desktopAppTarget.StartsWith("exe:"))
                    {
                        string exe = bin.desktopAppTarget.Substring(4);
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = exe;
                        if (engineId == "agy") psi.Arguments = QuoteArg(safeCwd);
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                        message = "已复制全量接管包并唤起 " + bin.desktopAppName + "（直接 Ctrl+V 粘贴回车即可无缝接手！）";
                        return true;
                    }
                    if (bin.desktopAppTarget.StartsWith("appid:"))
                    {
                        string appId = bin.desktopAppTarget.Substring(6);
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = "explorer.exe";
                        psi.Arguments = "shell:AppsFolder\\" + appId;
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                        message = "已复制全量接管包并唤起 " + bin.desktopAppName + "（直接 Ctrl+V 粘贴回车即可无缝接手！）";
                        return true;
                    }
                    if (bin.desktopAppTarget.StartsWith("webapp:"))
                    {
                        string url = bin.desktopAppTarget.Substring(7);
                        string browser = ExtractEdgeOrChromePath();
                        if (!string.IsNullOrEmpty(browser))
                        {
                            string prof = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AgentDock", "deepseek-app");
                            if (!Directory.Exists(prof)) Directory.CreateDirectory(prof);
                            ProcessStartInfo psi = new ProcessStartInfo();
                            psi.FileName = browser;
                            psi.Arguments = "--user-data-dir=" + QuoteArg(prof) + " --window-size=1100,780 --app=" + QuoteArg(url);
                            psi.UseShellExecute = false;
                            Process.Start(psi);
                        }
                        else
                        {
                            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                        }
                        message = "已复制全量接管包并打开 DeepSeek 独立桌面窗（Ctrl+V 粘贴即可接着聊！）";
                        return true;
                    }
                }
                catch
                {
                    // Fall through to CLI or web fallback
                }
            }

            return LaunchCliHandoffWithSettings(engineId, workspaceDir, handoffPrompt, settings, out message);
        }

        public static bool LaunchInteractiveHandoff(string engineId, string workspaceDir, string handoffPrompt, out string message)
        {
            AppSettings s = SettingsStore.Load();
            return LaunchInteractiveHandoffWithSettings(engineId, workspaceDir, handoffPrompt, s, out message);
        }

        public static bool LaunchInteractiveHandoffWithSettings(string engineId, string workspaceDir, string handoffPrompt, AppSettings settings, out string message)
        {
            AppSettings eff = settings ?? SettingsStore.Load();
            if (eff.preferDesktopLaunch)
            {
                return LaunchDesktopAppHandoff(engineId, workspaceDir, handoffPrompt, eff, out message);
            }
            return LaunchCliHandoffWithSettings(engineId, workspaceDir, handoffPrompt, eff, out message);
        }

        public static bool LaunchCliHandoffWithSettings(string engineId, string workspaceDir, string handoffPrompt, AppSettings settings, out string message)
        {
            AppSettings effSettings = settings ?? SettingsStore.Load();
            CopyToClipboardSta(handoffPrompt ?? "");

            if (engineId == "deepseek")
            {
                string modeDesc;
                string dsKey = SettingsStore.GetEffectiveDeepSeekKey(effSettings, out modeDesc);
                ResolvedEngineBinary claudeBin = ResolveEngine("claude");

                if (string.IsNullOrEmpty(dsKey) || !claudeBin.cliAvailable)
                {
                    return LaunchDesktopAppHandoff("deepseek", workspaceDir, handoffPrompt, effSettings, out message);
                }

                string dsSafeCwd = (!string.IsNullOrEmpty(workspaceDir) && Directory.Exists(workspaceDir))
                    ? workspaceDir
                    : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string dsTempDir = Path.Combine(Path.GetTempPath(), "AgentDock");
                if (!Directory.Exists(dsTempDir)) Directory.CreateDirectory(dsTempDir);

                string dsSuffix = DateTime.UtcNow.Ticks.ToString();
                string dsPromptFile = Path.Combine(dsTempDir, "takeover-" + dsSuffix + ".md");
                string dsRunnerPs1 = Path.Combine(dsTempDir, "launch-ds-" + dsSuffix + ".ps1");
                File.WriteAllText(dsPromptFile, handoffPrompt ?? "", new UTF8Encoding(false));

                byte[] entropy = Encoding.UTF8.GetBytes("AgentDock.DeepSeek.V1");
                string runtimeProtectedB64 = Convert.ToBase64String(
                    System.Security.Cryptography.ProtectedData.Protect(
                        Encoding.UTF8.GetBytes(dsKey),
                        entropy,
                        System.Security.Cryptography.DataProtectionScope.CurrentUser
                    )
                );
                string dsModel = (effSettings.deepseekModel == "deepseek-reasoner") ? "deepseek-reasoner" : "deepseek-chat";
                string dsBootstrap = "请立即读取本地接管简报文件 \"" + dsPromptFile + "\" 的完整内容（内含前序 AI 会话的初始目标、关键决策脉络、已修改文件清单、Git Diff 与最近完整对话）。读完后无需寒暄或重复询问背景，先快速核对工作区对应代码文件，直接无缝接手继续完成任务！";

                StringBuilder dsPs = new StringBuilder();
                dsPs.AppendLine("Add-Type -AssemblyName System.Security");
                dsPs.AppendLine("$OutputEncoding = [Console]::OutputEncoding = [System.Text.Encoding]::UTF8");
                dsPs.AppendLine("Set-Location -LiteralPath '" + dsSafeCwd.Replace("'", "''") + "'");
                dsPs.AppendLine("$ent = [System.Text.Encoding]::UTF8.GetBytes('AgentDock.DeepSeek.V1')");
                dsPs.AppendLine("$enc = [Convert]::FromBase64String('" + runtimeProtectedB64 + "')");
                dsPs.AppendLine("$k = [System.Text.Encoding]::UTF8.GetString([System.Security.Cryptography.ProtectedData]::Unprotect($enc, $ent, [System.Security.Cryptography.DataProtectionScope]::CurrentUser))");
                dsPs.AppendLine("$env:ANTHROPIC_BASE_URL = 'https://api.deepseek.com/anthropic'");
                dsPs.AppendLine("$env:ANTHROPIC_AUTH_TOKEN = $k");
                dsPs.AppendLine("$env:ANTHROPIC_API_KEY = $k");
                dsPs.AppendLine("$env:ANTHROPIC_MODEL = '" + dsModel + "'");
                dsPs.AppendLine("$env:ANTHROPIC_SMALL_FAST_MODEL = 'deepseek-chat'");
                dsPs.AppendLine("$env:API_TIMEOUT_MS = '600000'");
                dsPs.AppendLine("$env:CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC = '1'");
                dsPs.AppendLine("Remove-Variable k, enc -ErrorAction SilentlyContinue");
                dsPs.AppendLine("$boot = '" + dsBootstrap.Replace("'", "''") + "'");
                dsPs.AppendLine("Write-Host '=== AgentDock Full-State Takeover -> DeepSeek (" + dsModel + ") ===' -ForegroundColor Cyan");
                dsPs.AppendLine("& '" + claudeBin.executablePath.Replace("'", "''") + "' $boot");

                File.WriteAllText(dsRunnerPs1, dsPs.ToString(), new UTF8Encoding(true));

                try
                {
                    ProcessStartInfo dsPsi = new ProcessStartInfo();
                    string wt = FindOnPath(new string[] { "wt.exe" });
                    string pwshExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
                    if (!File.Exists(pwshExe)) pwshExe = "powershell.exe";
                    if (wt != null)
                    {
                        dsPsi.FileName = wt;
                        dsPsi.Arguments = "-d " + QuoteArg(dsSafeCwd) + " " + QuoteArg(pwshExe) + " -NoExit -ExecutionPolicy Bypass -File " + QuoteArg(dsRunnerPs1);
                    }
                    else
                    {
                        dsPsi.FileName = pwshExe;
                        dsPsi.Arguments = "-NoExit -ExecutionPolicy Bypass -File " + QuoteArg(dsRunnerPs1);
                        dsPsi.WorkingDirectory = dsSafeCwd;
                    }
                    dsPsi.UseShellExecute = true;
                    Process.Start(dsPsi);
                    message = "已用 DeepSeek (" + dsModel + ") 拉起 Claude Code 终端并注入全量接管包";
                    return true;
                }
                catch (Exception ex)
                {
                    message = "启动 DeepSeek 终端失败: " + ex.Message;
                    return false;
                }
            }

            ResolvedEngineBinary bin = ResolveEngine(engineId);
            if (!bin.cliAvailable)
            {
                return LaunchDesktopAppHandoff(engineId, workspaceDir, handoffPrompt, effSettings, out message);
            }

            string safeCwd = (!string.IsNullOrEmpty(workspaceDir) && Directory.Exists(workspaceDir))
                ? workspaceDir
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            string tempDir = Path.Combine(Path.GetTempPath(), "AgentDock");
            if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);

            string idSuffix = DateTime.UtcNow.Ticks.ToString();
            string promptFile = Path.Combine(tempDir, "takeover-" + idSuffix + ".md");
            string runnerPs1 = Path.Combine(tempDir, "launch-" + idSuffix + ".ps1");

            File.WriteAllText(promptFile, handoffPrompt ?? "", new UTF8Encoding(false));

            string bootInstruction = "请立即读取本地接管简报文件 \"" + promptFile + "\" 的完整内容（内含前序 AI 会话的初始目标、关键决策脉络、已修改文件清单、Git Diff 与最近完整对话）。读完后无需寒暄或重复询问背景，先快速核对工作区对应代码文件，直接无缝接手继续完成任务！";

            StringBuilder ps = new StringBuilder();
            ps.AppendLine("$OutputEncoding = [Console]::OutputEncoding = [System.Text.Encoding]::UTF8");
            ps.AppendLine("Set-Location -LiteralPath '" + safeCwd.Replace("'", "''") + "'");
            ps.AppendLine("$boot = '" + bootInstruction.Replace("'", "''") + "'");
            ps.AppendLine("Write-Host '=== AgentDock Full-State Takeover (" + promptFile.Replace("'", "''") + ") ===' -ForegroundColor Cyan");
            if (bin.scriptPath != null)
            {
                if (engineId == "codex")
                {
                    ps.AppendLine("& '" + bin.executablePath.Replace("'", "''") + "' '" + bin.scriptPath.Replace("'", "''") + "' $boot");
                }
                else if (engineId == "gemini")
                {
                    ps.AppendLine("& '" + bin.executablePath.Replace("'", "''") + "' '" + bin.scriptPath.Replace("'", "''") + "' -i $boot");
                }
            }
            else if (engineId == "agy")
            {
                ps.AppendLine("& '" + bin.executablePath.Replace("'", "''") + "' --prompt-interactive $boot");
            }
            else if (engineId == "claude")
            {
                ps.AppendLine("& '" + bin.executablePath.Replace("'", "''") + "' $boot");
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
                message = "已在终端启动 " + bin.name + " 并自动注入全量工程接管包";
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
            catch { }
        }

        public static string ReadGitDiffExcerpt(string workspaceDir, int maxChars)
        {
            if (string.IsNullOrEmpty(workspaceDir) || !Directory.Exists(workspaceDir) || maxChars <= 0) return "";
            try
            {
                string gitExe = FindOnPath(new string[] { "git.exe" });
                if (gitExe == null) return "";

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = gitExe;
                psi.Arguments = "-C " + QuoteArg(workspaceDir) + " diff --no-color --unified=2 HEAD";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;

                using (Process proc = Process.Start(psi))
                {
                    if (proc == null) return "";
                    string output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(2000);
                    if (string.IsNullOrEmpty(output)) return "";
                    string clean = output.Trim();
                    if (clean.Length > maxChars)
                    {
                        clean = clean.Substring(0, maxChars) + "\n... [diff 已截断，接手后可在本地运行 git diff 查看完整变更]";
                    }
                    return clean;
                }
            }
            catch { return ""; }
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
