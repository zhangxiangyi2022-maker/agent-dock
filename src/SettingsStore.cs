using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AgentDock
{
    public static class SettingsStore
    {
        private static string GetSettingsPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AgentDock"
            );
            return Path.Combine(dir, "settings.json");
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
