using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace AgentDock
{
    public static class SettingsStore
    {
        private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("AgentDock.DeepSeek.V1");

        private static string GetSettingsPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AgentDock"
            );
            return Path.Combine(dir, "settings.json");
        }

        public static void SetDeepSeekApiKey(AppSettings settings, string plainKey)
        {
            if (settings == null) return;
            string clean = (plainKey ?? "").Trim();
            if (string.IsNullOrEmpty(clean))
            {
                settings.deepseekKeyProtected = "";
                return;
            }
            try
            {
                byte[] raw = Encoding.UTF8.GetBytes(clean);
                byte[] enc = ProtectedData.Protect(raw, DpapiEntropy, DataProtectionScope.CurrentUser);
                settings.deepseekKeyProtected = Convert.ToBase64String(enc);
            }
            catch
            {
                settings.deepseekKeyProtected = "";
            }
        }

        public static string DecryptStoredDeepSeekKey(AppSettings settings)
        {
            if (settings == null || string.IsNullOrEmpty(settings.deepseekKeyProtected)) return "";
            try
            {
                byte[] enc = Convert.FromBase64String(settings.deepseekKeyProtected);
                byte[] dec = ProtectedData.Unprotect(enc, DpapiEntropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(dec).Trim();
            }
            catch
            {
                return "";
            }
        }

        public static string GetEffectiveDeepSeekKey(AppSettings settings, out string modeSummary)
        {
            string stored = DecryptStoredDeepSeekKey(settings);
            if (!string.IsNullOrEmpty(stored))
            {
                string tail = stored.Length >= 4 ? stored.Substring(stored.Length - 4) : "****";
                modeSummary = "已配置 Key (****" + tail + " · DPAPI 本机加密)";
                return stored;
            }

            string envKey = (Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY") ?? "").Trim();
            if (string.IsNullOrEmpty(envKey))
            {
                envKey = (Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY", EnvironmentVariableTarget.User) ?? "").Trim();
            }
            if (!string.IsNullOrEmpty(envKey))
            {
                modeSummary = "已读取系统环境变量 DEEPSEEK_API_KEY";
                return envKey;
            }

            modeSummary = "未配置 Key · 默认网页直达 (chat.deepseek.com)";
            return "";
        }

        public static AppSettings CreateSanitizedCopyForWeb(AppSettings src)
        {
            if (src == null) return new AppSettings();
            AppSettings copy = new AppSettings();
            copy.dockVisible = src.dockVisible;
            copy.dockTopMost = src.dockTopMost;
            copy.dockX = src.dockX;
            copy.dockY = src.dockY;
            copy.workspaceDir = src.workspaceDir;
            copy.uiSkin = src.uiSkin;
            copy.glassOpacity = src.glassOpacity;
            copy.preferDesktopLaunch = src.preferDesktopLaunch;
            copy.ollamaEndpoint = string.IsNullOrEmpty(src.ollamaEndpoint) ? "http://127.0.0.1:11434" : src.ollamaEndpoint;
            copy.deepseekModel = string.IsNullOrEmpty(src.deepseekModel) ? "deepseek-chat" : src.deepseekModel;
            copy.lanRemoteEnabled = src.lanRemoteEnabled;
            // Never expose encrypted blob over HTTP JSON
            copy.deepseekKeyProtected = "";
            copy.budgets5h = new Dictionary<string, long>(src.budgets5h);
            return copy;
        }

        public static AppSettings Load()
        {
            string file = GetSettingsPath();
            AppSettings defaults = new AppSettings();
            try
            {
                if (!File.Exists(file)) return defaults;
                string raw = File.ReadAllText(file, Encoding.UTF8);
                JavaScriptSerializer js = new JavaScriptSerializer();
                AppSettings loaded = js.Deserialize<AppSettings>(raw);
                if (loaded == null) return defaults;
                if (string.IsNullOrEmpty(loaded.workspaceDir) || !Directory.Exists(loaded.workspaceDir))
                {
                    loaded.workspaceDir = defaults.workspaceDir;
                }
                if (string.IsNullOrEmpty(loaded.uiSkin))
                {
                    loaded.uiSkin = defaults.uiSkin;
                }
                if (loaded.glassOpacity < 8 || loaded.glassOpacity > 98)
                {
                    loaded.glassOpacity = defaults.glassOpacity;
                }
                if (string.IsNullOrEmpty(loaded.ollamaEndpoint))
                {
                    loaded.ollamaEndpoint = defaults.ollamaEndpoint;
                }
                if (loaded.deepseekModel != "deepseek-reasoner" && loaded.deepseekModel != "deepseek-chat")
                {
                    loaded.deepseekModel = "deepseek-chat";
                }
                if (loaded.deepseekKeyProtected == null)
                {
                    loaded.deepseekKeyProtected = "";
                }
                if (loaded.budgets5h == null)
                {
                    loaded.budgets5h = defaults.budgets5h;
                }
                else
                {
                    foreach (string k in defaults.budgets5h.Keys)
                    {
                        if (!loaded.budgets5h.ContainsKey(k) || loaded.budgets5h[k] <= 0)
                        {
                            loaded.budgets5h[k] = defaults.budgets5h[k];
                        }
                    }
                }
                return loaded;
            }
            catch
            {
                return defaults;
            }
        }

        public static void Save(AppSettings settings)
        {
            if (settings == null) return;
            try
            {
                string file = GetSettingsPath();
                string dir = Path.GetDirectoryName(file);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                JavaScriptSerializer js = new JavaScriptSerializer();
                File.WriteAllText(file, js.Serialize(settings), Encoding.UTF8);
            }
            catch
            {
            }
        }
    }
}
