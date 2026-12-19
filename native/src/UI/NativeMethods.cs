using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FileMeow.Native
{
    internal static class NativeMethods
    {
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subApp, string subIdList);

        /// <summary>Ask Windows to draw the native scrollbars / common-control chrome in the matching theme.</summary>
        public static void ApplyScrollbars(Control root)
        {
            if (root == null) return;
            try
            {
                if (root.IsHandleCreated) SetWindowTheme(root.Handle, Palette.Current.IsLight ? null : "DarkMode_Explorer", null);
            }
            catch { }
            foreach (Control c in root.Controls) ApplyScrollbars(c);
        }

        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int WM_NCLBUTTONDBLCLK = 0xA3;
        public const int HTCAPTION = 0x2;
        public const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWA_BORDER_COLOR = 34;
        public const int SW_RESTORE = 9, SW_MAXIMIZE = 3, SW_MINIMIZE = 6;

        /// <summary>
        /// Pure hit-testing rule for the borderless window's resize rim. The app
        /// deliberately draws its own chrome with no padding, so this same rule
        /// is shared by custom controls (for resize cursors) and the message
        /// filter (for child controls such as Scintilla, PDFium and WebView2).
        /// </summary>
        public static int ResizeHitAt(Size clientSize, Point point, int edge)
        {
            if (clientSize.Width <= edge * 2 || clientSize.Height <= edge * 2) return 0;
            bool left = point.X >= 0 && point.X < edge;
            bool right = point.X >= clientSize.Width - edge && point.X < clientSize.Width;
            bool top = point.Y >= 0 && point.Y < edge;
            bool bottom = point.Y >= clientSize.Height - edge && point.Y < clientSize.Height;
            if (!left && !right && !top && !bottom) return 0;
            if (top) return left ? HTTOPLEFT : (right ? HTTOPRIGHT : HTTOP);
            if (bottom) return left ? HTBOTTOMLEFT : (right ? HTBOTTOMRIGHT : HTBOTTOM);
            return left ? HTLEFT : HTRIGHT;
        }

        public static int ResizeHitFromCursor(Control control)
        {
            try
            {
                Form form = control == null ? null : control.FindForm();
                if (form == null || form.WindowState != FormWindowState.Normal || !form.IsHandleCreated) return 0;
                return ResizeHitAt(form.ClientSize, form.PointToClient(Cursor.Position), UiDpi.Px(5));
            }
            catch { return 0; }
        }

        public static void ApplyWindowTheme(IntPtr hwnd, bool dark, Color border)
        {
            try
            {
                int d = dark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref d, sizeof(int));
                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
                int color = (border.B << 16) | (border.G << 8) | border.R;
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref color, sizeof(int));
            }
            catch { }
        }

        public static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        public static void Reveal(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                if (File.Exists(path) || Directory.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
            catch { }
        }

        public static void RevealFolder(string path)
        {
            try { if (Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }
    }

    public static class ClipboardUtil
    {
        public static bool TrySetText(string text)
        {
            try { Clipboard.SetText(text ?? ""); return true; } catch { return false; }
        }
    }
}
