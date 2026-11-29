using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace AgentDock
{
    public class WpfDockWindow : Window
    {
        private class TrackedPill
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

        private DesktopSnapshot _snapshot;
        private bool _expanded;
        private string _skin = "liquid";
        private int _glassOpacity = 26;
        private int _selectedSessionIndex;

        private readonly Border _shellRoot;
        private readonly RadialGradientBrush _shellRimBrush;
        private readonly RadialGradientBrush _shellGlareBrush;
        private readonly StackPanel _mainStack;
        private readonly StackPanel _islandEnginesPanel;
        private readonly TextBlock _expandBtnLabel;
        private readonly Path _expandChevron;
        private readonly StackPanel _flyoutPanel;
        private readonly List<TrackedPill> _trackedPills = new List<TrackedPill>();
        private ImageSource _iconSource;

        private Point _smoothCursor = new Point(190, 20);
        private double _cursorVx;
        private double _cursorVy;
        private bool _renderingHooked;

        public event Action OpenDashboardRequested;
        public event Action QuickHandoffCopyRequested;
        public event Action<string, string> QuickLaunchTargetRequested;
        public event Action HideRequested;
        public event Action<int, int> PositionSaved;

        public bool IsExpanded
        {
            get { return _expanded; }
        }

        public WpfDockWindow(AppSettings settings, bool startExpanded)
        {
            Title = "AgentDock Bar";
            DwmGlassHelper.ConfigureCrystalWindow(this, false);
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Topmost = settings == null || settings.dockTopMost;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = SansFont;

            _expanded = startExpanded;
            if (settings != null)
            {
                _skin = settings.uiSkin == "minimal" ? "minimal" : "liquid";
                _glassOpacity = Math.Max(8, Math.Min(98, settings.glassOpacity > 0 ? settings.glassOpacity : 26));
            }
            _iconSource = LoadAppIconSource();

            _shellRimBrush = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(120, 14),
                GradientOrigin = new Point(120, 14),
                RadiusX = 220,
                RadiusY = 220
            };
            _shellRimBrush.GradientStops.Add(new GradientStop(Color.FromArgb(235, 255, 255, 255), 0.0));
            _shellRimBrush.GradientStops.Add(new GradientStop(Color.FromArgb(120, 186, 230, 253), 0.28));
            _shellRimBrush.GradientStops.Add(new GradientStop(Color.FromArgb(42, 255, 255, 255), 1.0));

            _shellGlareBrush = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(120, 14),
                GradientOrigin = new Point(120, 14),
                RadiusX = 160,
                RadiusY = 120
            };
            _shellGlareBrush.GradientStops.Add(new GradientStop(Color.FromArgb(34, 255, 255, 255), 0.0));
            _shellGlareBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));

            _mainStack = new StackPanel { Orientation = Orientation.Vertical };

            // Top Compact Bar Row (Zero heavy background board — floats directly on DWM Desktop Blur!)
            Border topBar = new Border
            {
                Padding = new Thickness(12, 7, 10, 7),
                Background = Brushes.Transparent
            };
            topBar.MouseLeftButtonDown += OnTopBarMouseLeftButtonDown;

            StackPanel barRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (_iconSource != null)
            {
                Image img = new Image
                {
                    Source = _iconSource,
                    Width = 22,
                    Height = 20,
                    Margin = new Thickness(0, 0, 9, 0),
                    Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                barRow.Children.Add(img);
            }

            _islandEnginesPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            barRow.Children.Add(_islandEnginesPanel);

            barRow.Children.Add(new Border
            {
                Width = 1,
                Height = 14,
                Margin = new Thickness(9, 0, 9, 0),
                Background = new SolidColorBrush(Color.FromArgb(45, 255, 255, 255))
            });

            Button copyBtn = MakeSheerPillButton(
                MakeStrokeIcon("M5 9.5H3.8C3.08 9.5 2.5 8.92 2.5 8.2V3.8C2.5 3.08 3.08 2.5 3.8 2.5H8.2C8.92 2.5 9.5 3.08 9.5 3.8V5 M6.8 6.5H11.2C11.92 6.5 12.5 7.08 12.5 7.8V12.2C12.5 12.92 11.92 13.5 11.2 13.5H6.8C6.08 13.5 5.5 12.92 5.5 12.2V7.8C5.5 7.08 6.08 6.5 6.8 6.5Z", 12.5, Colors.White),
                new Thickness(7, 4.5, 7, 4.5),
                false
            );
            copyBtn.ToolTip = "一键复制脱敏交接简报";
            copyBtn.Margin = new Thickness(0, 0, 5, 0);
            copyBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                if (QuickHandoffCopyRequested != null) QuickHandoffCopyRequested();
            };
            barRow.Children.Add(copyBtn);

            Button openWinBtn = MakeSheerPillButton(
                new TextBlock { Text = "主界面", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
                new Thickness(9, 4.5, 9, 4.5),
                false
            );
            openWinBtn.Margin = new Thickness(0, 0, 5, 0);
            openWinBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                if (OpenDashboardRequested != null) OpenDashboardRequested();
            };
            barRow.Children.Add(openWinBtn);

            StackPanel toggleInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _expandBtnLabel = new TextBlock
            {
                Text = _expanded ? "收起" : "展开",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 4, 0)
            };
            _expandChevron = MakeStrokeIcon(
                _expanded ? "M3.5 9.5L7.5 5.5L11.5 9.5" : "M3.5 5.5L7.5 9.5L11.5 5.5",
                9.5,
                Colors.White
            );
            toggleInner.Children.Add(_expandBtnLabel);
            toggleInner.Children.Add(_expandChevron);

            Button expandBtn = MakeSheerPillButton(toggleInner, new Thickness(9.5, 4.5, 8, 4.5), true);
            expandBtn.ToolTip = "展开/收起控制中心 (全局快捷键 Alt+Shift+A)";
            expandBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                SetExpanded(!_expanded);
            };
            barRow.Children.Add(expandBtn);

            topBar.Child = barRow;
            _mainStack.Children.Add(topBar);

            // Expandable Section (Seamless part of the exact same sheer DWM glass pane — NO second backing board!)
            _flyoutPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed
            };
            _mainStack.Children.Add(_flyoutPanel);

            Grid layers = new Grid();
            layers.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = _shellGlareBrush,
                IsHitTestVisible = false
            });
            layers.Children.Add(_mainStack);

            _shellRoot = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Child = layers
            };
            Content = _shellRoot;

            ApplyShellMaterial();
            RebuildVisuals();

            Loaded += delegate { SyncRenderLoop(); };
            Unloaded += delegate { HookRenderLoop(false); };
            IsVisibleChanged += delegate { SyncRenderLoop(); };

            Rect work = SystemParameters.WorkArea;
            double estW = 440;
            if (settings != null && settings.dockX >= work.Left && settings.dockX <= work.Right - 220
                && settings.dockY >= work.Top && settings.dockY <= work.Bottom - 80)
            {
                Left = settings.dockX;
                Top = settings.dockY;
            }
            else
            {
                Left = work.Left + (work.Width - estW) / 2.0;
                Top = work.Top + 8;
            }
        }

        private bool IsLiquidSkin
        {
            get { return _skin == "liquid"; }
        }

        private void ApplyShellMaterial()
        {
            // Convert glassOpacity percentage [8..98] into sheer smoked crystal alpha [20..250]
            int pct = IsLiquidSkin ? _glassOpacity : Math.Max(_glassOpacity, 88);
            byte alpha = (byte)Math.Max(18, Math.Min(248, (int)Math.Round(pct * 2.55)));
            _shellRoot.Background = new SolidColorBrush(Color.FromArgb(alpha, 12, 15, 22));
            _shellRoot.BorderBrush = IsLiquidSkin
                ? (Brush)_shellRimBrush
                : (Brush)new SolidColorBrush(Color.FromArgb(52, 255, 255, 255));
            _shellGlareBrush.Opacity = IsLiquidSkin ? 0.85 : 0.0;
        }

        private void SyncRenderLoop()
        {
            HookRenderLoop(IsVisible && IsLiquidSkin);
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
            if (!IsVisible || !IsLiquidSkin) return;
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
            _cursorVx = (_cursorVx + (winPt.X - _smoothCursor.X) * 0.26) * 0.68;
            _cursorVy = (_cursorVy + (winPt.Y - _smoothCursor.Y) * 0.26) * 0.68;
            _smoothCursor.X += _cursorVx;
            _smoothCursor.Y += _cursorVy;

            _shellRimBrush.Center = _smoothCursor;
            _shellRimBrush.GradientOrigin = _smoothCursor;
            _shellGlareBrush.Center = _smoothCursor;
            _shellGlareBrush.GradientOrigin = _smoothCursor;

            for (int i = 0; i < _trackedPills.Count; i++)
            {
                TrackedPill tp = _trackedPills[i];
                if (tp.Box == null || !tp.Box.IsVisible) continue;
                try
                {
                    Point lp = TranslatePoint(_smoothCursor, tp.Box);
                    tp.RimBrush.Center = lp;
                    tp.RimBrush.GradientOrigin = lp;
                }
                catch { }

                double targetS = tp.IsPressed ? 0.93 : 1.0;
                tp.VelScale = (tp.VelScale + (targetS - tp.CurScale) * 0.32) * 0.62;
                tp.CurScale += tp.VelScale;
                tp.ScaleTf.ScaleX = tp.CurScale;
                tp.ScaleTf.ScaleY = tp.CurScale;
            }
        }

        private Button MakeSheerPillButton(UIElement content, Thickness pad, bool accent)
        {
            RadialGradientBrush rim = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(30, 8),
                GradientOrigin = new Point(30, 8),
                RadiusX = 75,
                RadiusY = 75
            };
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(220, 255, 255, 255), 0.0));
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(45, 255, 255, 255), 1.0));

            ScaleTransform st = new ScaleTransform(1.0, 1.0);
            Border box = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = pad,
                Background = new SolidColorBrush(accent
                    ? Color.FromArgb(175, 37, 99, 235)
                    : Color.FromArgb(26, 255, 255, 255)),
                BorderBrush = rim,
                BorderThickness = new Thickness(0.9),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = st,
                Child = content
            };

            TrackedPill tp = new TrackedPill { Box = box, RimBrush = rim, ScaleTf = st };
            _trackedPills.Add(tp);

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
                tp.IsPressed = true;
                if (!IsLiquidSkin) { st.ScaleX = 0.95; st.ScaleY = 0.95; }
            };
            btn.PreviewMouseLeftButtonUp += delegate
            {
                tp.IsPressed = false;
                tp.VelScale += 0.065;
                if (!IsLiquidSkin) { st.ScaleX = 1.0; st.ScaleY = 1.0; }
            };
            btn.MouseLeave += delegate
            {
                tp.IsPressed = false;
                if (!IsLiquidSkin) { st.ScaleX = 1.0; st.ScaleY = 1.0; }
            };

            return btn;
        }

        private static Path MakeStrokeIcon(string miniPathData, double size, Color strokeColor)
        {
            return new Path
            {
                Data = Geometry.Parse(miniPathData),
                Stroke = new SolidColorBrush(strokeColor),
                StrokeThickness = 1.45,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform,
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public void SetExpanded(bool expanded)
        {
            _expanded = expanded;
            _expandBtnLabel.Text = _expanded ? "收起" : "展开";
            _expandChevron.Data = Geometry.Parse(_expanded ? "M3.5 9.5L7.5 5.5L11.5 9.5" : "M3.5 5.5L7.5 9.5L11.5 5.5");
            _flyoutPanel.Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateSnapshot(DesktopSnapshot snap)
        {
            _snapshot = snap;
            if (snap != null && snap.settings != null)
            {
                Topmost = snap.settings.dockTopMost;
                _skin = snap.settings.uiSkin == "minimal" ? "minimal" : "liquid";
                _glassOpacity = Math.Max(8, Math.Min(98, snap.settings.glassOpacity > 0 ? snap.settings.glassOpacity : 26));
                ApplyShellMaterial();
                SyncRenderLoop();
            }
            RebuildVisuals();
        }

        private void OnTopBarMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                SetExpanded(!_expanded);
                e.Handled = true;
                return;
            }
            try
            {
                DragMove();
                if (PositionSaved != null)
                {
                    PositionSaved((int)Math.Round(Left), (int)Math.Round(Top));
                }
            }
            catch { }
        }

        private static string FormatTokensShort(long n)
        {
            if (n <= 0) return "0";
            if (n >= 1000000L) return string.Format("{0:0.00}M", n / 1000000.0);
            if (n >= 1000L) return string.Format("{0:0.0}K", n / 1000.0);
            return n.ToString();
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

        private List<EngineTelemetry> GetEffectiveEngines()
        {
            if (_snapshot != null && _snapshot.engines != null && _snapshot.engines.Count > 0)
            {
                return _snapshot.engines;
            }
            return new List<EngineTelemetry>
            {
                new EngineTelemetry { id = "agy", name = "Antigravity", shortName = "AGY", available = true },
                new EngineTelemetry { id = "claude", name = "Claude Code", shortName = "Claude", available = true },
                new EngineTelemetry { id = "codex", name = "Codex CLI", shortName = "Codex", available = true },
                new EngineTelemetry { id = "gemini", name = "Gemini CLI", shortName = "Gemini", available = true },
                new EngineTelemetry { id = "deepseek", name = "DeepSeek", shortName = "DeepSeek", available = true }
            };
        }

        private void RebuildVisuals()
        {
            if (_trackedPills.Count > 3)
            {
                _trackedPills.RemoveRange(3, _trackedPills.Count - 3);
            }

            List<EngineTelemetry> engines = GetEffectiveEngines();

            _islandEnginesPanel.Children.Clear();
            for (int i = 0; i < engines.Count && i < 5; i++)
            {
                EngineTelemetry eng = engines[i];
                string compactLabel = eng.id == "deepseek" ? "DS" : (eng.shortName ?? eng.id);
                Border item = new Border
                {
                    Padding = new Thickness(5.5, 3, 5.5, 3),
                    Margin = new Thickness(0, 0, i < engines.Count - 1 ? 2 : 0, 0),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand
                };
                item.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    SetExpanded(!_expanded);
                };

                StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(new Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Margin = new Thickness(0, 0, 4.5, 0),
                    Fill = new SolidColorBrush(!eng.available
                        ? Color.FromArgb(110, 161, 161, 170)
                        : (eng.isRunning ? Color.FromRgb(52, 211, 153) : Color.FromArgb(160, 212, 212, 216)))
                });
                row.Children.Add(new TextBlock
                {
                    Text = compactLabel,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White,
                    Margin = new Thickness(0, 0, 3.5, 0)
                });
                row.Children.Add(new TextBlock
                {
                    Text = !eng.available ? "--" : string.Format("{0}%", eng.quotaPercent),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(eng.quotaPercent >= 85
                        ? Color.FromRgb(253, 224, 71)
                        : Color.FromArgb(215, 244, 244, 245))
                });
                item.Child = row;
                _islandEnginesPanel.Children.Add(item);
            }

            // Dynamic Island Proactive Handoff Alert Pill when >= 85% OR burn-rate ETA <= 25 min!
            EngineTelemetry hotEng = null;
            EngineTelemetry coolBest = null;
            for (int i = 0; i < engines.Count; i++)
            {
                bool isHot = engines[i].quotaPercent >= 85
                    || (engines[i].burnTokensPerMin >= 1000L && engines[i].etaMinutesLeft > 0 && engines[i].etaMinutesLeft <= 25);
                if (engines[i].available && isHot && (hotEng == null || engines[i].quotaPercent > hotEng.quotaPercent))
                {
                    hotEng = engines[i];
                }
                if (engines[i].available && engines[i].quotaPercent < 70 && (coolBest == null || engines[i].quotaPercent < coolBest.quotaPercent))
                {
                    coolBest = engines[i];
                }
            }
            if (hotEng != null && coolBest != null && hotEng.id != coolBest.id)
            {
                string bestTargetId = coolBest.id;
                string paceNote = !string.IsNullOrEmpty(hotEng.paceLabel) ? (" · " + hotEng.paceLabel) : "";
                Border alertPill = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 2.5, 7, 2.5),
                    Margin = new Thickness(4, 0, 2, 0),
                    Background = new SolidColorBrush(Color.FromArgb(62, 245, 158, 11)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(165, 253, 224, 71)),
                    BorderThickness = new Thickness(0.8),
                    Cursor = Cursors.Hand,
                    ToolTip = string.Format("{0} 已达 {1}%{2}，点击一键无损切换至 {3} 接力 (快捷键 Alt+Shift+A)", hotEng.shortName, hotEng.quotaPercent, paceNote, coolBest.shortName),
                    Child = new TextBlock
                    {
                        Text = "⚡ 切" + coolBest.shortName,
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush(Color.FromRgb(254, 240, 138))
                    }
                };
                alertPill.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    if (QuickLaunchTargetRequested != null) QuickLaunchTargetRequested(bestTargetId, CurrentSelectedSessionId);
                };
                _islandEnginesPanel.Children.Add(alertPill);
            }

            // Expanded sheer divider rows (NO inner opaque card backgrounds!)
            _flyoutPanel.Children.Clear();
            _flyoutPanel.Children.Add(MakeHairline());

            for (int i = 0; i < engines.Count && i < 5; i++)
            {
                _flyoutPanel.Children.Add(BuildSheerEngineRow(engines[i]));
                _flyoutPanel.Children.Add(MakeHairline());
            }

            List<SessionSummary> sessions = (_snapshot != null && _snapshot.sessions != null)
                ? _snapshot.sessions
                : new List<SessionSummary>();
            if (_selectedSessionIndex >= sessions.Count) _selectedSessionIndex = 0;
            SessionSummary activeSess = sessions.Count > 0 ? sessions[_selectedSessionIndex] : null;
            string activeSessId = activeSess != null ? activeSess.id : "";

            StackPanel foot = new StackPanel { Margin = new Thickness(14, 9, 14, 11) };

            if (_snapshot != null && _snapshot.ledger != null)
            {
                UsageLedger lg = _snapshot.ledger;
                Border ledgerRow = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 8),
                    Background = new SolidColorBrush(Color.FromArgb(24, 15, 23, 42)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                    BorderThickness = new Thickness(0.8)
                };
                StackPanel lgStack = new StackPanel();

                DockPanel topHead = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                StackPanel rightActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                rightActions.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} 请求 · ~${1:0.00}", lg.allTimeRequests, lg.estimatedApiCostUsd),
                    FontFamily = MonoFont,
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromRgb(110, 231, 183)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                });
                Button copyRptBtn = MakeSheerPillButton(
                    new TextBlock { Text = "战报", FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
                    new Thickness(6, 2, 6, 2),
                    false
                );
                copyRptBtn.ToolTip = "一键复制消费战报到剪贴板";
                copyRptBtn.Click += delegate(object s, RoutedEventArgs e)
                {
                    e.Handled = true;
                    try { Clipboard.SetText(TelemetryScanner.BuildUsageReportText(_snapshot)); } catch { }
                };
                rightActions.Children.Add(copyRptBtn);
                DockPanel.SetDock(rightActions, Dock.Right);
                topHead.Children.Add(rightActions);

                StackPanel heroSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
                heroSp.Children.Add(new TextBlock
                {
                    Text = FormatTokensShort(lg.allTimeGrossTokens),
                    FontSize = 15,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White
                });
                heroSp.Children.Add(new TextBlock
                {
                    Text = " tokens",
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromArgb(185, 228, 228, 231)),
                    Margin = new Thickness(3, 0, 0, 1.5)
                });
                topHead.Children.Add(heroSp);
                lgStack.Children.Add(topHead);

                if (lg.last14Days != null && lg.last14Days.Count > 0)
                {
                    long max14 = 1;
                    for (int d = 0; d < lg.last14Days.Count; d++)
                    {
                        long t = lg.last14Days[d].netTokens + lg.last14Days[d].cachedTokens;
                        if (t > max14) max14 = t;
                    }
                    Grid spark = new Grid { Height = 20, Margin = new Thickness(0, 0, 0, 6) };
                    for (int d = 0; d < lg.last14Days.Count; d++)
                    {
                        spark.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                        long t = lg.last14Days[d].netTokens + lg.last14Days[d].cachedTokens;
                        bool isToday = (d == lg.last14Days.Count - 1);
                        double bh = t <= 0 ? 2.0 : Math.Max(4.0, 18.0 * ((double)t / max14));
                        Border bar = new Border
                        {
                            Height = bh,
                            VerticalAlignment = VerticalAlignment.Bottom,
                            Margin = new Thickness(1.5, 0, 1.5, 0),
                            CornerRadius = new CornerRadius(2),
                            Background = new SolidColorBrush(isToday
                                ? Color.FromRgb(34, 211, 238)
                                : (t > 0 ? Color.FromArgb(230, 248, 250, 252) : Color.FromArgb(42, 255, 255, 255)))
                        };
                        Grid.SetColumn(bar, d);
                        spark.Children.Add(bar);
                    }
                    lgStack.Children.Add(spark);
                }

                Grid stats4 = new Grid();
                string[] lbl4 = new string[] { "今日", "近 7 天", "本月", "累计" };
                string[] val4 = new string[] { FormatTokensShort(lg.todayGrossTokens), FormatTokensShort(lg.weekGrossTokens), FormatTokensShort(lg.monthGrossTokens), FormatTokensShort(lg.allTimeGrossTokens) };
                for (int c = 0; c < 4; c++)
                {
                    stats4.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    StackPanel cell = new StackPanel();
                    cell.Children.Add(new TextBlock { Text = lbl4[c], FontSize = 9, Foreground = new SolidColorBrush(Color.FromArgb(165, 212, 212, 216)) });
                    cell.Children.Add(new TextBlock { Text = val4[c], FontFamily = MonoFont, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
                    Grid.SetColumn(cell, c);
                    stats4.Children.Add(cell);
                }
                lgStack.Children.Add(stats4);

                ledgerRow.Child = lgStack;
                foot.Children.Add(ledgerRow);
            }

            DockPanel sRow = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };

            Button hideBtn = MakeSheerPillButton(
                new TextBlock { Text = "隐藏状态条", FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromArgb(210, 228, 228, 231)) },
                new Thickness(7, 3, 7, 3),
                false
            );
            hideBtn.Click += delegate { if (HideRequested != null) HideRequested(); };
            DockPanel.SetDock(hideBtn, Dock.Right);
            sRow.Children.Add(hideBtn);

            if (sessions.Count > 1)
            {
                TextBlock nextTb = new TextBlock
                {
                    Text = string.Format("切换 ({0}/{1})", _selectedSessionIndex + 1, sessions.Count),
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(200, 212, 212, 216)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0),
                    Cursor = Cursors.Hand
                };
                nextTb.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    _selectedSessionIndex = (_selectedSessionIndex + 1) % sessions.Count;
                    RebuildVisuals();
                };
                DockPanel.SetDock(nextTb, Dock.Right);
                sRow.Children.Add(nextTb);
            }

            sRow.Children.Add(new TextBlock
            {
                Text = activeSess != null
                    ? string.Format("[{0}] {1}", activeSess.engine.ToUpperInvariant(), activeSess.title)
                    : "暂无近期本地会话",
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 8, 0)
            });
            foot.Children.Add(sRow);

            WrapPanel actions = new WrapPanel { Orientation = Orientation.Horizontal };
            Button copyPill = MakeSheerPillButton(
                new TextBlock { Text = "复制脱敏简报", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
                new Thickness(10, 4.5, 10, 4.5),
                true
            );
            copyPill.Margin = new Thickness(0, 0, 5, 0);
            copyPill.Click += delegate { if (QuickHandoffCopyRequested != null) QuickHandoffCopyRequested(); };
            actions.Children.Add(copyPill);

            for (int i = 0; i < engines.Count && i < 5; i++)
            {
                EngineTelemetry targetEng = engines[i];
                if (!targetEng.available) continue;
                string tid = targetEng.id;

                Button tBtn = MakeSheerPillButton(
                    new TextBlock { Text = "→ " + targetEng.shortName, FontSize = 11, FontWeight = FontWeights.Medium, Foreground = Brushes.White },
                    new Thickness(8.5, 4.5, 8.5, 4.5),
                    false
                );
                tBtn.Margin = new Thickness(0, 0, 4, 0);
                tBtn.Click += delegate
                {
                    if (QuickLaunchTargetRequested != null) QuickLaunchTargetRequested(tid, activeSessId);
                };
                actions.Children.Add(tBtn);
            }
            foot.Children.Add(actions);
            _flyoutPanel.Children.Add(foot);
        }

        private static Border MakeHairline()
        {
            return new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255))
            };
        }

        private UIElement BuildSheerEngineRow(EngineTelemetry eng)
        {
            Grid row = new Grid { Margin = new Thickness(14, 8, 14, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });

            StackPanel c0 = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel titleLine = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleLine.Children.Add(new Ellipse
            {
                Width = 6,
                Height = 6,
                Margin = new Thickness(0, 0, 6, 0),
                Fill = new SolidColorBrush(!eng.available
                    ? Color.FromArgb(110, 161, 161, 170)
                    : (eng.isRunning ? Color.FromRgb(52, 211, 153) : Color.FromArgb(165, 212, 212, 216)))
            });
            titleLine.Children.Add(new TextBlock
            {
                Text = eng.shortName ?? eng.name,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            });
            c0.Children.Add(titleLine);
            c0.Children.Add(new TextBlock
            {
                Text = !string.IsNullOrEmpty(eng.activeModel) ? eng.activeModel : (eng.version ?? "待命"),
                FontFamily = MonoFont,
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromArgb(185, 228, 228, 231)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(12, 1, 4, 0)
            });
            Grid.SetColumn(c0, 0);
            row.Children.Add(c0);

            StackPanel c1 = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0) };
            Grid trackWrap = new Grid { Height = 5 };
            trackWrap.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255))
            });
            int pct = Math.Min(100, Math.Max(0, eng.quotaPercent));
            if (eng.available && (pct > 0 || eng.isRunning))
            {
                double frac = Math.Max(0.04, pct / 100.0);
                trackWrap.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(2.5),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Width = 148.0 * frac,
                    Background = new SolidColorBrush(pct >= 85
                        ? Color.FromRgb(251, 191, 36)
                        : Color.FromRgb(96, 165, 250))
                });
            }
            c1.Children.Add(trackWrap);
            c1.Children.Add(new TextBlock
            {
                Text = string.Format("{0} / {1}", FormatTokensShort(eng.tokens5h), FormatTokensShort(eng.windowBudget5h)),
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromArgb(195, 228, 228, 231)),
                Margin = new Thickness(0, 3, 0, 0)
            });
            Grid.SetColumn(c1, 1);
            row.Children.Add(c1);

            StackPanel c2 = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            c2.Children.Add(new TextBlock
            {
                Text = !eng.available ? "--" : string.Format("{0}%", pct),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = new SolidColorBrush(pct >= 85
                    ? Color.FromRgb(253, 224, 71)
                    : Colors.White)
            });
            string rawRst = (eng.resetText ?? "").Replace("5h 窗口满血空闲", "满血").Replace(" 后重置", "");
            string subPace = (!string.IsNullOrEmpty(eng.paceLabel) && eng.paceLabel != "5h 已满")
                ? (string.IsNullOrEmpty(rawRst) ? eng.paceLabel : (eng.paceLabel + " · " + rawRst))
                : rawRst;
            c2.Children.Add(new TextBlock
            {
                Text = subPace,
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = new SolidColorBrush(Color.FromArgb(185, 228, 228, 231)),
                Margin = new Thickness(0, 1, 0, 0)
            });
            Grid.SetColumn(c2, 2);
            row.Children.Add(c2);

            return row;
        }

        public string CurrentSelectedSessionId
        {
            get
            {
                if (_snapshot != null && _snapshot.sessions != null && _snapshot.sessions.Count > 0)
                {
                    int idx = Math.Min(_selectedSessionIndex, _snapshot.sessions.Count - 1);
                    return _snapshot.sessions[idx].id;
                }
                return "";
            }
        }

        public Border ShellVisualElement
        {
            get { return _shellRoot; }
        }

        public static void RenderPreviewPngs(DesktopSnapshot snap, string collapsedPngPath, string expandedPngPath)
        {
            AppSettings s = snap != null && snap.settings != null ? snap.settings : new AppSettings();
            if (!string.IsNullOrEmpty(collapsedPngPath))
            {
                WpfDockWindow w1 = new WpfDockWindow(s, false);
                w1.UpdateSnapshot(snap);
                w1.StepPhysics(new Point(180, 18));
                w1.Content = null;
                SaveElementOverWallpaperPng(w1._shellRoot, collapsedPngPath, 24);
                w1.Close();
            }
            if (!string.IsNullOrEmpty(expandedPngPath))
            {
                WpfDockWindow w2 = new WpfDockWindow(s, true);
                w2.UpdateSnapshot(snap);
                w2.StepPhysics(new Point(195, 110));
                w2.Content = null;
                SaveElementOverWallpaperPng(w2._shellRoot, expandedPngPath, 28);
                w2.Close();
            }
        }

        // Composites the sheer transparent glass element over a realistic blurred sky-blue desktop backdrop!
        public static BitmapSource RenderElementOverWallpaperBitmap(FrameworkElement el, double pad, double scale)
        {
            el.InvalidateMeasure();
            el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size sz = el.DesiredSize;
            el.Arrange(new Rect(0, 0, sz.Width, sz.Height));
            el.UpdateLayout();

            double totalW = sz.Width + pad * 2;
            double totalH = sz.Height + pad * 2;
            int pw = Math.Max(1, (int)Math.Ceiling(totalW * scale));
            int ph = Math.Max(1, (int)Math.Ceiling(totalH * scale));

            LinearGradientBrush skyBg = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            skyBg.GradientStops.Add(new GradientStop(Color.FromRgb(56, 138, 212), 0.0));
            skyBg.GradientStops.Add(new GradientStop(Color.FromRgb(98, 178, 238), 0.48));
            skyBg.GradientStops.Add(new GradientStop(Color.FromRgb(165, 214, 248), 1.0));

            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRectangle(skyBg, null, new Rect(0, 0, totalW * scale, totalH * scale));
                RadialGradientBrush cloud1 = new RadialGradientBrush(Color.FromArgb(145, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
                dc.DrawEllipse(cloud1, null, new Point(totalW * 0.28 * scale, totalH * 0.62 * scale), 150 * scale, 75 * scale);
                RadialGradientBrush cloud2 = new RadialGradientBrush(Color.FromArgb(125, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
                dc.DrawEllipse(cloud2, null, new Point(totalW * 0.76 * scale, totalH * 0.36 * scale), 170 * scale, 85 * scale);

                VisualBrush vb = new VisualBrush(el);
                dc.DrawRectangle(vb, null, new Rect(pad * scale, pad * scale, sz.Width * scale, sz.Height * scale));
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            return rtb;
        }

        public static void SaveElementOverWallpaperPng(FrameworkElement el, string path, double pad)
        {
            if (string.IsNullOrEmpty(path)) return;
            BitmapSource bmp = RenderElementOverWallpaperBitmap(el, pad, 1.6);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            string dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
            using (System.IO.FileStream fs = System.IO.File.Create(path))
            {
                enc.Save(fs);
            }
        }
    }
}
