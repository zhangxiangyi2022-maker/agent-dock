using System;
using System.IO;
using System.Reflection;

namespace AgentDock
{
    public static class ShortcutHelper
    {
        private static string GetDesktopShortcutPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "AgentDock.lnk"
            );
        }

        private static string GetStartupShortcutPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                "AgentDock.lnk"
            );
        }

        public static bool DesktopShortcutExists()
        {
            return File.Exists(GetDesktopShortcutPath());
        }

        public static bool StartupEnabled()
        {
            return File.Exists(GetStartupShortcutPath());
        }

        public static bool CreateDesktopShortcut()
        {
            return CreateShortcut(GetDesktopShortcutPath(), "--dock");
        }

        public static bool SetStartupEnabled(bool enable)
        {
            string link = GetStartupShortcutPath();
            if (!enable)
            {
                try
                {
                    if (File.Exists(link)) File.Delete(link);
                    return true;
                }
                catch
                {
                    return false;
                }
            }
            return CreateShortcut(link, "--minimized");
        }

        private static bool CreateShortcut(string linkPath, string arguments)
        {
            try
            {
                string rootDir = Environment.GetEnvironmentVariable("AGENTDOCK_ROOT");
                string vbsPath = !string.IsNullOrEmpty(rootDir) ? Path.Combine(rootDir, "AgentDock.vbs") : "";
                string targetExe;
                string workDir;
                string scArgs;
                if (!string.IsNullOrEmpty(vbsPath) && File.Exists(vbsPath))
                {
                    targetExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "wscript.exe");
                    workDir = rootDir;
                    scArgs = "\"" + vbsPath + "\" " + arguments;
                }
                else
                {
                    targetExe = Assembly.GetExecutingAssembly().Location;
                    workDir = Path.GetDirectoryName(targetExe);
                    scArgs = arguments;
                }
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return false;
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { linkPath }
                );
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { scArgs });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "AgentDock - Desktop AI Status Bar & Handoff Hub" });
                string icoPath = !string.IsNullOrEmpty(workDir) ? Path.Combine(workDir, "public", "agentdock.ico") : "";
                if (!string.IsNullOrEmpty(icoPath) && File.Exists(icoPath))
                {
                    string localAppDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AgentDock");
                    if (!Directory.Exists(localAppDir)) Directory.CreateDirectory(localAppDir);
                    string safeLocalIco = Path.Combine(localAppDir, "agentdock-liquid-v5.ico");
                    try { File.Copy(icoPath, safeLocalIco, true); icoPath = safeLocalIco; } catch { }
                    scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { icoPath + ",0" });
                }
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
