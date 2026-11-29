using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace AgentDock
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool selfTest = false;
            bool startMinimized = false;
            bool runMcp = false;
            bool installPlugins = false;
            string renderDockPath = null;
            string renderFlyoutPath = null;
            string renderShowcaseDir = null;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--self-test") selfTest = true;
                else if (args[i] == "--minimized") startMinimized = true;
                else if (args[i] == "--mcp") runMcp = true;
                else if (args[i] == "--install-plugins") installPlugins = true;
                else if (args[i] == "--render-dock-preview" && i + 1 < args.Length)
                {
                    renderDockPath = args[i + 1];
                    i++;
                }
                else if (args[i] == "--render-flyout-preview" && i + 1 < args.Length)
                {
                    renderFlyoutPath = args[i + 1];
                    i++;
                }
                else if (args[i] == "--render-showcase" && i + 1 < args.Length)
                {
                    renderShowcaseDir = args[i + 1];
                    i++;
                }
            }

            if (runMcp)
            {
                return McpServer.Run();
            }

            if (installPlugins)
            {
                string msg;
                bool ok = PluginInstaller.InstallEverywhere(out msg);
                Console.WriteLine(msg);
                return ok ? 0 : 1;
            }

            if (selfTest)
            {
                return SelfTests.RunAll();
            }

            if (!string.IsNullOrEmpty(renderShowcaseDir))
            {
                AppSettings s = SettingsStore.Load();
                DesktopSnapshot snap = TelemetryScanner.CollectSnapshot(s);
                WpfStudioWindow.RenderShowcaseBundle(snap, renderShowcaseDir);
                return 0;
            }

            if (!string.IsNullOrEmpty(renderDockPath) || !string.IsNullOrEmpty(renderFlyoutPath))
            {
                AppSettings s = SettingsStore.Load();
                DesktopSnapshot snap = TelemetryScanner.CollectSnapshot(s);
                WpfDockWindow.RenderPreviewPngs(snap, renderDockPath, renderFlyoutPath);
                return 0;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\AgentDock_SingleInstance_V1", out createdNew))
            {
                EventWaitHandle wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\AgentDock_Wakeup_V1");
                if (!createdNew)
                {
                    wakeEvent.Set();
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                TrayAppContext ctx = new TrayAppContext(startMinimized, wakeEvent);
                Application.Run(ctx);
                return 0;
            }
        }
    }
}
