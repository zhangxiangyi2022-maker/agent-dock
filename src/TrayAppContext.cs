using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace AgentDock
{
    public class TrayAppContext : ApplicationContext
    {
        private class HotkeyMessageWindow : NativeWindow, IDisposable
        {
            private const int WM_HOTKEY = 0x0312;
            private const uint MOD_ALT = 0x0001;
            private const uint MOD_SHIFT = 0x0004;
            private const uint VK_A = 0x41;
            private const int HOTKEY_ID = 0xAD01;

            [DllImport("user32.dll")]
            private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

            [DllImport("user32.dll")]
            private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

            private readonly Action _onPressed;
            private bool _registered;

            public HotkeyMessageWindow(Action onPressed)
            {
                _onPressed = onPressed;
                CreateParams cp = new CreateParams();
                cp.Parent = new IntPtr(-3); // HWND_MESSAGE
                CreateHandle(cp);
                try { _registered = RegisterHotKey(Handle, HOTKEY_ID, MOD_ALT | MOD_SHIFT, VK_A); }
                catch { _registered = false; }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID && _onPressed != null)
                {
                    _onPressed();
                }
                base.WndProc(ref m);
            }

            public void Dispose()
            {
                try
                {
                    if (_registered && Handle != IntPtr.Zero)
                    {
                        UnregisterHotKey(Handle, HOTKEY_ID);
                        _registered = false;
                    }
                    if (Handle != IntPtr.Zero) DestroyHandle();
                }
                catch { }
            }
        }

        private readonly AppSettings _settings;
        private readonly WpfDockWindow _dockWindow;
        private WpfStudioWindow _studioWindow;
        private readonly LocalWebServer _webServer;
        private readonly NotifyIcon _trayIcon;
        private readonly Icon _programIcon;
        private readonly HotkeyMessageWindow _hotkeyWindow;
        private readonly System.Windows.Forms.Timer _refreshTimer;
        private readonly EventWaitHandle _wakeEvent;
        private readonly ToolStripMenuItem _toggleDockItem;
        private readonly ToolStripMenuItem _startupItem;
        private volatile bool _exiting;
        private bool _shownHideBalloon;
        private int _refreshInFlight;

        public TrayAppContext(bool startMinimized, EventWaitHandle wakeEvent)
        {
            _wakeEvent = wakeEvent;
            _settings = SettingsStore.Load();
            _programIcon = CreateAppIcon();

            // Double-click desktop launch opens the sleek expanded Bento Control Center right under the Dynamic Island
            _dockWindow = new WpfDockWindow(_settings, !startMinimized);
            _dockWindow.OpenDashboardRequested += OpenDashboard;
            _dockWindow.QuickHandoffCopyRequested += delegate
            {
                QuickHandoffCopy(_dockWindow.CurrentSelectedSessionId);
            };
            _dockWindow.QuickLaunchTargetRequested += delegate(string targetEngine, string sessionId)
            {
                QuickLaunchTarget(targetEngine, sessionId);
            };
            _dockWindow.HideRequested += delegate
            {
                _settings.dockVisible = false;
                SettingsStore.Save(_settings);
                SyncDockVisibility();
                if (!_shownHideBalloon)
                {
                    _shownHideBalloon = true;
                    _trayIcon.ShowBalloonTip(2500, "AgentDock 已收起到系统托盘", "双击右下角托盘图标可随时呼出桌面灵动岛。", ToolTipIcon.Info);
                }
            };
            _dockWindow.PositionSaved += delegate(int x, int y)
            {
                _settings.dockX = x;
                _settings.dockY = y;
                SettingsStore.Save(_settings);
            };

            _webServer = new LocalWebServer(
                _settings,
                delegate(Action act)
                {
                    _dockWindow.Dispatcher.Invoke(act);
                },
                delegate
                {
                    _dockWindow.Dispatcher.BeginInvoke((Action)SyncDockVisibility);
                },
                delegate
                {
                    _dockWindow.Dispatcher.BeginInvoke((Action)delegate
                    {
                        DesktopSnapshot latest = _webServer.GetOrCollectSnapshot();
                        _dockWindow.UpdateSnapshot(latest);
                        if (_studioWindow != null) _studioWindow.UpdateSnapshot(latest);
                        UpdateTrayMenus();
                    });
                }
            );

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("展开桌面灵动岛控制中心 (Alt+Shift+A)", null, delegate
            {
                _settings.dockVisible = true;
                SettingsStore.Save(_settings);
                _dockWindow.SetExpanded(true);
                SyncDockVisibility();
            });
            _hotkeyWindow = new HotkeyMessageWindow(delegate
            {
                if (_exiting) return;
                try
                {
                    _dockWindow.Dispatcher.BeginInvoke((Action)ToggleGlobalSummon);
                }
                catch { }
            });
            menu.Items.Add("打开透明桌面主界面 (Native Crystal)", null, delegate { OpenDashboard(); });
            menu.Items.Add("在浏览器打开 Web 版", null, delegate { OpenBrowserWebDashboard(); });
            _toggleDockItem = new ToolStripMenuItem("显示桌面悬浮灵动岛", null, delegate
            {
                _settings.dockVisible = !_settings.dockVisible;
                SettingsStore.Save(_settings);
                SyncDockVisibility();
            });
            menu.Items.Add(_toggleDockItem);
            menu.Items.Add("一键脱敏复制最近会话简报", null, delegate { QuickHandoffCopy(""); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("创建桌面快捷方式", null, delegate
            {
                bool ok = ShortcutHelper.CreateDesktopShortcut();
                _trayIcon.ShowBalloonTip(2000, "AgentDock", ok ? "已更新桌面快捷方式。" : "创建快捷方式失败。", ToolTipIcon.Info);
            });
            _startupItem = new ToolStripMenuItem("开机自动启动 (静默灵动岛)", null, delegate
            {
                ShortcutHelper.SetStartupEnabled(!ShortcutHelper.StartupEnabled());
                UpdateTrayMenus();
            });
            menu.Items.Add(_startupItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出 AgentDock", null, delegate { ExitApplication(); });

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _programIcon;
            _trayIcon.Text = "AgentDock — 桌面多 AI 灵动岛与互通中枢";
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate
            {
                _settings.dockVisible = true;
                SettingsStore.Save(_settings);
                _dockWindow.SetExpanded(true);
                SyncDockVisibility();
            };

            RefreshSnapshotAsync();

            _refreshTimer = new System.Windows.Forms.Timer();
            _refreshTimer.Interval = 6000;
            _refreshTimer.Tick += delegate { RefreshSnapshotAsync(); };
            _refreshTimer.Start();

            if (!startMinimized)
            {
                _settings.dockVisible = true;
            }
            SyncDockVisibility();
            StartWakeListener();
        }

        private void StartWakeListener()
        {
            if (_wakeEvent == null) return;
            Thread t = new Thread(new ThreadStart(delegate
            {
                while (!_exiting)
                {
                    if (_wakeEvent.WaitOne(500))
                    {
                        if (_exiting) break;
                        try
                        {
                            _dockWindow.Dispatcher.BeginInvoke((Action)delegate
                            {
                                _settings.dockVisible = true;
                                SettingsStore.Save(_settings);
                                _dockWindow.SetExpanded(true);
                                SyncDockVisibility();
                            });
                        }
                        catch
                        {
                        }
                    }
                }
            }));
            t.IsBackground = true;
            t.Start();
        }

        private void RefreshSnapshotAsync()
        {
            if (Interlocked.CompareExchange(ref _refreshInFlight, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    DesktopSnapshot snap = TelemetryScanner.CollectSnapshot(_settings);
                    _webServer.SetLatestSnapshot(snap);
                    if (!_exiting)
                    {
                        _dockWindow.Dispatcher.BeginInvoke((Action)delegate
                        {
                            _dockWindow.UpdateSnapshot(snap);
                            if (_studioWindow != null) _studioWindow.UpdateSnapshot(snap);
                            UpdateTrayMenus();
                        });
                    }
                }
                catch
                {
                }
                finally
                {
                    Interlocked.Exchange(ref _refreshInFlight, 0);
                }
            });
        }

        private void SyncDockVisibility()
        {
            if (_settings.dockVisible)
            {
                if (!_dockWindow.IsVisible) _dockWindow.Show();
                _dockWindow.Topmost = _settings.dockTopMost;
                _dockWindow.Activate();
            }
            else
            {
                if (_dockWindow.IsVisible) _dockWindow.Hide();
            }
            UpdateTrayMenus();
        }

        private void UpdateTrayMenus()
        {
            _toggleDockItem.Checked = _settings.dockVisible;
            _startupItem.Checked = ShortcutHelper.StartupEnabled();
        }

        private void QuickHandoffCopy(string sessionId)
        {
            try
            {
                DesktopSnapshot snap = _webServer.GetOrCollectSnapshot();
                RedactionResult rr = TelemetryScanner.BuildHandoffBrief(snap, sessionId ?? "", true, "");
                Clipboard.SetText(rr.text);
                string tip = rr.count > 0
                    ? string.Format("已自动脱敏 {0} 处敏感信息并复制到剪贴板。", rr.count)
                    : "已复制跨工具交接简报到剪贴板，可直接粘贴继续对话。";
                _trayIcon.ShowBalloonTip(2200, "交接简报已复制", tip, ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                _trayIcon.ShowBalloonTip(2200, "AgentDock 提示", "复制失败: " + ex.Message, ToolTipIcon.Warning);
            }
        }

        private void QuickLaunchTarget(string targetEngine, string sessionId)
        {
            try
            {
                DesktopSnapshot snap = _webServer.GetOrCollectSnapshot();
                RedactionResult rr = TelemetryScanner.BuildHandoffBrief(snap, sessionId ?? "", true, "");
                string msg;
                bool ok = CliResolver.LaunchInteractiveHandoffWithSettings(targetEngine, _settings.workspaceDir, rr.text, _settings, out msg);
                _trayIcon.ShowBalloonTip(2400, ok ? "跨端接手已就绪" : "启动提示", msg, ok ? ToolTipIcon.Info : ToolTipIcon.Warning);
            }
            catch (Exception ex)
            {
                _trayIcon.ShowBalloonTip(2400, "启动失败", ex.Message, ToolTipIcon.Warning);
            }
        }

        public void OpenDashboard()
        {
            try
            {
                if (_studioWindow == null)
                {
                    _studioWindow = new WpfStudioWindow(_settings);
                    _studioWindow.RefreshRequested += RefreshSnapshotAsync;
                    _studioWindow.OpenWebRequested += OpenBrowserWebDashboard;
                    _studioWindow.LanGatewayCallback = delegate(bool? toggle)
                    {
                        if (toggle.HasValue)
                        {
                            _settings.lanRemoteEnabled = toggle.Value;
                            SettingsStore.Save(_settings);
                            _webServer.SyncLanGateway(toggle.Value);
                        }
                        return _webServer.BuildLanStatusPayload();
                    };
                    _studioWindow.SettingsChanged += delegate
                    {
                        DesktopSnapshot latest = _webServer.GetOrCollectSnapshot();
                        latest.settings = _settings;
                        _dockWindow.UpdateSnapshot(latest);
                        SyncDockVisibility();
                    };
                }
                _studioWindow.UpdateSnapshot(_webServer.GetOrCollectSnapshot());
                if (!_studioWindow.IsVisible) _studioWindow.Show();
                if (_studioWindow.WindowState == System.Windows.WindowState.Minimized)
                {
                    _studioWindow.WindowState = System.Windows.WindowState.Normal;
                }
                _studioWindow.Activate();
            }
            catch
            {
                OpenBrowserWebDashboard();
            }
        }

        public void OpenBrowserWebDashboard()
        {
            string url = string.Format("http://127.0.0.1:{0}/#token={1}", _webServer.Port, Uri.EscapeDataString(_webServer.Token));
            string browser = CliResolver.ExtractEdgeOrChromePath();
            try
            {
                if (!string.IsNullOrEmpty(browser))
                {
                    string profileDir = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "AgentDock",
                        "app-profile"
                    );
                    if (!System.IO.Directory.Exists(profileDir)) System.IO.Directory.CreateDirectory(profileDir);

                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = browser;
                    psi.Arguments = "--user-data-dir=" + CliResolver.QuoteArg(profileDir)
                        + " --no-first-run --no-default-browser-check --window-size=1220,840 --app="
                        + CliResolver.QuoteArg(url);
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                    return;
                }
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch
            {
            }
        }

        private static Icon CreateAppIcon()
        {
            try
            {
                string pubDir = Environment.GetEnvironmentVariable("AGENTDOCK_PUBLIC_DIR");
                if (string.IsNullOrEmpty(pubDir))
                {
                    string root = Environment.GetEnvironmentVariable("AGENTDOCK_ROOT");
                    if (!string.IsNullOrEmpty(root)) pubDir = System.IO.Path.Combine(root, "public");
                }
                if (!string.IsNullOrEmpty(pubDir))
                {
                    string icoPath = System.IO.Path.Combine(pubDir, "agentdock.ico");
                    if (System.IO.File.Exists(icoPath))
                    {
                        return new Icon(icoPath, 32, 32);
                    }
                }
            }
            catch
            {
            }

            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), Color.FromArgb(37, 99, 235), Color.FromArgb(6, 182, 212), 45f))
                {
                    g.FillEllipse(bg, 1, 1, 30, 30);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        private void ToggleGlobalSummon()
        {
            if (!_settings.dockVisible || !_dockWindow.IsVisible || !_dockWindow.IsExpanded)
            {
                _settings.dockVisible = true;
                SettingsStore.Save(_settings);
                _dockWindow.SetExpanded(true);
                SyncDockVisibility();
            }
            else
            {
                _dockWindow.SetExpanded(false);
            }
        }

        private void ExitApplication()
        {
            _exiting = true;
            try { _refreshTimer.Stop(); } catch { }
            try { if (_hotkeyWindow != null) _hotkeyWindow.Dispose(); } catch { }
            try { _trayIcon.Visible = false; _trayIcon.Dispose(); } catch { }
            try { if (_studioWindow != null) _studioWindow.Hide(); } catch { }
            try { _dockWindow.Close(); } catch { }
            try { _webServer.Dispose(); } catch { }
            ExitThread();
        }
    }
}
