using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SplitTok {
    public static class WindowTheme {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        static int ColorRef(string hex) {
            var c = Themes.Parse(hex);
            return c.R | (c.G << 8) | (c.B << 16);
        }
        public static void Apply(Window window, string theme) {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            try {
                var bg = ((System.Windows.Media.SolidColorBrush)Themes.BrushesFor(theme)["Bg"]).Color;
                var ink = ((System.Windows.Media.SolidColorBrush)Themes.BrushesFor(theme)["Ink"]).Color;
                int dark = bg.R + bg.G + bg.B < 384 ? 1 : 0;
                if (DwmSetWindowAttribute(handle,20,ref dark,4) != 0) DwmSetWindowAttribute(handle,19,ref dark,4);
                // Caption and text colors are supported on newer Windows versions.
                int caption = bg.R | (bg.G << 8) | (bg.B << 16);
                int text = ink.R | (ink.G << 8) | (ink.B << 16);
                DwmSetWindowAttribute(handle,35,ref caption,4);
                DwmSetWindowAttribute(handle,36,ref text,4);
            } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }
    }
}
