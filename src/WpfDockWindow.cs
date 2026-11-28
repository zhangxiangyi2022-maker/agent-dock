using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace AgentDock
{
    public class WpfDockWindow : Window
    {
        private class TrackedGlassLens
        {
            public Border OuterBorder;
            public RadialGradientBrush RimBrush;
            public RadialGradientBrush GlareBrush;
            public ScaleTransform ScaleTf;
            public TranslateTransform TranslateTf;
            public double Radius;
            public bool Pressable;
            public bool IsPressed;
            public double CurScale = 1.0;
            public double VelScale;
        }

        private static readonly FontFamily SansFont = new FontFamily("Segoe UI Variable Display, SF Pro Display, Segoe UI, PingFang SC, Microsoft YaHei UI");
        private static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, SF Mono, Consolas");

        private DesktopSnapshot _snapshot;
        private bool _expanded;
        private string _skin = "minimal";
        private int _selectedSessionIndex;
        private readonly Border _outerRoot;
        private readonly StackPanel _mainStack;
        private readonly Border _pillBorder;
        private readonly StackPanel _islandEnginesPanel;
        private readonly TextBlock _expandBtnLabel;
        private readonly Path _expandChevron;
        private readonly Border _flyoutSheet;
        private readonly StackPanel _flyoutContent;
        private readonly List<TrackedGlassLens> _trackedLenses = new List<TrackedGlassLens>();
        private TrackedGlassLens _pillLens;
        private TrackedGlassLens _sheetLens;
        private ImageSource _iconSource;

        private Point _smoothCursor = new Point(190, 22);
        private double _cursorVx;
        private double _cursorVy;
        private bool _renderingHooked;

        public event Action OpenDashboardRequested;
        public event Action QuickHandoffCopyRequested;
        public event Action<string, string> QuickLaunchTargetRequested;
        public event Action HideRequested;
        public event Action<int, int> PositionSaved;

        public WpfDockWindow(AppSettings settings, bool startExpanded)
        {
            Title = "AgentDock";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Topmost = settings == null || settings.dockTopMost;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = SansFont;
            _expanded = startExpanded;
            _skin = (settings != null && settings.uiSkin == "liquid") ? "liquid" : "minimal";
            _iconSource = LoadAppIconSource();

            _mainStack = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(20, 14, 20, 24)
            };

            // 1. Clean Compact Top Status Strip
            _pillLens = CreateSurfaceContainer(new CornerRadius(18), new Thickness(10, 5, 8, 5), 190.0, true, false);
            _pillBorder = _pillLens.OuterBorder;
            _pillBorder.HorizontalAlignment = HorizontalAlignment.Center;
            _pillBorder.MouseLeftButtonDown += OnPillMouseLeftButtonDown;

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
                    Margin = new Thickness(2, 0, 8, 0),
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
                Margin = new Thickness(8, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255))
            });

            Button copyBtn = MakeCleanActionPill(
                MakeStrokeIcon("M5 9.5H3.8C3.08 9.5 2.5 8.92 2.5 8.2V3.8C2.5 3.08 3.08 2.5 3.8 2.5H8.2C8.92 2.5 9.5 3.08 9.5 3.8V5 M6.8 6.5H11.2C11.92 6.5 12.5 7.08 12.5 7.8V12.2C12.5 12.92 11.92 13.5 11.2 13.5H6.8C6.08 13.5 5.5 12.92 5.5 12.2V7.8C5.5 7.08 6.08 6.5 6.8 6.5Z", 12.5, Color.FromRgb(228, 228, 231)),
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

            StackPanel toggleInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _expandBtnLabel = new TextBlock
            {
                Text = _expanded ? "收起" : "面板",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(244, 244, 245)),
                Margin = new Thickness(0, 0, 4, 0)
            };
            _expandChevron = MakeStrokeIcon(
                _expanded ? "M3.5 9.5L7.5 5.5L11.5 9.5" : "M3.5 5.5L7.5 9.5L11.5 5.5",
                9.5,
                Color.FromRgb(212, 212, 216)
            );
            toggleInner.Children.Add(_expandBtnLabel);
            toggleInner.Children.Add(_expandChevron);

            Button expandBtn = MakeCleanActionPill(toggleInner, new Thickness(10, 4.5, 8, 4.5), true);
            expandBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                SetExpanded(!_expanded);
            };
            barRow.Children.Add(expandBtn);

            SetSurfaceContent(_pillLens, barRow);
            _mainStack.Children.Add(_pillBorder);

            // 2. Clean cc-switch Style Divider-List Popover (Zero Card Clutter!)
            _sheetLens = CreateSurfaceContainer(new CornerRadius(14), new Thickness(0), 260.0, true, false);
            _flyoutSheet = _sheetLens.OuterBorder;
            _flyoutSheet.Width = 408;
            _flyoutSheet.Margin = new Thickness(0, 8, 0, 0);
            _flyoutSheet.Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed;

            _flyoutContent = new StackPanel { Orientation = Orientation.Vertical };
            SetSurfaceContent(_sheetLens, _flyoutContent);
            _mainStack.Children.Add(_flyoutSheet);

            _outerRoot = new Border { Background = Brushes.Transparent, Child = _mainStack };
            Content = _outerRoot;

            RebuildVisuals();

            Loaded += delegate { SyncRenderLoop(); };
            Unloaded += delegate { HookRenderLoop(false); };
            IsVisibleChanged += delegate { SyncRenderLoop(); };

            Rect work = SystemParameters.WorkArea;
            double estW = 448;
            if (settings != null && settings.dockX >= work.Left && settings.dockX <= work.Right - 220
                && settings.dockY >= work.Top && settings.dockY <= work.Bottom - 80)
            {
                Left = settings.dockX;
                Top = settings.dockY;
            }
            else
            {
                Left = work.Left + (work.Width - estW) / 2.0;
                Top = work.Top + 6;
            }
        }

        private bool IsLiquidSkin
        {
            get { return _skin == "liquid"; }
        }

        private void SyncRenderLoop()
        {
            // In minimal cc-switch mode: ZERO continuous background VSync loop!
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

        private TrackedGlassLens CreateSurfaceContainer(
            CornerRadius radius,
            Thickness innerPadding,
            double lightRadius,
            bool elevated,
            bool pressable)
        {
            RadialGradientBrush rim = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(80, 12),
                GradientOrigin = new Point(80, 12),
                RadiusX = lightRadius,
                RadiusY = lightRadius
            };
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(245, 255, 255, 255), 0.0));
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(145, 147, 212, 255), 0.25));
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(38, 255, 255, 255), 1.0));

            RadialGradientBrush glare = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(80, 12),
                GradientOrigin = new Point(80, 12),
                RadiusX = lightRadius * 0.68,
                RadiusY = lightRadius * 0.55,
                Opacity = 0.0
            };
            glare.GradientStops.Add(new GradientStop(Color.FromArgb(44, 255, 255, 255), 0.0));
            glare.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));

            Border outer = new Border
            {
                CornerRadius = radius,
                BorderThickness = new Thickness(1)
            };

            if (elevated)
            {
                outer.Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(0, 0, 0),
                    BlurRadius = 22,
                    ShadowDepth = 8,
                    Opacity = 0.42
                };
            }

            Grid layers = new Grid();
            Border glareLayer = new Border
            {
                CornerRadius = radius,
                Background = glare,
                IsHitTestVisible = false
            };
            layers.Children.Add(glareLayer);

            Border contentSlot = new Border
            {
                Padding = innerPadding,
                Background = Brushes.Transparent
            };
            layers.Children.Add(contentSlot);
            outer.Child = layers;

            ScaleTransform st = new ScaleTransform(1.0, 1.0);
            TranslateTransform tt = new TranslateTransform(0, 0);
            if (pressable)
            {
                outer.RenderTransformOrigin = new Point(0.5, 0.5);
                TransformGroup tg = new TransformGroup();
                tg.Children.Add(st);
                tg.Children.Add(tt);
                outer.RenderTransform = tg;
            }

            TrackedGlassLens lens = new TrackedGlassLens
            {
                OuterBorder = outer,
                RimBrush = rim,
                GlareBrush = glare,
                ScaleTf = st,
                TranslateTf = tt,
                Radius = lightRadius,
                Pressable = pressable
            };

            ApplySkinToSurface(lens, false);

            if (pressable)
            {
                AttachPressBehavior(outer, lens);
            }

            return lens;
        }

        private void ApplySkinToSurface(TrackedGlassLens lens, bool accent)
        {
            if (lens == null || lens.OuterBorder == null) return;
            if (IsLiquidSkin)
            {
                lens.OuterBorder.CornerRadius = lens == _pillLens ? new CornerRadius(24)
                    : (lens == _sheetLens ? new CornerRadius(22) : new CornerRadius(999));
                lens.OuterBorder.Background = accent
                    ? (Brush)MakeVerticalFade(Color.FromArgb(198, 37, 99, 235), Color.FromArgb(165, 29, 78, 216))
                    : (Brush)MakeVerticalFade(Color.FromArgb(208, 17, 22, 34), Color.FromArgb(188, 10, 14, 24));
                lens.OuterBorder.BorderBrush = lens.RimBrush;
                lens.GlareBrush.Opacity = 0.75;
            }
            else
            {
                // cc-switch / shadcn crisp dark-zinc native tool surface
                lens.OuterBorder.CornerRadius = lens == _pillLens ? new CornerRadius(12)
                    : (lens == _sheetLens ? new CornerRadius(12) : new CornerRadius(7));
                lens.OuterBorder.Background = accent
                    ? (Brush)new SolidColorBrush(Color.FromRgb(39, 39, 42))
                    : (Brush)new SolidColorBrush(lens == _pillLens || lens == _sheetLens
                        ? Color.FromArgb(248, 17, 17, 20)
                        : Color.FromRgb(28, 28, 32));
                lens.OuterBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(46, 46, 52));
                lens.GlareBrush.Opacity = 0.0;
            }
        }

        private void AttachPressBehavior(UIElement el, TrackedGlassLens lens)
        {
            el.PreviewMouseLeftButtonDown += delegate
            {
                lens.IsPressed = true;
                if (!IsLiquidSkin)
                {
                    lens.ScaleTf.ScaleX = 0.96;
                    lens.ScaleTf.ScaleY = 0.95;
                }
            };
            el.PreviewMouseLeftButtonUp += delegate
            {
                lens.IsPressed = false;
                lens.VelScale += 0.065;
                if (!IsLiquidSkin)
                {
                    lens.ScaleTf.ScaleX = 1.0;
                    lens.ScaleTf.ScaleY = 1.0;
                }
            };
            el.MouseLeave += delegate
            {
                lens.IsPressed = false;
                if (!IsLiquidSkin)
                {
                    lens.ScaleTf.ScaleX = 1.0;
                    lens.ScaleTf.ScaleY = 1.0;
                }
            };
        }

        private static void SetSurfaceContent(TrackedGlassLens lens, UIElement content)
        {
            Grid g = lens.OuterBorder.Child as Grid;
            if (g != null && g.Children.Count >= 2)
            {
                Border slot = g.Children[1] as Border;
                if (slot != null) slot.Child = content;
            }
        }

        private void OnFrameRender(object sender, EventArgs e)
        {
            if (!IsVisible || !IsLiquidSkin) return;
            try
            {
                System.Drawing.Point screenPt = System.Windows.Forms.Control.MousePosition;
                Point targetWinPt = PointFromScreen(new Point(screenPt.X, screenPt.Y));
                StepLiquidFrame(targetWinPt);
            }
            catch
            {
            }
        }

        private void StepLiquidFrame(Point targetWinPt)
        {
            _cursorVx = (_cursorVx + (targetWinPt.X - _smoothCursor.X) * 0.25) * 0.70;
            _cursorVy = (_cursorVy + (targetWinPt.Y - _smoothCursor.Y) * 0.25) * 0.70;
            _smoothCursor.X += _cursorVx;
            _smoothCursor.Y += _cursorVy;

            UpdateLensOptical(_pillLens);
            if (_flyoutSheet.Visibility == Visibility.Visible)
            {
                UpdateLensOptical(_sheetLens);
            }
            for (int i = 0; i < _trackedLenses.Count; i++)
            {
                UpdateLensOptical(_trackedLenses[i]);
            }
        }

        private void UpdateLensOptical(TrackedGlassLens lens)
        {
            if (lens == null || lens.OuterBorder == null || !lens.OuterBorder.IsVisible) return;
            double w = lens.OuterBorder.ActualWidth;
            double h = lens.OuterBorder.ActualHeight;
            if (w <= 1 || h <= 1) return;

            Point localPt;
            try { localPt = TranslatePoint(_smoothCursor, lens.OuterBorder); }
            catch { return; }

            lens.RimBrush.Center = localPt;
            lens.RimBrush.GradientOrigin = localPt;
            lens.GlareBrush.Center = localPt;
            lens.GlareBrush.GradientOrigin = localPt;

            if (lens.Pressable)
            {
                double targetS = lens.IsPressed ? 0.935 : 1.0;
                lens.VelScale = (lens.VelScale + (targetS - lens.CurScale) * 0.30) * 0.64;
                lens.CurScale += lens.VelScale;
                lens.ScaleTf.ScaleX = lens.CurScale;
                lens.ScaleTf.ScaleY = lens.CurScale;
                lens.TranslateTf.Y = lens.IsPressed ? 1.2 : 0.0;
            }
        }

        private static LinearGradientBrush MakeVerticalFade(Color top, Color bottom)
        {
            LinearGradientBrush b = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            b.GradientStops.Add(new GradientStop(top, 0.0));
            b.GradientStops.Add(new GradientStop(bottom, 1.0));
            return b;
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

        private Button MakeCleanActionPill(UIElement content, Thickness pad, bool accent)
        {
            TrackedGlassLens lens = CreateSurfaceContainer(new CornerRadius(7), pad, 85.0, false, true);
            ApplySkinToSurface(lens, accent);
            SetSurfaceContent(lens, content);
            _trackedLenses.Add(lens);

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
            btn.Content = lens.OuterBorder;
            AttachPressBehavior(btn, lens);
            return btn;
        }

        public void SetExpanded(bool expanded)
        {
            _expanded = expanded;
            _expandBtnLabel.Text = _expanded ? "收起" : "面板";
            _expandChevron.Data = Geometry.Parse(_expanded ? "M3.5 9.5L7.5 5.5L11.5 9.5" : "M3.5 5.5L7.5 9.5L11.5 5.5");
            _flyoutSheet.Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateSnapshot(DesktopSnapshot snap)
        {
            _snapshot = snap;
            if (snap != null && snap.settings != null)
            {
                Topmost = snap.settings.dockTopMost;
                string nextSkin = snap.settings.uiSkin == "liquid" ? "liquid" : "minimal";
                if (nextSkin != _skin)
                {
                    _skin = nextSkin;
                    SyncRenderLoop();
                }
            }
            RebuildVisuals();
        }

        private void OnPillMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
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
            catch
            {
            }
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
            catch
            {
            }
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
                new EngineTelemetry { id = "gemini", name = "Gemini CLI", shortName = "Gemini", available = true }
            };
        }

        private void RebuildVisuals()
        {
            if (_trackedLenses.Count > 2)
            {
                _trackedLenses.RemoveRange(2, _trackedLenses.Count - 2);
            }
            ApplySkinToSurface(_pillLens, false);
            ApplySkinToSurface(_sheetLens, false);
            if (_trackedLenses.Count >= 2)
            {
                ApplySkinToSurface(_trackedLenses[0], false);
                ApplySkinToSurface(_trackedLenses[1], true);
            }

            List<EngineTelemetry> engines = GetEffectiveEngines();

            // A. Clean Inline Status Strip Items (Zero heavy bubble boxes!)
            _islandEnginesPanel.Children.Clear();
            for (int i = 0; i < engines.Count && i < 4; i++)
            {
                EngineTelemetry eng = engines[i];
                Border item = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 3.5, 7, 3.5),
                    Margin = new Thickness(0, 0, i < 3 ? 2 : 0, 0),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand
                };
                item.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    SetExpanded(!_expanded);
                };

                StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                Ellipse dot = new Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Margin = new Thickness(0, 0, 5, 0),
                    Fill = new SolidColorBrush(!eng.available
                        ? Color.FromRgb(82, 82, 91)
                        : (eng.isRunning ? Color.FromRgb(16, 185, 129) : Color.FromRgb(113, 113, 122)))
                };
                row.Children.Add(dot);

                row.Children.Add(new TextBlock
                {
                    Text = eng.shortName ?? eng.id,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(244, 244, 245)),
                    Margin = new Thickness(0, 0, 4, 0)
                });

                row.Children.Add(new TextBlock
                {
                    Text = !eng.available ? "--" : string.Format("{0}%", eng.quotaPercent),
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    Foreground = new SolidColorBrush(eng.quotaPercent >= 85
                        ? Color.FromRgb(251, 191, 36)
                        : Color.FromRgb(161, 161, 170))
                });

                item.Child = row;
                _islandEnginesPanel.Children.Add(item);
            }

            // B. Clean cc-switch Style Divider-Row Popover (No nested card clutter!)
            _flyoutContent.Children.Clear();

            // Header bar
            DockPanel header = new DockPanel { Margin = new Thickness(14, 12, 12, 10) };
            StackPanel leftInfo = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            leftInfo.Children.Add(new TextBlock
            {
                Text = "AgentDock",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                Margin = new Thickness(0, 0, 8, 0)
            });

            int activeCount = 0;
            for (int i = 0; i < engines.Count; i++)
            {
                if (engines[i].isRunning) activeCount++;
            }
            leftInfo.Children.Add(new TextBlock
            {
                Text = string.Format("{0} 活跃", activeCount),
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(161, 161, 170)),
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(leftInfo, Dock.Left);

            StackPanel hdrBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(hdrBtns, Dock.Right);

            StackPanel openInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            openInner.Children.Add(new TextBlock
            {
                Text = "主界面",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(244, 244, 245)),
                Margin = new Thickness(0, 0, 4, 0)
            });
            openInner.Children.Add(MakeStrokeIcon("M4 11L11 4M11 4H5.5M11 4V9.5", 9.5, Color.FromRgb(212, 212, 216)));

            Button studioBtn = MakeCleanActionPill(openInner, new Thickness(9, 4.5, 8, 4.5), false);
            studioBtn.Margin = new Thickness(0, 0, 5, 0);
            studioBtn.Click += delegate { if (OpenDashboardRequested != null) OpenDashboardRequested(); };
            hdrBtns.Children.Add(studioBtn);

            Button hideBtn = MakeCleanActionPill(
                MakeStrokeIcon("M4 4L11 11M11 4L4 11", 9.5, Color.FromRgb(161, 161, 170)),
                new Thickness(6.5, 5.5, 6.5, 5.5),
                false
            );
            hideBtn.ToolTip = "收起至系统托盘";
            hideBtn.Click += delegate { if (HideRequested != null) HideRequested(); };
            hdrBtns.Children.Add(hideBtn);

            header.Children.Add(hdrBtns);
            header.Children.Add(leftInfo);
            _flyoutContent.Children.Add(header);

            _flyoutContent.Children.Add(MakeHairline());

            // 4 Clean Engine Divider Rows
            for (int i = 0; i < engines.Count && i < 4; i++)
            {
                _flyoutContent.Children.Add(BuildCleanEngineRow(engines[i]));
                _flyoutContent.Children.Add(MakeHairline());
            }

            // Compact Bottom Handoff Footer
            List<SessionSummary> sessions = (_snapshot != null && _snapshot.sessions != null)
                ? _snapshot.sessions
                : new List<SessionSummary>();
            if (_selectedSessionIndex >= sessions.Count) _selectedSessionIndex = 0;
            SessionSummary activeSess = sessions.Count > 0 ? sessions[_selectedSessionIndex] : null;
            string activeSessId = activeSess != null ? activeSess.id : "";

            StackPanel foot = new StackPanel { Margin = new Thickness(14, 10, 14, 12) };
            DockPanel sRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            if (sessions.Count > 1)
            {
                TextBlock nextTb = new TextBlock
                {
                    Text = string.Format("切换会话 ({0}/{1})", _selectedSessionIndex + 1, sessions.Count),
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(161, 161, 170)),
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
                Foreground = new SolidColorBrush(Color.FromRgb(228, 228, 231)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 8, 0)
            });
            foot.Children.Add(sRow);

            WrapPanel actions = new WrapPanel { Orientation = Orientation.Horizontal };
            TextBlock copyTxt = new TextBlock { Text = "复制脱敏简报", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
            Button copyPill = MakeCleanActionPill(copyTxt, new Thickness(10, 4.5, 10, 4.5), true);
            copyPill.Margin = new Thickness(0, 0, 5, 0);
            copyPill.Click += delegate { if (QuickHandoffCopyRequested != null) QuickHandoffCopyRequested(); };
            actions.Children.Add(copyPill);

            for (int i = 0; i < engines.Count && i < 4; i++)
            {
                EngineTelemetry targetEng = engines[i];
                if (!targetEng.available) continue;
                string tid = targetEng.id;

                TextBlock tb = new TextBlock
                {
                    Text = "→ " + targetEng.shortName,
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    Foreground = new SolidColorBrush(Color.FromRgb(212, 212, 216))
                };
                Button tBtn = MakeCleanActionPill(tb, new Thickness(8.5, 4.5, 8.5, 4.5), false);
                tBtn.Margin = new Thickness(0, 0, 4, 0);
                tBtn.Click += delegate
                {
                    if (QuickLaunchTargetRequested != null) QuickLaunchTargetRequested(tid, activeSessId);
                };
                actions.Children.Add(tBtn);
            }

            foot.Children.Add(actions);
            _flyoutContent.Children.Add(foot);
        }

        private static Border MakeHairline()
        {
            return new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255))
            };
        }

        private UIElement BuildCleanEngineRow(EngineTelemetry eng)
        {
            Grid row = new Grid { Margin = new Thickness(14, 9, 14, 9) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });

            // Col 0: Dot + Name + Model
            StackPanel c0 = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel titleLine = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleLine.Children.Add(new Ellipse
            {
                Width = 6,
                Height = 6,
                Margin = new Thickness(0, 0, 6, 0),
                Fill = new SolidColorBrush(!eng.available
                    ? Color.FromRgb(82, 82, 91)
                    : (eng.isRunning ? Color.FromRgb(16, 185, 129) : Color.FromRgb(113, 113, 122)))
            });
            titleLine.Children.Add(new TextBlock
            {
                Text = eng.shortName ?? eng.name,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(244, 244, 245))
            });
            c0.Children.Add(titleLine);
            c0.Children.Add(new TextBlock
            {
                Text = !string.IsNullOrEmpty(eng.activeModel) ? eng.activeModel : (eng.version ?? "待命"),
                FontFamily = MonoFont,
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(130, 130, 140)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(12, 1, 4, 0)
            });
            Grid.SetColumn(c0, 0);
            row.Children.Add(c0);

            // Col 1: Clean 5px Bar + Token ratio
            StackPanel c1 = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0) };
            Grid trackWrap = new Grid { Height = 5 };
            trackWrap.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromRgb(39, 39, 42))
            });
            int pct = Math.Min(100, Math.Max(0, eng.quotaPercent));
            if (eng.available && (pct > 0 || eng.isRunning))
            {
                double frac = Math.Max(0.04, pct / 100.0);
                trackWrap.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(2.5),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Width = 132.0 * frac,
                    Background = new SolidColorBrush(pct >= 85
                        ? Color.FromRgb(245, 158, 11)
                        : Color.FromRgb(59, 130, 246))
                });
            }
            c1.Children.Add(trackWrap);
            c1.Children.Add(new TextBlock
            {
                Text = string.Format("{0} / {1}", FormatTokensShort(eng.tokens5h), FormatTokensShort(eng.windowBudget5h)),
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(140, 140, 150)),
                Margin = new Thickness(0, 3, 0, 0)
            });
            Grid.SetColumn(c1, 1);
            row.Children.Add(c1);

            // Col 2: Right-aligned % + Reset
            StackPanel c2 = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            c2.Children.Add(new TextBlock
            {
                Text = !eng.available ? "--" : string.Format("{0}%", pct),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = new SolidColorBrush(pct >= 85
                    ? Color.FromRgb(251, 191, 36)
                    : Color.FromRgb(244, 244, 245))
            });
            c2.Children.Add(new TextBlock
            {
                Text = (eng.resetText ?? "").Replace("5h 窗口满血空闲", "满血").Replace(" 后重置", ""),
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = new SolidColorBrush(Color.FromRgb(130, 130, 140)),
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

        public static void RenderPreviewPngs(DesktopSnapshot snap, string collapsedPngPath, string expandedPngPath)
        {
            AppSettings s = snap != null && snap.settings != null ? snap.settings : new AppSettings();
            if (!string.IsNullOrEmpty(collapsedPngPath))
            {
                WpfDockWindow w1 = new WpfDockWindow(s, false);
                w1.UpdateSnapshot(snap);
                w1.Content = null;
                SaveElementPng(w1._outerRoot, collapsedPngPath);
                w1.Close();
            }
            if (!string.IsNullOrEmpty(expandedPngPath))
            {
                WpfDockWindow w2 = new WpfDockWindow(s, true);
                w2.UpdateSnapshot(snap);
                w2.Content = null;
                SaveElementPng(w2._outerRoot, expandedPngPath);
                w2.Close();
            }
        }

        private static void SaveElementPng(FrameworkElement el, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            el.InvalidateMeasure();
            el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size sz = el.DesiredSize;
            el.Arrange(new Rect(0, 0, sz.Width, sz.Height));
            el.UpdateLayout();

            double scale = 1.8;
            int pw = Math.Max(1, (int)Math.Ceiling(sz.Width * scale));
            int ph = Math.Max(1, (int)Math.Ceiling(sz.Height * scale));
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                VisualBrush vb = new VisualBrush(el);
                dc.DrawRectangle(vb, null, new Rect(0, 0, sz.Width * scale, sz.Height * scale));
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);

            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            string dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
            using (System.IO.FileStream fs = System.IO.File.Create(path))
            {
                enc.Save(fs);
            }
        }
    }
}
