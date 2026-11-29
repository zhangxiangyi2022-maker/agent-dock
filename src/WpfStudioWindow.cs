using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace AgentDock
{
    public class WpfStudioWindow : Window
    {
        private class TrackedControl
        {
            public Border Box;
            public RadialGradientBrush RimBrush;
            public ScaleTransform ScaleTf;
            public bool IsPressed;
            public double CurScale = 1.0;
            public double VelScale;
        }

        private static readonly FontFamily SansFont = new FontFamily("Segoe UI Variable Display, SF Pro Display, Segoe UI, PingFang SC, Microsoft YaHei UI");
        private static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, SF Mono, Consolas");
        private static readonly long[] BudgetTiers = new long[] { 300000L, 800000L, 1500000L, 3000000L };
        private static readonly string[] BudgetLabels = new string[] { "300K", "800K", "1.5M", "3.0M" };

        private readonly AppSettings _settings;
        private DesktopSnapshot _snapshot;
        private string _view = "handoff"; // handoff | engines | settings
        private string _engineFilter = "";
        private string _selectedSessionId = "";
        private string _targetEngine = "claude";
        private bool _includeGit = true;
        private string _handoffDepth = "standard"; // standard | deep
        private bool _showFullBriefPreview;
        private string _userGoal = "";

        private string _distilledBriefSessionId = "";
        private string _distilledBriefText = "";
        private bool _summarizing;

        private string _compareLeft = "claude";
        private string _compareRight = "codex";
        private string _comparePrompt = "";
        private bool _comparing;
        private DualCompareResult _compareResult;
        private SyncReport _syncCache;
        private Dictionary<string, object> _lanCache;

        private readonly Border _shellRoot;
        private readonly RadialGradientBrush _shellRimBrush;
        private readonly RadialGradientBrush _shellGlareBrush;
        private readonly StackPanel _sidebarNavHost;
        private readonly StackPanel _sidebarEnginesHost;
        private readonly TextBlock _sidebarFootBranch;
        private readonly TextBlock _topTitleTb;
        private readonly TextBlock _topHintTb;
        private readonly TextBlock _mcpStatusTb;
        private readonly Button _mcpStatusBtn;
        private readonly StackPanel _claritySegHost;
        private readonly Border _bodyHost;
        private readonly TextBlock _toastBanner;
        private readonly List<TrackedControl> _trackedControls = new List<TrackedControl>();
        private ImageSource _iconSource;

        private Point _smoothCursor = new Point(420, 180);
        private double _cursorVx;
        private double _cursorVy;
        private bool _renderingHooked;

        public event Action RefreshRequested;
        public event Action SettingsChanged;
        public event Action OpenWebRequested;
        public Func<bool?, Dictionary<string, object>> LanGatewayCallback;

        public WpfStudioWindow(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();
            Title = "AgentDock — Native Crystal Hub";
            DwmGlassHelper.ConfigureCrystalWindow(this, true);
            Width = 1140;
            Height = 685;
            MinWidth = 940;
            MinHeight = 540;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = SansFont;
            _iconSource = LoadAppIconSource();
            if (_iconSource != null) Icon = _iconSource;

            _shellRimBrush = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(360, 20),
                GradientOrigin = new Point(360, 20),
                RadiusX = 320,
                RadiusY = 320
            };
            _shellRimBrush.GradientStops.Add(new GradientStop(Color.FromArgb(235, 255, 255, 255), 0.0));
            _shellRimBrush.GradientStops.Add(new GradientStop(Color.FromArgb(115, 186, 230, 253), 0.28));
            _shellRimBrush.GradientStops.Add(new GradientStop(Color.FromArgb(38, 255, 255, 255), 1.0));

            _shellGlareBrush = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(360, 120),
                GradientOrigin = new Point(360, 120),
                RadiusX = 280,
                RadiusY = 220
            };
            _shellGlareBrush.GradientStops.Add(new GradientStop(Color.FromArgb(26, 255, 255, 255), 0.0));
            _shellGlareBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));

            Grid rootLayers = new Grid();
            rootLayers.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = _shellGlareBrush,
                IsHitTestVisible = false
            });

            // cc-switch Clean 2-Column Layout floating directly over DWM Blurred Desktop!
            Grid twoCol = new Grid();
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(216) });
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border sidebar = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(30, 0, 0, 0)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(34, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(12, 14, 12, 12)
            };

            DockPanel sbDock = new DockPanel { LastChildFill = false };

            DockPanel brandRow = new DockPanel { Margin = new Thickness(6, 2, 4, 14), Background = Brushes.Transparent };
            brandRow.MouseLeftButtonDown += OnDragRegionMouseDown;
            StackPanel brandLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (_iconSource != null)
            {
                Image logo = new Image { Source = _iconSource, Width = 24, Height = 22, Margin = new Thickness(0, 0, 8, 0), Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
                brandLeft.Children.Add(logo);
            }
            brandLeft.Children.Add(new TextBlock
            {
                Text = "AgentDock",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(brandLeft, Dock.Left);

            Border verTag = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 1.5, 6, 1.5),
                Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                BorderThickness = new Thickness(0.8),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "v1.4", FontFamily = MonoFont, FontSize = 10, Foreground = new SolidColorBrush(Color.FromArgb(210, 228, 228, 231)) }
            };
            DockPanel.SetDock(verTag, Dock.Right);
            brandRow.Children.Add(verTag);
            brandRow.Children.Add(brandLeft);
            DockPanel.SetDock(brandRow, Dock.Top);
            sbDock.Children.Add(brandRow);

            _sidebarNavHost = new StackPanel { Orientation = Orientation.Vertical };
            DockPanel.SetDock(_sidebarNavHost, Dock.Top);
            sbDock.Children.Add(_sidebarNavHost);

            TextBlock engSecTitle = new TextBlock
            {
                Text = "本地引擎 (点击筛选)",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(165, 212, 212, 216)),
                Margin = new Thickness(8, 14, 4, 6)
            };
            DockPanel.SetDock(engSecTitle, Dock.Top);
            sbDock.Children.Add(engSecTitle);

            _sidebarEnginesHost = new StackPanel { Orientation = Orientation.Vertical };
            DockPanel.SetDock(_sidebarEnginesHost, Dock.Top);
            sbDock.Children.Add(_sidebarEnginesHost);

            Border sbFoot = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(8, 10, 4, 2)
            };
            StackPanel sbFootStack = new StackPanel();
            _sidebarFootBranch = new TextBlock
            {
                Text = "本地工作区就绪",
                FontFamily = MonoFont,
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromArgb(210, 228, 228, 231)),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            sbFootStack.Children.Add(_sidebarFootBranch);
            sbFootStack.Children.Add(new TextBlock
            {
                Text = "Desktop 优先 · 离线自动脱敏",
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromArgb(155, 212, 212, 216)),
                Margin = new Thickness(0, 2, 0, 0)
            });
            sbFoot.Child = sbFootStack;
            DockPanel.SetDock(sbFoot, Dock.Bottom);
            sbDock.Children.Add(sbFoot);

            sidebar.Child = sbDock;
            Grid.SetColumn(sidebar, 0);
            twoCol.Children.Add(sidebar);

            DockPanel rightArea = new DockPanel { LastChildFill = true };

            Border topBar = new Border
            {
                Height = 52,
                Padding = new Thickness(20, 0, 14, 0),
                BorderBrush = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Background = Brushes.Transparent
            };
            topBar.MouseLeftButtonDown += OnDragRegionMouseDown;

            DockPanel topRow = new DockPanel();
            StackPanel topLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _topTitleTb = new TextBlock
            {
                Text = "跨端无损接力",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 12, 0)
            };
            _topHintTb = new TextBlock
            {
                Text = "",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(195, 228, 228, 231)),
                VerticalAlignment = VerticalAlignment.Center
            };
            topLeft.Children.Add(_topTitleTb);
            topLeft.Children.Add(_topHintTb);
            DockPanel.SetDock(topLeft, Dock.Left);

            StackPanel topRight = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _mcpStatusTb = new TextBlock { Text = "MCP 0/4", FontFamily = MonoFont, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(186, 230, 253)) };
            _mcpStatusBtn = MakePillElementButton(_mcpStatusTb, new Thickness(8, 3.5, 8, 3.5), false, false);
            _mcpStatusBtn.Margin = new Thickness(0, 0, 10, 0);
            _mcpStatusBtn.ToolTip = "跨端 /agentdock MCP 服务状态 · 点击前往一键配置 (全局呼出快捷键 Alt+Shift+A)";
            _mcpStatusBtn.Click += delegate
            {
                _view = "settings";
                RebuildAll();
            };
            topRight.Children.Add(_mcpStatusBtn);

            topRight.Children.Add(new TextBlock
            {
                Text = "通透:",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromArgb(180, 212, 212, 216)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });

            _claritySegHost = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 0) };
            topRight.Children.Add(_claritySegHost);

            Button syncBtn = MakePillButton("同步", new Thickness(10, 5, 10, 5), true);
            syncBtn.Margin = new Thickness(0, 0, 8, 0);
            syncBtn.Click += delegate
            {
                if (RefreshRequested != null) RefreshRequested();
                ShowToast("已同步最新用量与会话现场");
            };
            topRight.Children.Add(syncBtn);

            Button minBtn = MakePillButton("—", new Thickness(9, 4, 9, 4), false);
            minBtn.Margin = new Thickness(0, 0, 4, 0);
            minBtn.Click += delegate { WindowState = WindowState.Minimized; };
            topRight.Children.Add(minBtn);

            Button closeBtn = MakePillButton("✕", new Thickness(9, 4, 9, 4), false);
            closeBtn.Click += delegate { Hide(); };
            topRight.Children.Add(closeBtn);

            DockPanel.SetDock(topRight, Dock.Right);
            topRow.Children.Add(topRight);
            topRow.Children.Add(topLeft);
            topBar.Child = topRow;
            DockPanel.SetDock(topBar, Dock.Top);
            rightArea.Children.Add(topBar);

            _bodyHost = new Border { Background = Brushes.Transparent };
            rightArea.Children.Add(_bodyHost);

            Grid.SetColumn(rightArea, 1);
            twoCol.Children.Add(rightArea);
            rootLayers.Children.Add(twoCol);

            _toastBanner = new TextBlock
            {
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            Border toastWrap = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(0, 0, 20, 18),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = new SolidColorBrush(Color.FromArgb(228, 20, 22, 28)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(68, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = _toastBanner
            };
            rootLayers.Children.Add(toastWrap);

            _shellRoot = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Child = rootLayers
            };
            Content = _shellRoot;

            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                e.Cancel = true;
                Hide();
            };

            Loaded += delegate { SyncRenderLoop(); };
            Unloaded += delegate { HookRenderLoop(false); };
            IsVisibleChanged += delegate { SyncRenderLoop(); };

            ApplyShellMaterial();
        }

        private bool IsLiquidMode
        {
            get { return _settings.uiSkin != "minimal"; }
        }

        private void ApplyShellMaterial()
        {
            int pct = Math.Max(8, Math.Min(98, _settings.glassOpacity > 0 ? _settings.glassOpacity : 26));
            byte alpha = (byte)Math.Max(18, Math.Min(248, (int)Math.Round(pct * 2.55)));
            _shellRoot.Background = new SolidColorBrush(Color.FromArgb(alpha, 12, 16, 24));
            _shellRoot.BorderBrush = IsLiquidMode
                ? (Brush)_shellRimBrush
                : (Brush)new SolidColorBrush(Color.FromArgb(52, 255, 255, 255));
            _shellGlareBrush.Opacity = IsLiquidMode ? 0.85 : 0.0;
        }

        private void SyncRenderLoop()
        {
            HookRenderLoop(IsVisible && IsLiquidMode);
        }

        private void HookRenderLoop(bool attach)
        {
            if (attach && !_renderingHooked)
            {
                CompositionTarget.Rendering += OnFrameRender;
                _renderingHooked = true;
            }
            else if (!attach && _renderingHooked)
            {
                CompositionTarget.Rendering -= OnFrameRender;
                _renderingHooked = false;
            }
        }

        private void OnFrameRender(object sender, EventArgs e)
        {
            if (!IsVisible || !IsLiquidMode) return;
            try
            {
                System.Drawing.Point sp = System.Windows.Forms.Control.MousePosition;
                Point winPt = PointFromScreen(new Point(sp.X, sp.Y));
                StepPhysics(winPt);
            }
            catch { }
        }

        public void StepPhysics(Point winPt)
        {
            _cursorVx = (_cursorVx + (winPt.X - _smoothCursor.X) * 0.25) * 0.70;
            _cursorVy = (_cursorVy + (winPt.Y - _smoothCursor.Y) * 0.25) * 0.70;
            _smoothCursor.X += _cursorVx;
            _smoothCursor.Y += _cursorVy;

            _shellRimBrush.Center = _smoothCursor;
            _shellRimBrush.GradientOrigin = _smoothCursor;
            _shellGlareBrush.Center = _smoothCursor;
            _shellGlareBrush.GradientOrigin = _smoothCursor;

            for (int i = 0; i < _trackedControls.Count; i++)
            {
                TrackedControl tc = _trackedControls[i];
                if (tc.Box == null || !tc.Box.IsVisible) continue;
                try
                {
                    Point lp = TranslatePoint(_smoothCursor, tc.Box);
                    tc.RimBrush.Center = lp;
                    tc.RimBrush.GradientOrigin = lp;
                }
                catch { }

                double targetS = tc.IsPressed ? 0.935 : 1.0;
                tc.VelScale = (tc.VelScale + (targetS - tc.CurScale) * 0.32) * 0.62;
                tc.CurScale += tc.VelScale;
                tc.ScaleTf.ScaleX = tc.CurScale;
                tc.ScaleTf.ScaleY = tc.CurScale;
            }
        }

        private void OnDragRegionMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                e.Handled = true;
                return;
            }
            try { DragMove(); }
            catch { }
        }

        private void ShowToast(string msg)
        {
            Border wrap = _toastBanner.Parent as Border;
            if (wrap == null) return;
            _toastBanner.Text = msg;
            wrap.Visibility = Visibility.Visible;
            System.Windows.Threading.DispatcherTimer dt = new System.Windows.Threading.DispatcherTimer();
            dt.Interval = TimeSpan.FromMilliseconds(2800);
            dt.Tick += delegate
            {
                dt.Stop();
                wrap.Visibility = Visibility.Collapsed;
            };
            dt.Start();
        }

        private Button MakePillButton(string text, Thickness pad, bool primary)
        {
            return MakePillElementButton(
                new TextBlock
                {
                    Text = text,
                    FontSize = 11.5,
                    FontWeight = primary ? FontWeights.SemiBold : FontWeights.Medium,
                    Foreground = Brushes.White
                },
                pad,
                primary,
                false
            );
        }

        private Button MakePillElementButton(UIElement content, Thickness pad, bool primary, bool subtleActive)
        {
            RadialGradientBrush rim = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(30, 10),
                GradientOrigin = new Point(30, 10),
                RadiusX = 90,
                RadiusY = 90
            };
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(230, 255, 255, 255), 0.0));
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(46, 255, 255, 255), 1.0));

            ScaleTransform st = new ScaleTransform(1.0, 1.0);
            Color bg = primary
                ? Color.FromArgb(220, 37, 99, 235)
                : (subtleActive ? Color.FromArgb(62, 255, 255, 255) : Color.FromArgb(26, 255, 255, 255));

            Border box = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = pad,
                Background = new SolidColorBrush(bg),
                BorderBrush = IsLiquidMode ? (Brush)rim : (Brush)new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)),
                BorderThickness = new Thickness(0.9),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = st,
                Child = content
            };

            TrackedControl tc = new TrackedControl { Box = box, RimBrush = rim, ScaleTf = st };
            _trackedControls.Add(tc);

            Button btn = new Button
            {
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Padding = new Thickness(0)
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            tpl.VisualTree = cp;
            btn.Template = tpl;
            btn.Content = box;

            btn.PreviewMouseLeftButtonDown += delegate
            {
                tc.IsPressed = true;
                if (!IsLiquidMode) { st.ScaleX = 0.96; st.ScaleY = 0.96; }
            };
            btn.PreviewMouseLeftButtonUp += delegate
            {
                tc.IsPressed = false;
                tc.VelScale += 0.065;
                if (!IsLiquidMode) { st.ScaleX = 1.0; st.ScaleY = 1.0; }
            };
            btn.MouseLeave += delegate
            {
                tc.IsPressed = false;
                if (!IsLiquidMode) { st.ScaleX = 1.0; st.ScaleY = 1.0; }
            };

            return btn;
        }

        private static string FormatTokens(long n)
        {
            if (n <= 0) return "0";
            if (n >= 1000000000L) return string.Format("{0:0.00}B", n / 1000000000.0);
            if (n >= 1000000L) return string.Format("{0:0.00}M", n / 1000000.0);
            if (n >= 1000L) return string.Format("{0:0.0}K", n / 1000.0);
            return n.ToString();
        }

        private static string FormatRelTime(long unixMs)
        {
            if (unixMs <= 0) return "";
            long nowMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
            long sec = Math.Max(0L, (nowMs - unixMs) / 1000L);
            if (sec < 60) return "刚刚";
            if (sec < 3600) return string.Format("{0} 分钟前", sec / 60);
            if (sec < 86400) return string.Format("{0} 小时前", sec / 3600);
            return string.Format("{0} 天前", sec / 86400);
        }

        private static ImageSource LoadAppIconSource()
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
                    string p = System.IO.Path.Combine(pubDir, "icon.png");
                    if (System.IO.File.Exists(p))
                    {
                        byte[] bytes = System.IO.File.ReadAllBytes(p);
                        BitmapImage bi = new BitmapImage();
                        using (System.IO.MemoryStream ms = new System.IO.MemoryStream(bytes))
                        {
                            bi.BeginInit();
                            bi.CacheOption = BitmapCacheOption.OnLoad;
                            bi.StreamSource = ms;
                            bi.EndInit();
                            bi.Freeze();
                        }
                        return bi;
                    }
                }
            }
            catch { }
            return null;
        }

        public void UpdateSnapshot(DesktopSnapshot snap)
        {
            _snapshot = snap;
            if (snap != null && snap.sessions != null && snap.sessions.Count > 0 && string.IsNullOrEmpty(_selectedSessionId))
            {
                _selectedSessionId = snap.sessions[0].id;
                string srcEng = snap.sessions[0].engine;
                for (int i = 0; i < snap.engines.Count; i++)
                {
                    if (snap.engines[i].available && snap.engines[i].id != srcEng)
                    {
                        _targetEngine = snap.engines[i].id;
                        break;
                    }
                }
            }
            ApplyShellMaterial();
            SyncRenderLoop();
            RebuildAll();
        }

        private void SetClarity(int pct)
        {
            _settings.glassOpacity = pct;
            SettingsStore.Save(_settings);
            ApplyShellMaterial();
            RebuildAll();
            if (SettingsChanged != null) SettingsChanged();
        }

        private void RebuildAll()
        {
            if (_trackedControls.Count > 3)
            {
                _trackedControls.RemoveRange(3, _trackedControls.Count - 3);
            }

            DesktopSnapshot snap = _snapshot ?? new DesktopSnapshot();
            List<EngineTelemetry> engines = snap.engines ?? new List<EngineTelemetry>();
            List<SessionSummary> sessions = snap.sessions ?? new List<SessionSummary>();
            UsageLedger ledger = snap.ledger ?? new UsageLedger();

            // 1. Clarity Switcher in Top Bar
            _claritySegHost.Children.Clear();
            int[] presets = new int[] { 12, 26, 52, 92 };
            string[] presetNames = new string[] { "极透", "冰晶", "柔雾", "实底" };
            int curOp = _settings.glassOpacity > 0 ? _settings.glassOpacity : 26;
            for (int i = 0; i < presets.Length; i++)
            {
                int val = presets[i];
                bool active = Math.Abs(curOp - val) <= 8;
                Button b = MakePillElementButton(
                    new TextBlock
                    {
                        Text = presetNames[i],
                        FontSize = 11,
                        FontWeight = active ? FontWeights.Bold : FontWeights.Medium,
                        Foreground = Brushes.White
                    },
                    new Thickness(8, 4, 8, 4),
                    false,
                    active
                );
                b.Margin = new Thickness(0, 0, 3, 0);
                b.Click += delegate { SetClarity(val); };
                _claritySegHost.Children.Add(b);
            }

            // 2. Sidebar Navigation (Clean 5 Views)
            _sidebarNavHost.Children.Clear();
            AddSidebarNavItem("跨端接力", "handoff", sessions.Count.ToString());
            AddSidebarNavItem("双模对比 PK", "compare", "");
            AddSidebarNavItem("同步与手机", "collab", "");
            int runCnt = 0;
            int warnCnt = 0;
            EngineTelemetry idleBest = null;
            for (int i = 0; i < engines.Count; i++)
            {
                if (engines[i].isRunning) runCnt++;
                if (engines[i].quotaPercent >= 85) warnCnt++;
                if (engines[i].available && (idleBest == null || engines[i].quotaPercent < idleBest.quotaPercent))
                {
                    idleBest = engines[i];
                }
            }
            string ledgerBadge = ledger.allTimeGrossTokens > 0 ? FormatTokens(ledger.allTimeGrossTokens) : string.Format("{0}/{1}", runCnt, engines.Count);
            AddSidebarNavItem("用量与账单", "engines", ledgerBadge);
            AddSidebarNavItem("偏好设置", "settings", "");

            // 3. Sidebar Compact Engine Filter Rows
            _sidebarEnginesHost.Children.Clear();
            for (int i = 0; i < engines.Count; i++)
            {
                EngineTelemetry eng = engines[i];
                string eid = eng.id;
                bool isFiltered = _view == "handoff" && _engineFilter == eid;

                Border rowBox = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(0, 0, 0, 2),
                    Background = new SolidColorBrush(isFiltered ? Color.FromArgb(48, 59, 130, 246) : Colors.Transparent),
                    Cursor = Cursors.Hand
                };
                rowBox.MouseLeftButtonUp += delegate
                {
                    _view = "handoff";
                    _engineFilter = (_engineFilter == eid) ? "" : eid;
                    RebuildAll();
                };

                StackPanel sp = new StackPanel();
                DockPanel top = new DockPanel();
                StackPanel nl = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                nl.Children.Add(new Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Margin = new Thickness(0, 0, 6, 0),
                    Fill = new SolidColorBrush(!eng.available
                        ? Color.FromArgb(100, 161, 161, 170)
                        : (eng.quotaPercent >= 85 ? Color.FromRgb(251, 191, 36)
                            : (eng.isRunning ? Color.FromRgb(52, 211, 153) : Color.FromArgb(150, 212, 212, 216))))
                });
                nl.Children.Add(new TextBlock
                {
                    Text = eng.shortName ?? eng.name,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White
                });
                DockPanel.SetDock(nl, Dock.Left);

                TextBlock pctTb = new TextBlock
                {
                    Text = !eng.available ? "--" : string.Format("{0}%", eng.quotaPercent),
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromArgb(200, 228, 228, 231)),
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                DockPanel.SetDock(pctTb, Dock.Right);
                top.Children.Add(pctTb);
                top.Children.Add(nl);
                sp.Children.Add(top);

                Grid bar = new Grid { Height = 3, Margin = new Thickness(0, 5, 0, 0) };
                bar.Children.Add(new Border { CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)) });
                int pct = Math.Min(100, Math.Max(0, eng.quotaPercent));
                if (eng.available && pct > 0)
                {
                    bar.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(1.5),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = 172.0 * (pct / 100.0),
                        Background = new SolidColorBrush(pct >= 85 ? Color.FromRgb(251, 191, 36) : Color.FromRgb(96, 165, 250))
                    });
                }
                sp.Children.Add(bar);
                rowBox.Child = sp;
                _sidebarEnginesHost.Children.Add(rowBox);
            }

            _sidebarFootBranch.Text = !string.IsNullOrEmpty(snap.gitBranch)
                ? "⎇ " + snap.gitBranch
                : (snap.workspaceDir ?? "本地工作区");

            // 4. Header Title & Hint
            if (_view == "engines") _topTitleTb.Text = "Token 战报与 5h 监控";
            else if (_view == "compare") _topTitleTb.Text = "双模型并发对照 (PK)";
            else if (_view == "collab") _topTitleTb.Text = "AgentSync 同步 · 手机扫码控制";
            else if (_view == "settings") _topTitleTb.Text = "偏好设置";
            else _topTitleTb.Text = "跨端无损接力";

            if (warnCnt > 0 && idleBest != null)
            {
                _topHintTb.Text = string.Format("{0} 个引擎接近上限 · 推荐切流至 {1} ({2}%)", warnCnt, idleBest.shortName, idleBest.quotaPercent);
            }
            else if (ledger.allTimeGrossTokens > 0)
            {
                _topHintTb.Text = string.Format("今日 {0} · 历史累计 {1} Token", FormatTokens(ledger.todayGrossTokens), FormatTokens(ledger.allTimeGrossTokens));
            }
            else
            {
                _topHintTb.Text = string.Format("{0} 个本地引擎活跃", runCnt);
            }

            PluginInstallStatus headerPStat = (snap != null && snap.pluginStatus != null) ? snap.pluginStatus : PluginInstaller.GetStatus();
            int mcpReadyCnt = (headerPStat.antigravityInstalled ? 1 : 0)
                + (headerPStat.claudeInstalled ? 1 : 0)
                + (headerPStat.codexInstalled ? 1 : 0)
                + (headerPStat.geminiInstalled ? 1 : 0);
            _mcpStatusTb.Text = mcpReadyCnt > 0
                ? string.Format("MCP {0}/4 ✓", mcpReadyCnt)
                : "MCP 未装";
            _mcpStatusTb.Foreground = new SolidColorBrush(mcpReadyCnt >= 3
                ? Color.FromRgb(110, 231, 183)
                : (mcpReadyCnt > 0 ? Color.FromRgb(186, 230, 253) : Color.FromRgb(253, 224, 71)));

            // 5. Render Active View Body
            if (_view == "engines") _bodyHost.Child = BuildEnginesView(snap);
            else if (_view == "compare") _bodyHost.Child = BuildCompareView(snap);
            else if (_view == "collab") _bodyHost.Child = BuildCollabView(snap);
            else if (_view == "settings") _bodyHost.Child = BuildSettingsView(snap);
            else _bodyHost.Child = BuildHandoffView(snap);
        }

        private void AddSidebarNavItem(string label, string viewKey, string badge)
        {
            bool active = _view == viewKey;
            DockPanel row = new DockPanel();
            if (!string.IsNullOrEmpty(badge))
            {
                TextBlock bTb = new TextBlock
                {
                    Text = badge,
                    FontSize = 10.5,
                    FontFamily = MonoFont,
                    Foreground = new SolidColorBrush(Color.FromArgb(185, 212, 212, 216)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(bTb, Dock.Right);
                row.Children.Add(bTb);
            }
            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 13,
                FontWeight = active ? FontWeights.Bold : FontWeights.Medium,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            });

            Button btn = MakePillElementButton(row, new Thickness(10, 7, 10, 7), false, active);
            btn.HorizontalAlignment = HorizontalAlignment.Stretch;
            btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            btn.Margin = new Thickness(0, 0, 0, 3);
            btn.Click += delegate
            {
                _view = viewKey;
                RebuildAll();
            };
            _sidebarNavHost.Children.Add(btn);
        }

        private UIElement BuildHandoffView(DesktopSnapshot snap)
        {
            List<SessionSummary> all = snap.sessions ?? new List<SessionSummary>();
            List<SessionSummary> filtered = new List<SessionSummary>();
            for (int i = 0; i < all.Count; i++)
            {
                if (string.IsNullOrEmpty(_engineFilter) || all[i].engine == _engineFilter)
                {
                    filtered.Add(all[i]);
                }
            }

            Grid split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(288) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border leftCol = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, 1, 0)
            };
            DockPanel leftDock = new DockPanel();

            Border subHead = new Border
            {
                Height = 36,
                Padding = new Thickness(14, 0, 12, 0),
                BorderBrush = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            DockPanel shRow = new DockPanel();
            if (!string.IsNullOrEmpty(_engineFilter))
            {
                TextBlock clr = new TextBlock
                {
                    Text = "显示全部",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(147, 197, 253)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand
                };
                clr.MouseLeftButtonUp += delegate { _engineFilter = ""; RebuildAll(); };
                DockPanel.SetDock(clr, Dock.Right);
                shRow.Children.Add(clr);
            }
            shRow.Children.Add(new TextBlock
            {
                Text = !string.IsNullOrEmpty(_engineFilter)
                    ? string.Format("筛选: {0} ({1})", _engineFilter.ToUpperInvariant(), filtered.Count)
                    : string.Format("近期对话 ({0})", all.Count),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(190, 228, 228, 231)),
                VerticalAlignment = VerticalAlignment.Center
            });
            subHead.Child = shRow;
            DockPanel.SetDock(subHead, Dock.Top);
            leftDock.Children.Add(subHead);

            ScrollViewer sessScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel sessList = new StackPanel();
            for (int i = 0; i < filtered.Count; i++)
            {
                SessionSummary s = filtered[i];
                string sid = s.id;
                bool sel = sid == _selectedSessionId;

                Border item = new Border
                {
                    Padding = new Thickness(14, 10, 14, 10),
                    Background = new SolidColorBrush(sel ? Color.FromArgb(48, 59, 130, 246) : Colors.Transparent),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
                    BorderThickness = new Thickness(sel ? 2 : 0, 0, 0, 1),
                    Cursor = Cursors.Hand
                };
                item.MouseLeftButtonUp += delegate
                {
                    _selectedSessionId = sid;
                    RebuildAll();
                };

                StackPanel sp = new StackPanel();
                DockPanel r1 = new DockPanel();
                TextBlock timeTb = new TextBlock
                {
                    Text = FormatRelTime(s.updatedUnixMs),
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(175, 212, 212, 216))
                };
                DockPanel.SetDock(timeTb, Dock.Right);
                r1.Children.Add(timeTb);
                r1.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} · {1}", (s.engine ?? "").ToUpperInvariant(), s.model ?? "cli"),
                    FontFamily = MonoFont,
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(205, 186, 230, 253)),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                sp.Children.Add(r1);

                sp.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrEmpty(s.title) ? "未命名会话" : s.title,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 3, 0, 3)
                });
                sp.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} 轮 · {1}", s.messageCount, !string.IsNullOrEmpty(s.cwd) ? s.cwd : FormatTokens(s.totalTokens)),
                    FontFamily = MonoFont,
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(165, 212, 212, 216)),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                item.Child = sp;
                sessList.Children.Add(item);
            }
            if (filtered.Count == 0)
            {
                sessList.Children.Add(new TextBlock
                {
                    Text = "暂无匹配的本地会话。",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromArgb(170, 212, 212, 216)),
                    Margin = new Thickness(16, 20, 16, 0)
                });
            }
            sessScroll.Content = sessList;
            leftDock.Children.Add(sessScroll);
            leftCol.Child = leftDock;
            Grid.SetColumn(leftCol, 0);
            split.Children.Add(leftCol);

            // Right Conversation & Handoff Dock
            SessionSummary current = null;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].id == _selectedSessionId) { current = all[i]; break; }
            }
            if (current == null && filtered.Count > 0) current = filtered[0];

            string curSessId = current != null ? current.id : "";
            bool hasDistilled = !string.IsNullOrEmpty(_distilledBriefText) && _distilledBriefSessionId == curSessId;

            RedactionResult compiledBrief = TelemetryScanner.BuildHandoffBriefWithDepth(
                snap,
                curSessId,
                _includeGit,
                _userGoal,
                _handoffDepth
            );
            string effectiveBriefText = hasDistilled ? _distilledBriefText : (compiledBrief.text ?? "");

            DockPanel rightDock = new DockPanel();

            Border detHead = new Border
            {
                Padding = new Thickness(20, 14, 20, 12),
                BorderBrush = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            DockPanel dhRow = new DockPanel();
            StackPanel rightBadges = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };

            Button aiSumBtn = MakePillElementButton(
                new TextBlock
                {
                    Text = _summarizing ? "浓缩中..." : (hasDistilled ? "↺ 还原全量包" : "✨ AI 浓缩"),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = hasDistilled ? new SolidColorBrush(Color.FromRgb(167, 243, 208)) : Brushes.White
                },
                new Thickness(9, 4, 9, 4),
                false,
                hasDistilled
            );
            aiSumBtn.ToolTip = "优先使用本机离线小模型 (Ollama) 提炼全量上下文，未安装时自动回退至 DeepSeek API";
            aiSumBtn.Margin = new Thickness(0, 0, 6, 0);
            aiSumBtn.Click += delegate
            {
                if (_summarizing) return;
                if (hasDistilled)
                {
                    _distilledBriefText = "";
                    _distilledBriefSessionId = "";
                    RebuildAll();
                    ShowToast("已恢复原始全量工程接管包");
                    return;
                }
                string rawPack = compiledBrief.text ?? "";
                string targetSid = curSessId;
                _summarizing = true;
                RebuildAll();
                ShowToast("正在调用本机离线小模型 / DeepSeek 智能浓缩全量现场...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string outMd;
                    string statusMsg;
                    bool ok = LocalSummarizer.TrySummarize(rawPack, _settings, out outMd, out statusMsg);
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        _summarizing = false;
                        if (ok && !string.IsNullOrEmpty(outMd))
                        {
                            _distilledBriefSessionId = targetSid;
                            _distilledBriefText = outMd;
                            _showFullBriefPreview = true;
                        }
                        RebuildAll();
                        ShowToast(statusMsg);
                    });
                });
            };
            rightBadges.Children.Add(aiSumBtn);

            Button mcpBtn = MakePillElementButton(
                new TextBlock { Text = "/mcp 直呼", FontSize = 11, Foreground = Brushes.White },
                new Thickness(8.5, 4, 8.5, 4),
                false,
                false
            );
            mcpBtn.ToolTip = "复制 /agentdock MCP 跨端直呼命令，贴进 Antigravity / Claude / Codex 直接读取该 Session 原上下文";
            mcpBtn.Margin = new Thickness(0, 0, 6, 0);
            mcpBtn.Click += delegate
            {
                string cmd = string.Format("/agentdock 请通过 MCP 在同一项目目录隔离条件下读取 session_id=\"{0}\" 接着往下开发", curSessId);
                System.Windows.Forms.Clipboard.SetText(cmd);
                ShowToast("已复制 /agentdock MCP 直呼指令（零拷贝直接跨端读 Session！）");
            };
            rightBadges.Children.Add(mcpBtn);

            Button previewToggleBtn = MakePillElementButton(
                new TextBlock { Text = _showFullBriefPreview ? "返回脉络" : "预览接管单", FontSize = 11, Foreground = Brushes.White },
                new Thickness(9, 4, 9, 4),
                false,
                _showFullBriefPreview
            );
            previewToggleBtn.Margin = new Thickness(0, 0, 6, 0);
            previewToggleBtn.Click += delegate { _showFullBriefPreview = !_showFullBriefPreview; RebuildAll(); };
            rightBadges.Children.Add(previewToggleBtn);

            Border shieldBadge = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 4, 9, 4),
                Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(44, 255, 255, 255)),
                BorderThickness = new Thickness(0.8),
                Child = new TextBlock
                {
                    Text = hasDistilled
                        ? string.Format("AI 浓缩 · {0:0.0}K 字", effectiveBriefText.Length / 1000.0)
                        : string.Format("脉络 {0} · 文件 {1} · {2:0.0}K 字", compiledBrief.milestoneCount, compiledBrief.touchedFileCount, compiledBrief.charCount / 1000.0),
                    FontSize = 11,
                    Foreground = Brushes.White
                }
            };
            rightBadges.Children.Add(shieldBadge);
            DockPanel.SetDock(rightBadges, Dock.Right);
            dhRow.Children.Add(rightBadges);

            StackPanel dhLeft = new StackPanel();
            dhLeft.Children.Add(new TextBlock
            {
                Text = current != null ? current.title : "跨端上下文接力",
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            dhLeft.Children.Add(new TextBlock
            {
                Text = current != null
                    ? string.Format("来源: {0} · {1} · {2}", (current.engine ?? "").ToUpperInvariant(), current.model ?? "cli", current.cwd ?? snap.workspaceDir)
                    : (snap.workspaceDir ?? ""),
                FontFamily = MonoFont,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromArgb(185, 228, 228, 231)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 3, 10, 0)
            });
            dhRow.Children.Add(dhLeft);
            detHead.Child = dhRow;
            DockPanel.SetDock(detHead, Dock.Top);
            rightDock.Children.Add(detHead);

            // Bottom 2-Row Action Bar (Desktop-First Handoff + CLI Secondary)
            Border actionBar = new Border
            {
                Padding = new Thickness(20, 12, 20, 14),
                BorderBrush = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(22, 0, 0, 0))
            };
            StackPanel actStack = new StackPanel();

            Grid inputRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBox goalBox = new TextBox
            {
                Text = _userGoal,
                Height = 30,
                Padding = new Thickness(10, 4, 10, 4),
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                Background = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                FontSize = 12,
                Margin = new Thickness(0, 0, 8, 0)
            };
            goalBox.TextChanged += delegate
            {
                _userGoal = goalBox.Text;
                _distilledBriefText = "";
            };
            Grid.SetColumn(goalBox, 0);
            inputRow.Children.Add(goalBox);

            StackPanel leftOpts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string gitLabel = (snap.gitChangedFiles != null && snap.gitChangedFiles.Count > 0)
                ? string.Format("{0} Git ({1})", _includeGit ? "✓" : "○", snap.gitChangedFiles.Count)
                : (_includeGit ? "✓ Git" : "○ Git");
            Button gitBtn = MakePillElementButton(
                new TextBlock { Text = gitLabel, FontSize = 11, Foreground = Brushes.White },
                new Thickness(8.5, 5, 8.5, 5),
                false,
                _includeGit
            );
            gitBtn.Margin = new Thickness(0, 0, 4, 0);
            gitBtn.Click += delegate { _includeGit = !_includeGit; _distilledBriefText = ""; RebuildAll(); };
            leftOpts.Children.Add(gitBtn);

            string[] depthKeys = new string[] { "standard", "deep" };
            string[] depthNames = new string[] { "标准接管", "全量深潜" };
            for (int d = 0; d < depthKeys.Length; d++)
            {
                string dk = depthKeys[d];
                bool dAct = _handoffDepth == dk;
                Button db = MakePillElementButton(
                    new TextBlock { Text = depthNames[d], FontSize = 10.5, FontWeight = dAct ? FontWeights.Bold : FontWeights.Normal, Foreground = Brushes.White },
                    new Thickness(8, 5, 8, 5),
                    false,
                    dAct
                );
                db.Margin = new Thickness(0, 0, d == 0 ? 3 : 0, 0);
                db.Click += delegate { _handoffDepth = dk; _distilledBriefText = ""; RebuildAll(); };
                leftOpts.Children.Add(db);
            }
            Grid.SetColumn(leftOpts, 1);
            inputRow.Children.Add(leftOpts);
            actStack.Children.Add(inputRow);

            DockPanel botRow = new DockPanel { LastChildFill = false };
            StackPanel targetRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            targetRow.Children.Add(new TextBlock
            {
                Text = "接手:",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(190, 228, 228, 231)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });
            List<EngineTelemetry> engines = snap.engines ?? new List<EngineTelemetry>();
            for (int i = 0; i < engines.Count; i++)
            {
                EngineTelemetry te = engines[i];
                if (!te.available) continue;
                string tid = te.id;
                bool isTgt = _targetEngine == tid;
                Button tb = MakePillElementButton(
                    new TextBlock { Text = te.shortName, FontSize = 11, FontWeight = isTgt ? FontWeights.Bold : FontWeights.Medium, Foreground = Brushes.White },
                    new Thickness(8.5, 5, 8.5, 5),
                    false,
                    isTgt
                );
                tb.Margin = new Thickness(0, 0, 3.5, 0);
                tb.Click += delegate { _targetEngine = tid; RebuildAll(); };
                targetRow.Children.Add(tb);
            }
            DockPanel.SetDock(targetRow, Dock.Left);
            botRow.Children.Add(targetRow);

            StackPanel rightCta = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            Button copyBtn = MakePillButton("复制", new Thickness(9, 5, 9, 5), false);
            copyBtn.Margin = new Thickness(0, 0, 4, 0);
            copyBtn.Click += delegate
            {
                string pack = (!string.IsNullOrEmpty(_distilledBriefText) && _distilledBriefSessionId == curSessId)
                    ? _distilledBriefText
                    : TelemetryScanner.BuildHandoffBriefWithDepth(snap, curSessId, _includeGit, _userGoal, _handoffDepth).text;
                System.Windows.Forms.Clipboard.SetText(pack ?? "");
                ShowToast(string.Format("已复制 {0:0.0}K 字脱敏接管包", (pack ?? "").Length / 1000.0));
            };
            rightCta.Children.Add(copyBtn);

            Button cliBtn = MakePillButton("终端 CLI", new Thickness(9, 5, 9, 5), false);
            cliBtn.Margin = new Thickness(0, 0, 5, 0);
            cliBtn.ToolTip = "在命令行终端拉起对应 CLI 并通过本地文件指针自动注入接管包";
            cliBtn.Click += delegate
            {
                string pack = (!string.IsNullOrEmpty(_distilledBriefText) && _distilledBriefSessionId == curSessId)
                    ? _distilledBriefText
                    : TelemetryScanner.BuildHandoffBriefWithDepth(snap, curSessId, _includeGit, _userGoal, _handoffDepth).text;
                string msg;
                CliResolver.LaunchCliHandoffWithSettings(_targetEngine, _settings.workspaceDir, pack, _settings, out msg);
                ShowToast(msg);
            };
            rightCta.Children.Add(cliBtn);

            Button deskBtn = MakePillButton("唤起桌面端 ↗", new Thickness(11, 5, 11, 5), true);
            deskBtn.ToolTip = "一键复制全量接管包并直接打开目标 Desktop 客户端（Ctrl+V 粘贴即可无缝接手）";
            deskBtn.Click += delegate
            {
                string pack = (!string.IsNullOrEmpty(_distilledBriefText) && _distilledBriefSessionId == curSessId)
                    ? _distilledBriefText
                    : TelemetryScanner.BuildHandoffBriefWithDepth(snap, curSessId, _includeGit, _userGoal, _handoffDepth).text;
                string msg;
                CliResolver.LaunchDesktopAppHandoff(_targetEngine, _settings.workspaceDir, pack, _settings, out msg);
                ShowToast(msg);
            };
            rightCta.Children.Add(deskBtn);

            DockPanel.SetDock(rightCta, Dock.Right);
            botRow.Children.Add(rightCta);
            actStack.Children.Add(botRow);
            actionBar.Child = actStack;
            DockPanel.SetDock(actionBar, Dock.Bottom);
            rightDock.Children.Add(actionBar);

            ScrollViewer trScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(20, 14, 20, 14) };
            StackPanel trStack = new StackPanel();

            if (_showFullBriefPreview)
            {
                trStack.Children.Add(new TextBlock
                {
                    Text = effectiveBriefText,
                    FontFamily = MonoFont,
                    FontSize = 11.5,
                    LineHeight = 19,
                    Foreground = Brushes.White,
                    TextWrapping = TextWrapping.Wrap
                });
            }
            else
            {
                if (current != null && ((current.keyMilestones != null && current.keyMilestones.Count > 0) || (current.touchedFiles != null && current.touchedFiles.Count > 0)))
                {
                    Border summaryPod = new Border
                    {
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(13, 10, 13, 10),
                        Margin = new Thickness(0, 0, 0, 14),
                        Background = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                        BorderThickness = new Thickness(0.8)
                    };
                    StackPanel podSp = new StackPanel();
                    if (current.keyMilestones != null && current.keyMilestones.Count > 0)
                    {
                        podSp.Children.Add(new TextBlock
                        {
                            Text = "初始目标: " + current.keyMilestones[0],
                            FontSize = 11.5,
                            FontWeight = FontWeights.SemiBold,
                            Foreground = new SolidColorBrush(Color.FromRgb(186, 230, 253)),
                            TextTrimming = TextTrimming.CharacterEllipsis
                        });
                    }
                    if (current.touchedFiles != null && current.touchedFiles.Count > 0)
                    {
                        int takeF = Math.Min(4, current.touchedFiles.Count);
                        string joined = string.Join(" , ", current.touchedFiles.GetRange(0, takeF).ToArray());
                        if (current.touchedFiles.Count > takeF) joined += string.Format(" 等 {0} 个文件", current.touchedFiles.Count);
                        podSp.Children.Add(new TextBlock
                        {
                            Text = "已改文件: " + joined,
                            FontFamily = MonoFont,
                            FontSize = 10.5,
                            Foreground = new SolidColorBrush(Color.FromArgb(200, 228, 228, 231)),
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            Margin = new Thickness(0, 4, 0, 0)
                        });
                    }
                    summaryPod.Child = podSp;
                    trStack.Children.Add(summaryPod);
                }

                List<SessionMessage> msgs = (current != null && current.recentMessages != null) ? current.recentMessages : new List<SessionMessage>();
                int startIdx = Math.Max(0, msgs.Count - 6);
                for (int i = startIdx; i < msgs.Count; i++)
                {
                    SessionMessage m = msgs[i];
                    bool isUser = m.role == "user";
                    Grid turn = new Grid { Margin = new Thickness(0, 0, 0, 12) };
                    turn.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
                    turn.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    TextBlock roleTb = new TextBlock
                    {
                        Text = isUser ? "USER" : "AGENT",
                        FontFamily = MonoFont,
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush(isUser ? Color.FromRgb(147, 197, 253) : Color.FromArgb(175, 212, 212, 216)),
                        Margin = new Thickness(0, 2, 0, 0)
                    };
                    Grid.SetColumn(roleTb, 0);
                    turn.Children.Add(roleTb);

                    TextBlock bodyTb = new TextBlock
                    {
                        Text = m.text ?? "",
                        FontSize = 12.5,
                        LineHeight = 20,
                        Foreground = Brushes.White,
                        TextWrapping = TextWrapping.Wrap
                    };
                    Grid.SetColumn(bodyTb, 1);
                    turn.Children.Add(bodyTb);
                    trStack.Children.Add(turn);
                }
                if (msgs.Count == 0)
                {
                    trStack.Children.Add(new TextBlock
                    {
                        Text = "点击左侧任意会话，自动提取初始目标、已改文件、Git Diff 与完整有效上下文。",
                        FontSize = 12.5,
                        Foreground = new SolidColorBrush(Color.FromArgb(180, 228, 228, 231))
                    });
                }
            }
            trScroll.Content = trStack;
            rightDock.Children.Add(trScroll);

            Grid.SetColumn(rightDock, 1);
            split.Children.Add(rightDock);
            return split;
        }

        private UIElement BuildEnginesView(DesktopSnapshot snap)
        {
            List<EngineTelemetry> engines = snap.engines ?? new List<EngineTelemetry>();
            UsageLedger ledger = snap.ledger ?? new UsageLedger();
            int runCnt = 0;
            long tok5h = 0;
            for (int i = 0; i < engines.Count; i++)
            {
                if (engines[i].isRunning) runCnt++;
                tok5h += engines[i].tokens5h;
            }

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(22, 16, 22, 22) };
            StackPanel root = new StackPanel();

            // 1. 4-Col Hero Usage & Cost Ledger Strip (Today + All-Time Total + USD Valuation + 5h Window)
            Border kpiBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(42, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 14)
            };
            Grid kpiGrid = new Grid();
            for (int c = 0; c < 4; c++) kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            AddKpiCell(kpiGrid, 0, "今日消耗总吞吐", FormatTokens(ledger.todayGrossTokens),
                string.Format("净消耗 {0} · 今日 {1} 场会话", FormatTokens(ledger.todayNetTokens), ledger.todaySessions), true);
            AddKpiCell(kpiGrid, 1, "历史共计总吞吐", FormatTokens(ledger.allTimeGrossTokens),
                string.Format("净消耗 {0} · 累计 {1} 场会话", FormatTokens(ledger.allTimeNetTokens), ledger.allTimeSessions), true);
            AddKpiCell(kpiGrid, 2, "折算 API 等值账单", string.Format("${0:0.00}", ledger.estimatedApiCostUsd),
                string.Format("缓存命中已省 ${0:0.00}", ledger.estimatedCacheSavedUsd), true);
            AddKpiCell(kpiGrid, 3, "近 5h 窗口消耗", FormatTokens(tok5h),
                string.Format("{0} / {1} 个引擎活跃", runCnt, engines.Count), false);
            kpiBox.Child = kpiGrid;
            root.Children.Add(kpiBox);

            // 2. 14-Day Precision Token Report Card (matching @ikunapi / Swiss Precision dark widget layout!)
            List<DailyUsageBucket> buckets14 = (ledger.last14Days != null && ledger.last14Days.Count > 0) ? ledger.last14Days : ledger.last7Days;
            if (buckets14 != null && buckets14.Count > 0)
            {
                Border reportCard = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(18, 14, 18, 14),
                    Background = new SolidColorBrush(Color.FromArgb(30, 12, 16, 24)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 0, 14)
                };
                StackPanel repSp = new StackPanel();

                // Header row: Month pill + Copy Report + Save PNG
                DockPanel repHead = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                StackPanel repBtns = new StackPanel { Orientation = Orientation.Horizontal };
                Button copyRptBtn = MakePillButton("复制战报", new Thickness(9, 3.5, 9, 3.5), false);
                copyRptBtn.Margin = new Thickness(0, 0, 6, 0);
                copyRptBtn.Click += delegate
                {
                    try
                    {
                        System.Windows.Clipboard.SetText(TelemetryScanner.BuildUsageReportText(snap));
                        ShowToast("已复制 14 天消费战报到剪贴板，可直接贴到 X / 微信");
                    }
                    catch { }
                };
                repBtns.Children.Add(copyRptBtn);

                Button saveCardBtn = MakePillButton("导出战报图 PNG", new Thickness(9, 3.5, 9, 3.5), true);
                saveCardBtn.Click += delegate
                {
                    try
                    {
                        string deskPng = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "AgentDock-Usage-Report.png");
                        WpfDockWindow.SaveElementOverWallpaperPng(reportCard, deskPng, 18);
                        ShowToast("战报图已导出到桌面 AgentDock-Usage-Report.png");
                    }
                    catch (Exception ex) { ShowToast("导出失败: " + ex.Message); }
                };
                repBtns.Children.Add(saveCardBtn);
                DockPanel.SetDock(repBtns, Dock.Right);
                repHead.Children.Add(repBtns);

                StackPanel repTitleLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                repTitleLeft.Children.Add(new TextBlock { Text = "Token 精密战报", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 8, 0) });
                repTitleLeft.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1.5, 6, 1.5),
                    Background = new SolidColorBrush(Color.FromArgb(40, 56, 189, 248)),
                    Child = new TextBlock { Text = DateTime.Now.ToString("yyyy-MM"), FontFamily = MonoFont, FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(125, 211, 252)) }
                });
                repHead.Children.Add(repTitleLeft);
                repSp.Children.Add(repHead);

                // Hero row: Giant Total Tokens + Requests/Cost on right
                DockPanel heroRow = new DockPanel { Margin = new Thickness(0, 2, 0, 10) };
                StackPanel reqCost = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                reqCost.Children.Add(new TextBlock { Text = string.Format("{0:N0} 请求数", ledger.allTimeRequests), FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right, Foreground = new SolidColorBrush(Color.FromArgb(225, 244, 244, 245)) });
                reqCost.Children.Add(new TextBlock { Text = string.Format("~${0:0.00}", ledger.estimatedApiCostUsd), FontFamily = MonoFont, FontSize = 12.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right, Foreground = new SolidColorBrush(Color.FromRgb(74, 222, 128)) });
                DockPanel.SetDock(reqCost, Dock.Right);
                heroRow.Children.Add(reqCost);

                StackPanel heroLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
                heroLeft.Children.Add(new TextBlock { Text = FormatTokens(ledger.allTimeGrossTokens), FontSize = 26, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
                heroLeft.Children.Add(new TextBlock { Text = " tokens", FontSize = 12, Foreground = new SolidColorBrush(Color.FromArgb(190, 212, 212, 216)), Margin = new Thickness(5, 0, 0, 4) });
                heroRow.Children.Add(heroLeft);
                repSp.Children.Add(heroRow);

                // 14-day white + cyan today pill bars
                repSp.Children.Add(new TextBlock { Text = "近 14 天趋势", FontSize = 11, Foreground = new SolidColorBrush(Color.FromArgb(190, 228, 228, 231)), Margin = new Thickness(0, 0, 0, 6) });
                long maxDay = 1;
                for (int i = 0; i < buckets14.Count; i++)
                {
                    long tot = buckets14[i].netTokens + buckets14[i].cachedTokens;
                    if (tot > maxDay) maxDay = tot;
                }
                Grid barsGrid = new Grid { Height = 58, Margin = new Thickness(0, 0, 0, 12) };
                for (int i = 0; i < buckets14.Count; i++)
                {
                    barsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    long dayTot = buckets14[i].netTokens + buckets14[i].cachedTokens;
                    bool isToday = (i == buckets14.Count - 1);
                    double barH = dayTot <= 0 ? 3.0 : Math.Max(6.0, 52.0 * ((double)dayTot / maxDay));
                    Border bar = new Border
                    {
                        Height = barH,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(3, 0, 3, 0),
                        CornerRadius = new CornerRadius(3.5),
                        ToolTip = string.Format("{0}: {1}", buckets14[i].date, FormatTokens(dayTot)),
                        Background = new SolidColorBrush(isToday
                            ? Color.FromRgb(34, 211, 238)
                            : (dayTot > 0 ? Color.FromRgb(241, 245, 249) : Color.FromArgb(46, 255, 255, 255)))
                    };
                    Grid.SetColumn(bar, i);
                    barsGrid.Children.Add(bar);
                }
                repSp.Children.Add(barsGrid);

                // 4 KPI columns with hairline separators (今日 | 近7天 | 本月 | 累计总量)
                Grid cols4 = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                string[] c4Labels = new string[] { "今日", "近 7 天", "本月", "累计总量" };
                string[] c4Vals = new string[] { FormatTokens(ledger.todayGrossTokens), FormatTokens(ledger.weekGrossTokens), FormatTokens(ledger.monthGrossTokens), FormatTokens(ledger.allTimeGrossTokens) };
                for (int c = 0; c < 4; c++)
                {
                    cols4.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    Border cellWrap = new Border
                    {
                        Padding = new Thickness(c == 0 ? 0 : 12, 0, 8, 0),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                        BorderThickness = new Thickness(c == 0 ? 0 : 1, 0, 0, 0)
                    };
                    StackPanel cellSp = new StackPanel();
                    cellSp.Children.Add(new TextBlock { Text = c4Labels[c], FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromArgb(180, 212, 212, 216)) });
                    cellSp.Children.Add(new TextBlock { Text = c4Vals[c], FontFamily = MonoFont, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 0) });
                    cellWrap.Child = cellSp;
                    Grid.SetColumn(cellWrap, c);
                    cols4.Children.Add(cellWrap);
                }
                repSp.Children.Add(cols4);

                repSp.Children.Add(new TextBlock
                {
                    Text = string.Format("缓存读取 {0}    未缓存输入 {1}    总输出 {2}    ·    近 14 天活跃 {3} 天",
                        FormatTokens(ledger.allTimeCachedTokens),
                        FormatTokens(ledger.allTimeInputTokens),
                        FormatTokens(ledger.allTimeOutputTokens),
                        ledger.activeDays14d),
                    FontFamily = MonoFont,
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(195, 228, 228, 231))
                });

                reportCard.Child = repSp;
                root.Children.Add(reportCard);
            }

            // 3. 5-Engine List with Desktop/CLI Badges & All-Time Cumulative Tokens
            Border listBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            StackPanel rows = new StackPanel();
            for (int i = 0; i < engines.Count; i++)
            {
                EngineTelemetry eng = engines[i];
                string eid = eng.id;
                Grid row = new Grid { Margin = new Thickness(18, 13, 18, 13) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                StackPanel c0 = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                StackPanel tLine = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                tLine.Children.Add(new Ellipse
                {
                    Width = 7,
                    Height = 7,
                    Margin = new Thickness(0, 0, 7, 0),
                    Fill = new SolidColorBrush(!eng.available
                        ? Color.FromArgb(110, 161, 161, 170)
                        : (eng.quotaPercent >= 85 ? Color.FromRgb(251, 191, 36) : (eng.isRunning ? Color.FromRgb(52, 211, 153) : Color.FromArgb(160, 212, 212, 216))))
                });
                tLine.Children.Add(new TextBlock { Text = eng.name, FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 6, 0) });
                if (eng.desktopAvailable)
                {
                    tLine.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(5, 1, 5, 1),
                        Background = new SolidColorBrush(Color.FromArgb(42, 56, 189, 248)),
                        Child = new TextBlock { Text = "Desktop", FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(186, 230, 253)) }
                    });
                }
                c0.Children.Add(tLine);
                c0.Children.Add(new TextBlock
                {
                    Text = !eng.available ? "未安装" : string.Format("{0}{1}", eng.activeModel ?? (eng.desktopAppName ?? "ready"), !string.IsNullOrEmpty(eng.version) ? " · " + eng.version : ""),
                    FontFamily = MonoFont,
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(185, 228, 228, 231)),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(14, 3, 4, 0)
                });
                Grid.SetColumn(c0, 0);
                row.Children.Add(c0);

                StackPanel c1 = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 16, 0) };
                DockPanel mTop = new DockPanel();
                int pct = Math.Min(100, Math.Max(0, eng.quotaPercent));
                TextBlock pTb = new TextBlock { Text = string.Format("{0}%", pct), FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
                DockPanel.SetDock(pTb, Dock.Right);
                mTop.Children.Add(pTb);
                mTop.Children.Add(new TextBlock
                {
                    Text = string.Format("5h 窗口: {0} / {1}", FormatTokens(eng.tokens5h), FormatTokens(eng.windowBudget5h)),
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(215, 244, 244, 245))
                });
                c1.Children.Add(mTop);

                Grid bar = new Grid { Height = 6, Margin = new Thickness(0, 6, 0, 6) };
                bar.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)) });
                if (eng.available && pct > 0)
                {
                    bar.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(3),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = 220.0 * (pct / 100.0),
                        Background = new SolidColorBrush(pct >= 85 ? Color.FromRgb(251, 191, 36) : Color.FromRgb(96, 165, 250))
                    });
                }
                c1.Children.Add(bar);

                DockPanel mBot = new DockPanel();
                string paceAndReset = string.IsNullOrEmpty(eng.paceLabel)
                    ? (eng.resetText ?? "5h 窗口满血空闲")
                    : (eng.paceLabel + " · " + (eng.resetText ?? ""));
                TextBlock rst = new TextBlock { Text = paceAndReset, FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromArgb(180, 228, 228, 231)) };
                DockPanel.SetDock(rst, Dock.Right);
                mBot.Children.Add(rst);
                long engAllTimeGross = eng.allTimeNetTokens + eng.allTimeCachedTokens;
                mBot.Children.Add(new TextBlock
                {
                    Text = string.Format("今日 {0} 会话 · 历史累计 {1} ({2} 场)", eng.sessionsToday, FormatTokens(engAllTimeGross), eng.allTimeSessions),
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(195, 228, 228, 231))
                });
                c1.Children.Add(mBot);
                Grid.SetColumn(c1, 1);
                row.Children.Add(c1);

                StackPanel c2 = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                for (int t = 0; t < BudgetTiers.Length; t++)
                {
                    long tierVal = BudgetTiers[t];
                    bool isCurTier = Math.Abs(eng.windowBudget5h - tierVal) < 50000L;
                    Button tb = MakePillElementButton(
                        new TextBlock { Text = BudgetLabels[t], FontSize = 10.5, FontWeight = isCurTier ? FontWeights.Bold : FontWeights.Normal, Foreground = Brushes.White },
                        new Thickness(7, 4, 7, 4),
                        false,
                        isCurTier
                    );
                    tb.Margin = new Thickness(0, 0, 3, 0);
                    tb.Click += delegate
                    {
                        _settings.budgets5h[eid] = tierVal;
                        SettingsStore.Save(_settings);
                        if (RefreshRequested != null) RefreshRequested();
                        if (SettingsChanged != null) SettingsChanged();
                    };
                    c2.Children.Add(tb);
                }
                Grid.SetColumn(c2, 2);
                row.Children.Add(c2);

                rows.Children.Add(row);
                if (i < engines.Count - 1)
                {
                    rows.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)) });
                }
            }
            listBox.Child = rows;
            root.Children.Add(listBox);
            sv.Content = root;
            return sv;
        }

        private static void AddKpiCell(Grid grid, int col, string label, string val, string sub, bool rightBorder)
        {
            Border b = new Border
            {
                Padding = new Thickness(16, 12, 16, 12),
                BorderBrush = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, rightBorder ? 1 : 0, 0)
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = new SolidColorBrush(Color.FromArgb(185, 228, 228, 231)) });
            sp.Children.Add(new TextBlock { Text = val, FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 3, 0, 3) });
            sp.Children.Add(new TextBlock
            {
                Text = sub ?? "",
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromArgb(175, 186, 230, 253)),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            b.Child = sp;
            Grid.SetColumn(b, col);
            grid.Children.Add(b);
        }

        private UIElement BuildCompareView(DesktopSnapshot snap)
        {
            DockPanel root = new DockPanel { Margin = new Thickness(22, 16, 22, 18) };

            Border topCtrl = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12),
                Background = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 12)
            };
            StackPanel ctrlSp = new StackPanel();
            DockPanel pickRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            Button runPkBtn = MakePillButton(_comparing ? "并发对比中..." : "⚡ 并发双机 PK (只读沙箱)", new Thickness(12, 5, 12, 5), true);
            runPkBtn.IsEnabled = !_comparing;
            DockPanel.SetDock(runPkBtn, Dock.Right);
            pickRow.Children.Add(runPkBtn);

            StackPanel sidePicks = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string[] peerIds = new string[] { "claude", "codex", "gemini", "deepseek" };
            string[] peerNames = new string[] { "Claude", "Codex", "Gemini", "DeepSeek" };
            sidePicks.Children.Add(new TextBlock { Text = "左侧:", FontSize = 11, Foreground = new SolidColorBrush(Color.FromArgb(180, 212, 212, 216)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            for (int i = 0; i < peerIds.Length; i++)
            {
                string pid = peerIds[i];
                Button b = MakePillButton(peerNames[i], new Thickness(8, 3.5, 8, 3.5), _compareLeft == pid);
                b.Margin = new Thickness(0, 0, 3, 0);
                b.Click += delegate { _compareLeft = pid; RebuildAll(); };
                sidePicks.Children.Add(b);
            }
            sidePicks.Children.Add(new TextBlock { Text = "VS", FontFamily = MonoFont, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(125, 211, 252)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0) });
            for (int i = 0; i < peerIds.Length; i++)
            {
                string pid = peerIds[i];
                Button b = MakePillButton(peerNames[i], new Thickness(8, 3.5, 8, 3.5), _compareRight == pid);
                b.Margin = new Thickness(0, 0, 3, 0);
                b.Click += delegate { _compareRight = pid; RebuildAll(); };
                sidePicks.Children.Add(b);
            }
            pickRow.Children.Add(sidePicks);
            ctrlSp.Children.Add(pickRow);

            TextBox pkInput = new TextBox
            {
                Text = _comparePrompt ?? "",
                Height = 32,
                Padding = new Thickness(10, 6, 10, 4),
                FontSize = 12.5,
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            pkInput.TextChanged += delegate { _comparePrompt = pkInput.Text; };
            ctrlSp.Children.Add(pkInput);

            runPkBtn.Click += delegate
            {
                string q = (_comparePrompt ?? "").Trim();
                if (string.IsNullOrEmpty(q))
                {
                    ShowToast("请先输入需要双模型同台对比的问题或 Diff 审查目标");
                    return;
                }
                _comparing = true;
                RebuildAll();
                ThreadPool.QueueUserWorkItem(delegate
                {
                    DualCompareResult res = PeerRunner.RunParallelCompare(_compareLeft, _compareRight, _settings.workspaceDir, q, _settings, 45000);
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        _compareResult = res;
                        _comparing = false;
                        RebuildAll();
                        ShowToast("双模型并发 PK 完成，已生成可读对比结果");
                    });
                });
            };

            if (_compareResult != null && !string.IsNullOrEmpty(_compareResult.verifyChecklist))
            {
                ctrlSp.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(0, 8, 0, 0),
                    Background = new SolidColorBrush(Color.FromArgb(28, 56, 189, 248)),
                    Child = new TextBlock { Text = _compareResult.verifyChecklist, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(186, 230, 253)), TextWrapping = TextWrapping.Wrap }
                });
            }
            topCtrl.Child = ctrlSp;
            DockPanel.SetDock(topCtrl, Dock.Top);
            root.Children.Add(topCtrl);

            if (_compareResult == null)
            {
                root.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(24),
                    Background = new SolidColorBrush(Color.FromArgb(14, 255, 255, 255)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
                    BorderThickness = new Thickness(1),
                    Child = new TextBlock
                    {
                        Text = "选择左右两位 AI 引擎并输入同一问题（自动附带当前工作区 Git Diff 摘要），点击「并发双机 PK」即可在只读沙箱里同屏对比回答与修改建议（对标 f5 + Addy Osmani 核对机制）。",
                        FontSize = 12.5,
                        Foreground = new SolidColorBrush(Color.FromArgb(185, 228, 228, 231)),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextWrapping = TextWrapping.Wrap
                    }
                });
                return root;
            }

            Grid cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            PeerRunResult[] sides = new PeerRunResult[] { _compareResult.left, _compareResult.right };
            for (int i = 0; i < 2; i++)
            {
                PeerRunResult side = sides[i] ?? new PeerRunResult { engineId = "?", output = "" };
                Border pane = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                    BorderThickness = new Thickness(1)
                };
                DockPanel dp = new DockPanel();
                Border head = new Border
                {
                    Padding = new Thickness(14, 10, 14, 10),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                    BorderThickness = new Thickness(0, 0, 0, 1)
                };
                DockPanel hdp = new DockPanel();
                string sideCopyText = side.output ?? "";
                Button cpSideBtn = MakePillButton("复制", new Thickness(8, 3, 8, 3), false);
                cpSideBtn.Click += delegate
                {
                    try { System.Windows.Clipboard.SetText(sideCopyText); ShowToast("已复制该引擎回答"); } catch { }
                };
                DockPanel.SetDock(cpSideBtn, Dock.Right);
                hdp.Children.Add(cpSideBtn);
                hdp.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} · {1:0.0}s ({2})", side.engineName ?? side.engineId, side.elapsedMs / 1000.0, side.modeUsed ?? ""),
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center
                });
                head.Child = hdp;
                DockPanel.SetDock(head, Dock.Top);
                dp.Children.Add(head);

                ScrollViewer outSv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(14, 12, 14, 12) };
                outSv.Content = new TextBox
                {
                    Text = string.IsNullOrEmpty(side.output) ? "(无输出)" : side.output,
                    IsReadOnly = true,
                    TextWrapping = TextWrapping.Wrap,
                    BorderThickness = new Thickness(0),
                    Background = Brushes.Transparent,
                    Foreground = new SolidColorBrush(Color.FromArgb(235, 244, 244, 245)),
                    FontSize = 12
                };
                dp.Children.Add(outSv);
                pane.Child = dp;
                Grid.SetColumn(pane, i == 0 ? 0 : 2);
                cols.Children.Add(pane);
            }
            root.Children.Add(cols);
            return root;
        }

        private UIElement BuildCollabView(DesktopSnapshot snap)
        {
            if (_syncCache == null) _syncCache = AgentSync.Inspect(_settings.workspaceDir);
            if (_lanCache == null && LanGatewayCallback != null) _lanCache = LanGatewayCallback(null);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(22, 16, 22, 22) };
            StackPanel root = new StackPanel();

            // 1. AgentSync Section
            Border syncCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 14)
            };
            StackPanel syncList = new StackPanel();

            StackPanel syncBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Button syncRulesBtn = MakePillButton("一键对齐 4 端规则", new Thickness(11, 5, 11, 5), true);
            syncRulesBtn.Margin = new Thickness(0, 0, 6, 0);
            syncRulesBtn.Click += delegate
            {
                string msg;
                AgentSync.SyncWorkspaceRules(_settings.workspaceDir, "", out msg);
                _syncCache = AgentSync.Inspect(_settings.workspaceDir);
                RebuildAll();
                ShowToast(msg);
            };
            syncBtns.Children.Add(syncRulesBtn);

            Button syncMcpBtn = MakePillButton("同步 JSON MCP 配置", new Thickness(11, 5, 11, 5), false);
            syncMcpBtn.Click += delegate
            {
                string msg;
                AgentSync.SyncJsonMcpConfigs(out msg);
                _syncCache = AgentSync.Inspect(_settings.workspaceDir);
                RebuildAll();
                ShowToast(msg);
            };
            syncBtns.Children.Add(syncMcpBtn);
            syncList.Children.Add(MakeSettingRow("AgentSync 跨工具规则与 MCP 同步", _syncCache.statusMessage, syncBtns, true));

            for (int i = 0; i < _syncCache.ruleTargets.Count; i++)
            {
                SyncRuleTarget rt = _syncCache.ruleTargets[i];
                Border badge = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(8, 3, 8, 3),
                    Background = new SolidColorBrush(rt.inSync ? Color.FromArgb(42, 16, 185, 129) : Color.FromArgb(30, 255, 255, 255)),
                    Child = new TextBlock
                    {
                        Text = rt.inSync ? "✓ 已对齐" : (rt.exists ? "有差异" : "未创建"),
                        FontSize = 11,
                        Foreground = new SolidColorBrush(rt.inSync ? Color.FromRgb(110, 231, 183) : Color.FromArgb(200, 228, 228, 231))
                    }
                };
                string desc = rt.exists ? string.Format("{0} bytes · sha {1}", rt.bytes, rt.shaShort) : "尚未在该项目目录创建（点击上方即可同步生成）";
                syncList.Children.Add(MakeSettingRow(rt.fileName + " · " + rt.engineLabel, desc, badge, i < _syncCache.ruleTargets.Count - 1));
            }
            syncCard.Child = syncList;
            root.Children.Add(syncCard);

            // 2. Pocket Mobile LAN QR Section
            bool lanOn = _lanCache != null && _lanCache.ContainsKey("enabled") && Convert.ToBoolean(_lanCache["enabled"]);
            string lanUrl = (_lanCache != null && _lanCache.ContainsKey("url") && _lanCache["url"] != null) ? _lanCache["url"].ToString() : "";
            QrMatrixResult qrMat = (_lanCache != null && _lanCache.ContainsKey("qr")) ? (_lanCache["qr"] as QrMatrixResult) : null;

            Border lanCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            StackPanel lanSp = new StackPanel();
            Button lanBtn = MakePillButton(lanOn ? "关闭手机远程" : "开启手机扫码连接", new Thickness(12, 5, 12, 5), lanOn);
            lanBtn.Click += delegate
            {
                if (LanGatewayCallback == null)
                {
                    ShowToast("请在常驻托盘运行模式下开启局域网手机控制台");
                    return;
                }
                _lanCache = LanGatewayCallback(!lanOn);
                RebuildAll();
                ShowToast(!lanOn ? "手机局域网安全网关已开启（随机 Token 鉴权）" : "已关闭局域网访问，退回 127.0.0.1");
            };
            lanSp.Children.Add(MakeSettingRow(
                "Pocket 手机局域网安全扫码控制台 (零管理员权限)",
                lanOn ? ("已绑定无线网关: " + lanUrl) : "默认仅监听 127.0.0.1；开启后可用手机在同一 Wi-Fi / Tailscale 下扫码查额度、发起 PK 或接力",
                lanBtn,
                lanOn
            ));

            if (lanOn && !string.IsNullOrEmpty(lanUrl))
            {
                DockPanel qrRow = new DockPanel { Margin = new Thickness(18, 14, 18, 16) };
                if (qrMat != null && qrMat.size > 0 && qrMat.flatModules != null)
                {
                    Image qrImg = new Image
                    {
                        Width = 128,
                        Height = 128,
                        Source = RenderQrBitmap(qrMat, 128),
                        Margin = new Thickness(0, 0, 18, 0)
                    };
                    RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                    Border qrWrap = new Border
                    {
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(6),
                        Background = Brushes.White,
                        Child = qrImg,
                        Margin = new Thickness(0, 0, 18, 0)
                    };
                    DockPanel.SetDock(qrWrap, Dock.Left);
                    qrRow.Children.Add(qrWrap);
                }

                StackPanel qrMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                qrMeta.Children.Add(new TextBlock { Text = "手机相机扫码直达移动端控制台", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
                qrMeta.Children.Add(new TextBlock { Text = lanUrl, FontFamily = MonoFont, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(186, 230, 253)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 10) });
                Button copyLanUrlBtn = MakePillButton("复制带 Token 手机连接地址", new Thickness(11, 5, 11, 5), false);
                copyLanUrlBtn.HorizontalAlignment = HorizontalAlignment.Left;
                copyLanUrlBtn.Click += delegate
                {
                    try { System.Windows.Clipboard.SetText(lanUrl); ShowToast("已复制手机局域网授权链接"); } catch { }
                };
                qrMeta.Children.Add(copyLanUrlBtn);
                qrRow.Children.Add(qrMeta);
                lanSp.Children.Add(qrRow);
            }
            lanCard.Child = lanSp;
            root.Children.Add(lanCard);

            sv.Content = root;
            return sv;
        }

        private static BitmapSource RenderQrBitmap(QrMatrixResult qr, int pxSize)
        {
            int n = qr.size;
            int pad = 2;
            double cell = (double)pxSize / (n + pad * 2);
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, pxSize, pxSize));
                for (int r = 0; r < n; r++)
                {
                    for (int c = 0; c < n; c++)
                    {
                        if (qr.flatModules[r * n + c] == 1)
                        {
                            dc.DrawRectangle(Brushes.Black, null, new Rect((c + pad) * cell, (r + pad) * cell, cell + 0.3, cell + 0.3));
                        }
                    }
                }
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap(pxSize, pxSize, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            return rtb;
        }

        private UIElement BuildSettingsView(DesktopSnapshot snap)
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(22, 18, 22, 22) };
            Border panel = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            StackPanel list = new StackPanel();

            // Row -1: /agentdock Native Plugin & MCP Cross-Agent Bridge Installer
            PluginInstallStatus pStat = (snap != null && snap.pluginStatus != null) ? snap.pluginStatus : PluginInstaller.GetStatus();
            Button installPluginBtn = MakePillButton(
                (pStat.antigravityInstalled && pStat.claudeInstalled && pStat.codexInstalled) ? "✓ 重置/更新全平台 MCP" : "⚡ 一键装入 /agentdock + MCP",
                new Thickness(12, 5, 12, 5),
                true
            );
            installPluginBtn.Click += delegate
            {
                string msg;
                PluginInstaller.InstallEverywhere(out msg);
                if (RefreshRequested != null) RefreshRequested();
                RebuildAll();
                ShowToast(msg);
            };
            list.Children.Add(MakeSettingRow(
                "原生 /agentdock 插件与 MCP 跨端直读（免手动复制）",
                pStat.summaryText + " — 装好后可在 AGY / Claude / Codex 直接输入 /agentdock 接手指定 Session！",
                installPluginBtn,
                true
            ));

            // Row 0: Default Launch Mode (Desktop GUI vs Terminal CLI)
            Button launchPrefBtn = MakePillButton(
                _settings.preferDesktopLaunch ? "优先 Desktop 桌面端 (推荐)" : "优先 CLI 命令行终端",
                new Thickness(12, 5, 12, 5),
                _settings.preferDesktopLaunch
            );
            launchPrefBtn.Click += delegate
            {
                _settings.preferDesktopLaunch = !_settings.preferDesktopLaunch;
                SettingsStore.Save(_settings);
                RebuildAll();
                if (SettingsChanged != null) SettingsChanged();
                ShowToast(_settings.preferDesktopLaunch ? "已设为默认唤起 Desktop 桌面客户端" : "已设为默认拉起 CLI 终端");
            };
            list.Children.Add(MakeSettingRow(
                "默认一键接手方式 (悬浮岛快捷接力)",
                "大多数开发者日常使用 Claude / ChatGPT / Antigravity / Gemini 桌面端；开启后快捷接力将直接复制接管包并唤起对应桌面 App",
                launchPrefBtn,
                true
            ));

            // Row 1: Local Small Model (Ollama) Summarizer Endpoint
            StackPanel ollamaControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBox ollamaBox = new TextBox
            {
                Text = string.IsNullOrEmpty(_settings.ollamaEndpoint) ? "http://127.0.0.1:11434" : _settings.ollamaEndpoint,
                Width = 195,
                Height = 28,
                Padding = new Thickness(8, 4, 8, 4),
                FontFamily = MonoFont,
                FontSize = 11.5,
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                Background = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 6, 0)
            };
            ollamaControls.Children.Add(ollamaBox);
            Button saveOllamaBtn = MakePillButton("保存地址", new Thickness(10, 5, 10, 5), false);
            saveOllamaBtn.Click += delegate
            {
                _settings.ollamaEndpoint = string.IsNullOrEmpty(ollamaBox.Text) ? "http://127.0.0.1:11434" : ollamaBox.Text.Trim();
                SettingsStore.Save(_settings);
                ShowToast("本机 Ollama 离线模型接口已保存");
            };
            ollamaControls.Children.Add(saveOllamaBtn);
            list.Children.Add(MakeSettingRow(
                "本机离线小模型浓缩 (Ollama)",
                "点击接力页「✨ AI 浓缩」时优先免费调用本机 Ollama (如 qwen2.5:3b / deepseek-r1)，零 Token 成本提炼整场对话脉络",
                ollamaControls,
                true
            ));

            // Row 2: DeepSeek Dual-Mode Configuration
            StackPanel dsControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string curDsModel = _settings.deepseekModel == "deepseek-reasoner" ? "deepseek-reasoner" : "deepseek-chat";
            Button modelBtn = MakePillElementButton(
                new TextBlock { Text = curDsModel == "deepseek-reasoner" ? "R1 (reasoner)" : "V3 (chat)", FontSize = 11, Foreground = Brushes.White },
                new Thickness(9, 5, 9, 5),
                false,
                true
            );
            modelBtn.Margin = new Thickness(0, 0, 6, 0);
            modelBtn.Click += delegate
            {
                _settings.deepseekModel = curDsModel == "deepseek-chat" ? "deepseek-reasoner" : "deepseek-chat";
                SettingsStore.Save(_settings);
                if (RefreshRequested != null) RefreshRequested();
                RebuildAll();
            };
            dsControls.Children.Add(modelBtn);

            PasswordBox dsKeyBox = new PasswordBox
            {
                Width = 165,
                Height = 28,
                Padding = new Thickness(8, 4, 8, 4),
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 6, 0)
            };
            dsControls.Children.Add(dsKeyBox);

            Button saveDsBtn = MakePillButton("保存 Key", new Thickness(10, 5, 10, 5), true);
            saveDsBtn.Margin = new Thickness(0, 0, 4, 0);
            saveDsBtn.Click += delegate
            {
                SettingsStore.SetDeepSeekApiKey(_settings, dsKeyBox.Password);
                SettingsStore.Save(_settings);
                dsKeyBox.Password = "";
                if (RefreshRequested != null) RefreshRequested();
                ShowToast(string.IsNullOrEmpty(_settings.deepseekKeyProtected) ? "已切回 DeepSeek 独立桌面窗兜底" : "DeepSeek Key 已本机加密保存（终端与智能浓缩就绪）");
            };
            dsControls.Children.Add(saveDsBtn);

            string dsDesc = (snap != null && !string.IsNullOrEmpty(snap.deepseekModeLabel))
                ? snap.deepseekModeLabel
                : "填入 Key 则支持 Claude Code 兼容终端与 AI 浓缩兜底；留空保存则默认打开 DeepSeek 独立桌面窗";
            list.Children.Add(MakeSettingRow("DeepSeek 双模兜底接入", dsDesc, dsControls, true));

            // Row 3: Cursor Rim Light & Force-Press
            Button rimToggle = MakePillButton(IsLiquidMode ? "已开启" : "已关闭", new Thickness(12, 5, 12, 5), IsLiquidMode);
            rimToggle.Click += delegate
            {
                _settings.uiSkin = IsLiquidMode ? "minimal" : "liquid";
                SettingsStore.Save(_settings);
                ApplyShellMaterial();
                SyncRenderLoop();
                RebuildAll();
                if (SettingsChanged != null) SettingsChanged();
            };
            list.Children.Add(MakeSettingRow("光标追光高光与物理按压回弹", "开启时边框高光实时跟随鼠标并在按压时产生弹性缩放；关闭时 0% 动效开销", rimToggle, true));

            // Row 4: Desktop Top Bar
            Button dockToggle = MakePillButton(_settings.dockVisible ? "显示中" : "已隐藏", new Thickness(12, 5, 12, 5), _settings.dockVisible);
            dockToggle.Click += delegate
            {
                _settings.dockVisible = !_settings.dockVisible;
                SettingsStore.Save(_settings);
                RebuildAll();
                if (SettingsChanged != null) SettingsChanged();
            };
            list.Children.Add(MakeSettingRow("桌面顶部悬浮状态条", "在屏幕顶部常驻透明多引擎胶囊条", dockToggle, true));

            // Row 5: Startup
            bool startOn = ShortcutHelper.StartupEnabled();
            Button startToggle = MakePillButton(startOn ? "已开启" : "已关闭", new Thickness(12, 5, 12, 5), startOn);
            startToggle.Click += delegate
            {
                ShortcutHelper.SetStartupEnabled(!startOn);
                if (RefreshRequested != null) RefreshRequested();
            };
            list.Children.Add(MakeSettingRow("登录 Windows 自动静默启动", "开机自动在右下角系统托盘就绪", startToggle, true));

            // Row 6: Open Browser Web UI
            Button webBtn = MakePillButton("在浏览器打开 Web 版 ↗", new Thickness(12, 5, 12, 5), false);
            webBtn.Click += delegate { if (OpenWebRequested != null) OpenWebRequested(); };
            list.Children.Add(MakeSettingRow("备用本地浏览器工作台", "如需在浏览器标签页中使用，可打开 127.0.0.1 本地鉴权页面", webBtn, false));

            panel.Child = list;
            sv.Content = panel;
            return sv;
        }

        private static UIElement MakeSettingRow(string title, string desc, UIElement rightControl, bool bottomBorder)
        {
            Border row = new Border
            {
                Padding = new Thickness(18, 14, 18, 14),
                BorderBrush = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
                BorderThickness = new Thickness(0, 0, 0, bottomBorder ? 1 : 0)
            };
            DockPanel dp = new DockPanel();
            DockPanel.SetDock(rightControl, Dock.Right);
            dp.Children.Add(rightControl);

            StackPanel left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            left.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White });
            left.Children.Add(new TextBlock { Text = desc, FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromArgb(180, 228, 228, 231)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            dp.Children.Add(left);
            row.Child = dp;
            return row;
        }

        public static void RenderStudioPreviewPng(DesktopSnapshot snap, string viewName, int opacityPct, string outPngPath)
        {
            AppSettings s = snap != null && snap.settings != null ? snap.settings : new AppSettings();
            s.glassOpacity = opacityPct;
            s.uiSkin = "liquid";
            WpfStudioWindow win = new WpfStudioWindow(s);
            win._view = viewName;
            win.UpdateSnapshot(snap);
            win._shellRoot.Width = 1140;
            win._shellRoot.Height = 665;
            win.StepPhysics(new Point(460, 180));
            win.Content = null;
            WpfDockWindow.SaveElementOverWallpaperPng(win._shellRoot, outPngPath, 28);
            win.Close();
        }

        private static BitmapSource CenterFrameIntoUniformCanvas(BitmapSource src, int canvasW, int canvasH)
        {
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                LinearGradientBrush skyBg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                skyBg.GradientStops.Add(new GradientStop(Color.FromRgb(42, 118, 196), 0.0));
                skyBg.GradientStops.Add(new GradientStop(Color.FromRgb(92, 174, 236), 0.5));
                skyBg.GradientStops.Add(new GradientStop(Color.FromRgb(158, 210, 245), 1.0));
                dc.DrawRectangle(skyBg, null, new Rect(0, 0, canvasW, canvasH));

                double scale = Math.Min((canvasW - 40.0) / Math.Max(1.0, src.PixelWidth), (canvasH - 40.0) / Math.Max(1.0, src.PixelHeight));
                scale = Math.Min(1.0, scale);
                double dw = src.PixelWidth * scale;
                double dh = src.PixelHeight * scale;
                double dx = (canvasW - dw) / 2.0;
                double dy = (canvasH - dh) / 2.0;
                dc.DrawImage(src, new Rect(dx, dy, dw, dh));
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap(canvasW, canvasH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            return rtb;
        }

        public static void RenderShowcaseBundle(DesktopSnapshot snap, string assetsDir)
        {
            if (string.IsNullOrEmpty(assetsDir)) return;
            System.IO.Directory.CreateDirectory(assetsDir);

            // Build a 100% clean, zero-PII showcase snapshot so GitHub & QbitAI visuals never expose local user paths
            long nowMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
            AppSettings demoSettings = new AppSettings
            {
                glassOpacity = 26,
                uiSkin = "liquid",
                preferDesktopLaunch = true,
                workspaceDir = @"C:\Projects\distributed-kv",
                ollamaEndpoint = "http://127.0.0.1:11434",
                deepseekModel = "deepseek-chat"
            };
            DesktopSnapshot demoSnap = new DesktopSnapshot
            {
                generatedAtMs = nowMs,
                workspaceDir = @"C:\Projects\distributed-kv",
                gitBranch = "feat/lockfree-wal",
                startupEnabled = true,
                desktopShortcutExists = true,
                deepseekKeyConfigured = true,
                deepseekModeLabel = "CLI + 桌面双模就绪",
                settings = demoSettings,
                pluginStatus = new PluginInstallStatus
                {
                    antigravityInstalled = true,
                    claudeInstalled = true,
                    codexInstalled = true,
                    geminiInstalled = true,
                    summaryText = "已在 Antigravity / Claude / Codex / Gemini 激活 /agentdock 插件与 MCP 互读"
                }
            };
            demoSnap.gitChangedFiles.Add("src/lock/lease_manager.rs");
            demoSnap.gitChangedFiles.Add("src/wal/ring_buffer.rs");
            demoSnap.gitChangedFiles.Add("tests/linearizability_test.rs");

            demoSnap.engines.Add(new EngineTelemetry { id = "claude", name = "Claude", shortName = "Claude", available = true, cliAvailable = true, desktopAvailable = true, isRunning = true, activeModel = "claude-opus-4-6", version = "2.1.4", tokens5h = 728000L, windowBudget5h = 800000L, quotaPercent = 91, resetText = "1h 48m 后重置", burnTokensPerMin = 42000L, etaMinutesLeft = 2, paceLabel = "~42k/m · 约2m触顶", sessionsToday = 4, allTimeNetTokens = 21450000L, allTimeCachedTokens = 412000000L, allTimeSessions = 68 });
            demoSnap.engines.Add(new EngineTelemetry { id = "agy", name = "Antigravity", shortName = "AGY", available = true, cliAvailable = true, desktopAvailable = true, isRunning = true, activeModel = "gemini-3-pro", version = "IDE", tokens5h = 312000L, windowBudget5h = 1200000L, quotaPercent = 26, resetText = "3h 50m 后重置", burnTokensPerMin = 4200L, etaMinutesLeft = 211, paceLabel = "~4.2k/m", sessionsToday = 3, allTimeNetTokens = 14800000L, allTimeCachedTokens = 195000000L, allTimeSessions = 42 });
            demoSnap.engines.Add(new EngineTelemetry { id = "codex", name = "Codex / ChatGPT", shortName = "Codex", available = true, cliAvailable = true, desktopAvailable = true, isRunning = false, activeModel = "gpt-5.3-codex", version = "0.171.0", tokens5h = 180000L, windowBudget5h = 1000000L, quotaPercent = 18, resetText = "4h 12m 后重置", sessionsToday = 2, allTimeNetTokens = 9600000L, allTimeCachedTokens = 148000000L, allTimeSessions = 29 });
            demoSnap.engines.Add(new EngineTelemetry { id = "gemini", name = "Gemini", shortName = "Gemini", available = true, cliAvailable = true, desktopAvailable = true, isRunning = false, activeModel = "gemini-2.5-pro", version = "0.70.0", tokens5h = 0L, windowBudget5h = 1500000L, quotaPercent = 0, resetText = "5h 窗口满血空闲", sessionsToday = 1, allTimeNetTokens = 2400000L, allTimeCachedTokens = 12000000L, allTimeSessions = 9 });
            demoSnap.engines.Add(new EngineTelemetry { id = "deepseek", name = "DeepSeek", shortName = "DeepSeek", available = true, cliAvailable = true, desktopAvailable = true, isRunning = false, activeModel = "deepseek-chat · CLI+桌面", version = "V3/R1", tokens5h = 145000L, windowBudget5h = 3000000L, quotaPercent = 5, resetText = "4h 40m 后重置", sessionsToday = 2, allTimeNetTokens = 6200000L, allTimeCachedTokens = 18000000L, allTimeSessions = 16 });

            demoSnap.ledger = new UsageLedger
            {
                todayNetTokens = 1280000L,
                todayCachedTokens = 8420000L,
                todayGrossTokens = 102900000L,
                todaySessions = 5,
                weekNetTokens = 54450000L,
                weekGrossTokens = 348100000L,
                monthGrossTokens = 348100000L,
                allTimeInputTokens = 20870000L,
                allTimeOutputTokens = 2410000L,
                allTimeNetTokens = 23280000L,
                allTimeCachedTokens = 324820000L,
                allTimeGrossTokens = 348100000L,
                allTimeSessions = 164,
                allTimeRequests = 1785,
                activeDays14d = 4,
                estimatedApiCostUsd = 177.61,
                estimatedCacheSavedUsd = 877.01
            };
            string[] dayNames = new string[] { "11/23", "11/24", "11/25", "11/26", "11/27", "11/28", "今日" };
            long[] dayNets = new long[] { 6200000L, 11400000L, 9800000L, 7100000L, 8450000L, 10220000L, 1280000L };
            long[] dayCaches = new long[] { 82000000L, 165000000L, 142000000L, 118000000L, 129000000L, 140580000L, 8420000L };
            for (int d = 0; d < 7; d++)
            {
                demoSnap.ledger.last7Days.Add(new DailyUsageBucket { date = dayNames[d], shortLabel = dayNames[d], netTokens = dayNets[d], cachedTokens = dayCaches[d] });
            }
            long[] day14Gross = new long[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 89200000L, 38000000L, 118000000L, 102900000L };
            for (int d = 0; d < 14; d++)
            {
                demoSnap.ledger.last14Days.Add(new DailyUsageBucket
                {
                    date = DateTime.Now.Date.AddDays(-13 + d).ToString("yyyy-MM-dd"),
                    shortLabel = d == 13 ? "今日" : DateTime.Now.Date.AddDays(-13 + d).ToString("MM/dd"),
                    netTokens = day14Gross[d] / 10L,
                    cachedTokens = day14Gross[d] - (day14Gross[d] / 10L)
                });
            }

            SessionSummary s1 = new SessionSummary
            {
                id = "claude:demo-kv-lease-01",
                engine = "claude",
                title = "修复 Raft 租约分布式锁死锁与 RingBuffer 无锁冲刷竞态",
                cwd = @"C:\Projects\distributed-kv",
                model = "claude-opus-4-6",
                updatedUnixMs = nowMs - 45000L,
                updatedIso = DateTime.UtcNow.AddSeconds(-45).ToString("o"),
                messageCount = 34,
                totalTokens = 728000L,
                preview = "已定位 lease_manager.rs 读写锁重入通道，正将 WAL 提交替换为双缓冲异步落盘。"
            };
            s1.touchedFiles.Add(@"C:\Projects\distributed-kv\src\lock\lease_manager.rs");
            s1.touchedFiles.Add(@"C:\Projects\distributed-kv\src\wal\ring_buffer.rs");
            s1.touchedFiles.Add(@"C:\Projects\distributed-kv\tests\linearizability_test.rs");
            s1.keyMilestones.Add("重构分布式租约锁，禁止在持锁临界区触发同步网络续期");
            s1.keyMilestones.Add("改用 RingBuffer 无锁提交并保持 Jepsen 线性一致性测试全绿");
            s1.recentMessages.Add(new SessionMessage { role = "user", text = "先把 lease_manager.rs 里的死锁通道去掉，保证高并发下吞吐提到 40k/s，顺便补全边界单测。", timestamp = "23:41" });
            s1.recentMessages.Add(new SessionMessage { role = "assistant", text = "已将 `flush_sync()` 拆分为 `RingBuffer::swap_buffers()` 双缓冲异步通道，目前还剩 `tests/linearizability_test.rs` 最后 2 个超时边界待补齐；由于当前 5h 窗口接近 91%，可随时切流至 Gemini 或 Codex 原地续跑。", timestamp = "23:44" });

            SessionSummary s2 = new SessionSummary
            {
                id = "agy:demo-mcp-bridge-02",
                engine = "agy",
                title = "为 AgentDock 接入 /agentdock MCP 协议与目录隔离索引",
                cwd = @"C:\Projects\agent-dock",
                model = "gemini-3-pro",
                updatedUnixMs = nowMs - 480000L,
                updatedIso = DateTime.UtcNow.AddMinutes(-8).ToString("o"),
                messageCount = 18,
                totalTokens = 312000L,
                preview = "完成 1.5s 头尾断点索引与 JSON-RPC 2.0 跨端上下文提取。"
            };
            s2.touchedFiles.Add(@"C:\Projects\agent-dock\src\TelemetryScanner.cs");
            s2.touchedFiles.Add(@"C:\Projects\agent-dock\src\McpServer.cs");
            s2.keyMilestones.Add("按项目目录与 session_id 严格隔离跨工具读取");
            s2.recentMessages.Add(new SessionMessage { role = "user", text = "优化超大 JSONL 日志读取速度，保持冷查询在 2 秒以内。", timestamp = "23:32" });
            s2.recentMessages.Add(new SessionMessage { role = "assistant", text = "已为超过 512KB 的历史日志接入 Head+Tail Seek，全引擎冷启动查询已降至 1.5 秒以内。", timestamp = "23:36" });

            SessionSummary s3 = new SessionSummary
            {
                id = "codex:demo-sandbox-03",
                engine = "codex",
                title = "补充 Win32 DWM 高分屏边框对齐与 RegisterHotKey 单测",
                cwd = @"C:\Projects\distributed-kv",
                model = "gpt-5.3-codex",
                updatedUnixMs = nowMs - 1500000L,
                updatedIso = DateTime.UtcNow.AddMinutes(-25).ToString("o"),
                messageCount = 12,
                totalTokens = 180000L,
                preview = "验证了 150% DPI 缩放下无边框窗口像素对齐与热键卸载。"
            };
            s3.touchedFiles.Add(@"C:\Projects\distributed-kv\tests\hotkey_dpi_test.ps1");

            demoSnap.sessions.Add(s1);
            demoSnap.sessions.Add(s2);
            demoSnap.sessions.Add(s3);

            // 1. Render updated standalone PNGs (zero PII!)
            WpfDockWindow.RenderPreviewPngs(demoSnap, System.IO.Path.Combine(assetsDir, "preview-island.png"), System.IO.Path.Combine(assetsDir, "preview-flyout.png"));
            RenderStudioPreviewPng(demoSnap, "handoff", 26, System.IO.Path.Combine(assetsDir, "preview-crystal-studio.png"));
            RenderStudioPreviewPng(demoSnap, "engines", 26, System.IO.Path.Combine(assetsDir, "preview-engines.png"));

            // Also render showcase Collab (AgentSync + Pocket QR) PNG safely with synthetic non-real LAN URL
            WpfStudioWindow wCollab = new WpfStudioWindow(demoSettings);
            wCollab._view = "collab";
            wCollab._syncCache = new SyncReport
            {
                workspaceDir = @"C:\Projects\distributed-kv",
                primaryRuleFile = "AGENTS.md",
                primaryRuleHash = "7c3a9f12",
                statusMessage = "主规则 AGENTS.md (7c3a9f12) · 4/4 规则端已对齐 · 共 4 个 MCP 服务"
            };
            wCollab._syncCache.ruleTargets.Add(new SyncRuleTarget { fileName = "AGENTS.md", engineLabel = "通用 / Codex / AGY", exists = true, bytes = 2480, shaShort = "7c3a9f12", inSync = true });
            wCollab._syncCache.ruleTargets.Add(new SyncRuleTarget { fileName = "CLAUDE.md", engineLabel = "Claude Code", exists = true, bytes = 2480, shaShort = "7c3a9f12", inSync = true });
            wCollab._syncCache.ruleTargets.Add(new SyncRuleTarget { fileName = "GEMINI.md", engineLabel = "Gemini CLI", exists = true, bytes = 2480, shaShort = "7c3a9f12", inSync = true });
            wCollab._syncCache.ruleTargets.Add(new SyncRuleTarget { fileName = ".cursorrules", engineLabel = "Cursor", exists = true, bytes = 2480, shaShort = "7c3a9f12", inSync = true });
            string demoLanUrl = "http://192.168.1.88:54321/#token=demo_readonly_token";
            wCollab.LanGatewayCallback = delegate
            {
                return new Dictionary<string, object>
                {
                    { "enabled", true },
                    { "ip", "192.168.1.88" },
                    { "port", 54321 },
                    { "url", demoLanUrl },
                    { "qr", QrEncoder.Encode(demoLanUrl) }
                };
            };
            wCollab.UpdateSnapshot(demoSnap);
            wCollab._shellRoot.Width = 1140;
            wCollab._shellRoot.Height = 665;
            wCollab.StepPhysics(new Point(460, 180));
            wCollab.Content = null;
            WpfDockWindow.SaveElementOverWallpaperPng(wCollab._shellRoot, System.IO.Path.Combine(assetsDir, "preview-collab.png"), 28);

            // 2. Build 5-frame animated walkthrough GIF (Island -> Flyout -> Handoff -> 14d Report -> AgentSync & Mobile QR)
            List<BitmapSource> rawFrames = new List<BitmapSource>();
            WpfDockWindow d1 = new WpfDockWindow(demoSettings, false);
            d1.UpdateSnapshot(demoSnap);
            d1.StepPhysics(new Point(180, 18));
            d1.Content = null;
            rawFrames.Add(WpfDockWindow.RenderElementOverWallpaperBitmap(d1.ShellVisualElement, 24, 1.35));
            d1.Close();

            WpfDockWindow d2 = new WpfDockWindow(demoSettings, true);
            d2.UpdateSnapshot(demoSnap);
            d2.StepPhysics(new Point(195, 110));
            d2.Content = null;
            rawFrames.Add(WpfDockWindow.RenderElementOverWallpaperBitmap(d2.ShellVisualElement, 22, 1.15));
            d2.Close();

            WpfStudioWindow w1 = new WpfStudioWindow(demoSettings);
            w1._view = "handoff";
            w1.UpdateSnapshot(demoSnap);
            w1._shellRoot.Width = 1140;
            w1._shellRoot.Height = 665;
            w1.StepPhysics(new Point(460, 180));
            w1.Content = null;
            rawFrames.Add(WpfDockWindow.RenderElementOverWallpaperBitmap(w1._shellRoot, 18, 0.85));
            w1.Close();

            WpfStudioWindow w2 = new WpfStudioWindow(demoSettings);
            w2._view = "engines";
            w2.UpdateSnapshot(demoSnap);
            w2._shellRoot.Width = 1140;
            w2._shellRoot.Height = 665;
            w2.StepPhysics(new Point(460, 180));
            w2.Content = null;
            rawFrames.Add(WpfDockWindow.RenderElementOverWallpaperBitmap(w2._shellRoot, 18, 0.85));
            w2.Close();

            rawFrames.Add(WpfDockWindow.RenderElementOverWallpaperBitmap(wCollab._shellRoot, 18, 0.85));
            wCollab.Close();

            List<byte[]> singleFrameGifs = new List<byte[]>();
            for (int f = 0; f < rawFrames.Count; f++)
            {
                BitmapSource frameBmp = CenterFrameIntoUniformCanvas(rawFrames[f], 960, 580);
                GifBitmapEncoder singleEnc = new GifBitmapEncoder();
                singleEnc.Frames.Add(BitmapFrame.Create(frameBmp));
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
                {
                    singleEnc.Save(ms);
                    singleFrameGifs.Add(ms.ToArray());
                }
            }
            string gifPath = System.IO.Path.Combine(assetsDir, "demo-agentdock.gif");
            WriteAnimatedLoopingGif89a(gifPath, singleFrameGifs, 160);
        }

        // Assembles independent single-frame GIFs into a standard GIF89a infinite-loop animation with per-frame LCT palettes
        private static void WriteAnimatedLoopingGif89a(string outPath, List<byte[]> frames, ushort delayCentiseconds)
        {
            if (frames == null || frames.Count == 0) return;
            using (System.IO.FileStream fs = System.IO.File.Create(outPath))
            {
                byte[] f0 = frames[0];
                int gct0Flag = (f0[10] & 0x80) != 0 ? (3 * (1 << ((f0[10] & 7) + 1))) : 0;
                byte[] hdr = new byte[13];
                Array.Copy(f0, 0, hdr, 0, 13);
                hdr[3] = (byte)'8'; hdr[4] = (byte)'9'; hdr[5] = (byte)'a';
                fs.Write(hdr, 0, 13);
                if (gct0Flag > 0) fs.Write(f0, 13, gct0Flag);

                // NETSCAPE2.0 infinite loop extension
                byte[] netscape = new byte[] {
                    0x21, 0xFF, 0x0B,
                    (byte)'N',(byte)'E',(byte)'T',(byte)'S',(byte)'C',(byte)'A',(byte)'P',(byte)'E',(byte)'2',(byte)'.',(byte)'0',
                    0x03, 0x01, 0x00, 0x00, 0x00
                };
                fs.Write(netscape, 0, netscape.Length);

                for (int i = 0; i < frames.Count; i++)
                {
                    byte[] bf = frames[i];
                    byte packed = bf[10];
                    bool hasGct = (packed & 0x80) != 0;
                    int gctSizeExp = packed & 7;
                    int gctLen = hasGct ? (3 * (1 << (gctSizeExp + 1))) : 0;

                    int pos = 13 + gctLen;
                    while (pos < bf.Length && bf[pos] == 0x21)
                    {
                        pos += 2;
                        while (pos < bf.Length && bf[pos] != 0)
                        {
                            pos += 1 + bf[pos];
                        }
                        pos++;
                    }
                    if (pos + 10 >= bf.Length || bf[pos] != 0x2C) continue;

                    // Write GCE with 1.6s delay
                    byte[] gce = new byte[] {
                        0x21, 0xF9, 0x04, 0x04,
                        (byte)(delayCentiseconds & 0xFF), (byte)(delayCentiseconds >> 8),
                        0x00, 0x00
                    };
                    fs.Write(gce, 0, gce.Length);

                    byte[] imgDesc = new byte[10];
                    Array.Copy(bf, pos, imgDesc, 0, 10);
                    bool hasLct = (imgDesc[9] & 0x80) != 0;
                    if (!hasLct && hasGct)
                    {
                        imgDesc[9] = (byte)(imgDesc[9] | 0x80 | gctSizeExp);
                        fs.Write(imgDesc, 0, 10);
                        fs.Write(bf, 13, gctLen);
                    }
                    else
                    {
                        fs.Write(imgDesc, 0, 10);
                    }
                    int dataStart = pos + 10;
                    int dataEnd = bf.Length - 1; // exclude trailing 0x3B
                    if (dataEnd > dataStart) fs.Write(bf, dataStart, dataEnd - dataStart);
                }
                fs.WriteByte(0x3B);
            }
        }
    }
}
