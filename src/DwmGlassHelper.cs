using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace AgentDock
{
    public static class DwmGlassHelper
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ACCENT_POLICY
        {
            public int AccentState;
            public int AccentFlags;
            public uint GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINCOMPATTRDATA
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WINCOMPATTRDATA data);

        // Configures a WPF Window to use hardware-composited Windows DWM real-time desktop blur
        // with native anti-aliased rounded corners, zero drag lag, and zero unfocused gray-out.
        public static void ConfigureCrystalWindow(Window win, bool allowResize)
        {
            if (win == null) return;
            win.WindowStyle = WindowStyle.None;
            win.AllowsTransparency = false;
            win.Background = Brushes.Transparent;

            WindowChrome chrome = new WindowChrome
            {
                CaptionHeight = 0,
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(-1),
                ResizeBorderThickness = allowResize ? new Thickness(5) : new Thickness(0),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(win, chrome);

            win.SourceInitialized += delegate
            {
                ApplyNativeBlur(win, true);
            };
        }

        public static void ApplyNativeBlur(Window win, bool enableBlur)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd == IntPtr.Zero) return;

                HwndSource src = HwndSource.FromHwnd(hwnd);
                if (src != null && src.CompositionTarget != null)
                {
                    src.CompositionTarget.BackgroundColor = Colors.Transparent;
                }

                MARGINS margins = new MARGINS
                {
                    cxLeftWidth = -1,
                    cxRightWidth = -1,
                    cyTopHeight = -1,
                    cyBottomHeight = -1
                };
                DwmExtendFrameIntoClientArea(hwnd, ref margins);

                // DWMWA_USE_IMMERSIVE_DARK_MODE = 20
                int dark = 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, 4);

                // DWMWA_WINDOW_CORNER_PREFERENCE = 33 -> DWMWCP_ROUND = 2
                int roundPref = 2;
                DwmSetWindowAttribute(hwnd, 33, ref roundPref, 4);

                // ACCENT_ENABLE_BLURBEHIND = 3 (pure crystal desktop Gaussian blur, 0% forced tint, 120Hz drag!)
                ACCENT_POLICY accent = new ACCENT_POLICY
                {
                    AccentState = enableBlur ? 3 : 0,
                    AccentFlags = 2,
                    GradientColor = 0,
                    AnimationId = 0
                };
                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    WINCOMPATTRDATA data = new WINCOMPATTRDATA
                    {
                        Attribute = 19, // WCA_ACCENT_POLICY
                        Data = ptr,
                        SizeOfData = size
                    };
                    SetWindowCompositionAttribute(hwnd, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch
            {
                // Graceful fallback in headless tests
            }
        }
    }
}
