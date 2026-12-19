using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FileMeow.Native
{
    /// <summary>
    /// Per-session DPI scale for the custom-drawn WinForms chrome. The app is
    /// declared PerMonitorV2; logical layout units are 96-DPI pixels and are
    /// converted to physical pixels at the window boundary. GDI+ painting is
    /// scaled with a Graphics transform, while GDI text is drawn at the scaled
    /// device rectangle so ClearType stays sharp at the monitor's native DPI.
    /// </summary>
    internal static class UiDpi
    {
        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        private static readonly float scale = DetectScale();
        public static float Scale { get { return scale; } }
        public static int Px(int logical) { return (int)Math.Round(logical * scale); }
        public static float PxF(float logical) { return logical * scale; }
        public static int Lp(int physical) { return (int)Math.Round(physical / scale); }

        public static Size P(Size s) { return new Size(Px(s.Width), Px(s.Height)); }
        public static Point P(Point p) { return new Point(Px(p.X), Px(p.Y)); }
        public static Rectangle P(Rectangle r) { return new Rectangle(Px(r.X), Px(r.Y), Px(r.Width), Px(r.Height)); }
        public static Padding P(Padding p) { return new Padding(Px(p.Left), Px(p.Top), Px(p.Right), Px(p.Bottom)); }
        public static Size Lp(Size s) { return new Size(Lp(s.Width), Lp(s.Height)); }
        public static Point Lp(Point p) { return new Point(Lp(p.X), Lp(p.Y)); }
        public static Rectangle Lp(Rectangle r) { return new Rectangle(Lp(r.X), Lp(r.Y), Lp(r.Width), Lp(r.Height)); }
        public static Padding Lp(Padding p) { return new Padding(Lp(p.Left), Lp(p.Top), Lp(p.Right), Lp(p.Bottom)); }
        public static Padding LpPadding(Padding p) { return Lp(p); }

        public static IntPtr ScaleMouseLParam(IntPtr lParam)
        {
            long lp = lParam.ToInt64();
            int x = (short)(lp & 0xFFFF);
            int y = (short)((lp >> 16) & 0xFFFF);
            x = Lp(x); y = Lp(y);
            int packed = unchecked((int)(((uint)(ushort)y << 16) | (ushort)x));
            return new IntPtr(packed);
        }

        public static Graphics BeginPaint(Graphics g)
        {
            if (g != null) g.ScaleTransform(scale, scale);
            return g;
        }

        private static float DetectScale()
        {
            try
            {
                uint dpi = GetDpiForSystem();
                if (dpi >= 96 && dpi <= 768) return dpi / 96f;
            }
            catch { }
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f);
            }
            catch { }
            return 1f;
        }
    }

    /// <summary>Custom-painted control whose code works in logical 96-DPI pixels.</summary>
    public class DpiControl : Control
    {
        public new int Width { get { return UiDpi.Lp(base.Width); } set { base.Width = UiDpi.Px(value); } }
        public new int Height { get { return UiDpi.Lp(base.Height); } set { base.Height = UiDpi.Px(value); } }
        public new Size Size { get { return UiDpi.Lp(base.Size); } set { base.Size = UiDpi.P(value); } }
        public new Point Location { get { return UiDpi.Lp(base.Location); } set { base.Location = UiDpi.P(value); } }
        public new Rectangle Bounds { get { return UiDpi.Lp(base.Bounds); } set { base.Bounds = UiDpi.P(value); } }
        public new int Left { get { return UiDpi.Lp(base.Left); } set { base.Left = UiDpi.Px(value); } }
        public new int Top { get { return UiDpi.Lp(base.Top); } set { base.Top = UiDpi.Px(value); } }
        public new int Right { get { return UiDpi.Lp(base.Right); } }
        public new int Bottom { get { return UiDpi.Lp(base.Bottom); } }
        public new Size ClientSize { get { return UiDpi.Lp(base.ClientSize); } set { base.ClientSize = UiDpi.P(value); } }
        public new Rectangle ClientRectangle { get { return new Rectangle(0, 0, ClientSize.Width, ClientSize.Height); } }
        public new Padding Padding { get { return UiDpi.LpPadding(base.Padding); } set { base.Padding = UiDpi.P(value); } }
        public new Point PointToClient(Point p) { return UiDpi.Lp(base.PointToClient(p)); }
        public new Point PointToScreen(Point p) { return base.PointToScreen(UiDpi.P(p)); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) // WM_NCHITTEST: show resize cursors on the custom chrome's rim.
            {
                int hit = NativeMethods.ResizeHitFromCursor(this);
                if (hit != 0) { m.Result = (IntPtr)hit; return; }
            }
            switch (m.Msg)
            {
                case 0x0200: // WM_MOUSEMOVE
                case 0x0201: // WM_LBUTTONDOWN
                case 0x0202: // WM_LBUTTONUP
                case 0x0203: // WM_LBUTTONDBLCLK
                case 0x0204: // WM_RBUTTONDOWN
                case 0x0205: // WM_RBUTTONUP
                case 0x0206: // WM_RBUTTONDBLCLK
                case 0x0207: // WM_MBUTTONDOWN
                case 0x0208: // WM_MBUTTONUP
                case 0x0209: // WM_MBUTTONDBLCLK
                case 0x020B: // WM_XBUTTONDOWN
                case 0x020C: // WM_XBUTTONUP
                case 0x020D: // WM_XBUTTONDBLCLK
                    m.LParam = UiDpi.ScaleMouseLParam(m.LParam);
                    break;
            }
            base.WndProc(ref m);
        }
    }

    public class DpiScrollableControl : ScrollableControl
    {
        public new int Width { get { return UiDpi.Lp(base.Width); } set { base.Width = UiDpi.Px(value); } }
        public new int Height { get { return UiDpi.Lp(base.Height); } set { base.Height = UiDpi.Px(value); } }
        public new Size Size { get { return UiDpi.Lp(base.Size); } set { base.Size = UiDpi.P(value); } }
        public new Point Location { get { return UiDpi.Lp(base.Location); } set { base.Location = UiDpi.P(value); } }
        public new Rectangle Bounds { get { return UiDpi.Lp(base.Bounds); } set { base.Bounds = UiDpi.P(value); } }
        public new int Left { get { return UiDpi.Lp(base.Left); } set { base.Left = UiDpi.Px(value); } }
        public new int Top { get { return UiDpi.Lp(base.Top); } set { base.Top = UiDpi.Px(value); } }
        public new int Right { get { return UiDpi.Lp(base.Right); } }
        public new int Bottom { get { return UiDpi.Lp(base.Bottom); } }
        public new Size ClientSize { get { return UiDpi.Lp(base.ClientSize); } set { base.ClientSize = UiDpi.P(value); } }
        public new Rectangle ClientRectangle { get { return new Rectangle(0, 0, ClientSize.Width, ClientSize.Height); } }
        public new Padding Padding { get { return UiDpi.Lp(base.Padding); } set { base.Padding = UiDpi.P(value); } }
        public new Size AutoScrollMinSize { get { return UiDpi.Lp(base.AutoScrollMinSize); } set { base.AutoScrollMinSize = UiDpi.P(value); } }
        public new Point AutoScrollPosition { get { return UiDpi.Lp(base.AutoScrollPosition); } set { base.AutoScrollPosition = UiDpi.P(value); } }
        public new Point PointToClient(Point p) { return UiDpi.Lp(base.PointToClient(p)); }
        public new Point PointToScreen(Point p) { return base.PointToScreen(UiDpi.P(p)); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) // WM_NCHITTEST: show resize cursors on the custom chrome's rim.
            {
                int hit = NativeMethods.ResizeHitFromCursor(this);
                if (hit != 0) { m.Result = (IntPtr)hit; return; }
            }
            switch (m.Msg)
            {
                case 0x0200: case 0x0201: case 0x0202: case 0x0203: case 0x0204:
                case 0x0205: case 0x0206: case 0x0207: case 0x0208: case 0x0209:
                case 0x020B: case 0x020C: case 0x020D:
                    m.LParam = UiDpi.ScaleMouseLParam(m.LParam);
                    break;
            }
            base.WndProc(ref m);
        }
    }

    public class DpiUserControl : UserControl
    {
        public new int Width { get { return UiDpi.Lp(base.Width); } set { base.Width = UiDpi.Px(value); } }
        public new int Height { get { return UiDpi.Lp(base.Height); } set { base.Height = UiDpi.Px(value); } }
        public new Size Size { get { return UiDpi.Lp(base.Size); } set { base.Size = UiDpi.P(value); } }
        public new Point Location { get { return UiDpi.Lp(base.Location); } set { base.Location = UiDpi.P(value); } }
        public new Rectangle Bounds { get { return UiDpi.Lp(base.Bounds); } set { base.Bounds = UiDpi.P(value); } }
        public new int Left { get { return UiDpi.Lp(base.Left); } set { base.Left = UiDpi.Px(value); } }
        public new int Top { get { return UiDpi.Lp(base.Top); } set { base.Top = UiDpi.Px(value); } }
        public new int Right { get { return UiDpi.Lp(base.Right); } }
        public new int Bottom { get { return UiDpi.Lp(base.Bottom); } }
        public new Size ClientSize { get { return UiDpi.Lp(base.ClientSize); } set { base.ClientSize = UiDpi.P(value); } }
        public new Rectangle ClientRectangle { get { return new Rectangle(0, 0, ClientSize.Width, ClientSize.Height); } }
        public new Padding Padding { get { return UiDpi.Lp(base.Padding); } set { base.Padding = UiDpi.P(value); } }
        public new Point PointToClient(Point p) { return UiDpi.Lp(base.PointToClient(p)); }
        public new Point PointToScreen(Point p) { return base.PointToScreen(UiDpi.P(p)); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) // WM_NCHITTEST: show resize cursors on the custom chrome's rim.
            {
                int hit = NativeMethods.ResizeHitFromCursor(this);
                if (hit != 0) { m.Result = (IntPtr)hit; return; }
            }
            switch (m.Msg)
            {
                case 0x0200: case 0x0201: case 0x0202: case 0x0203: case 0x0204:
                case 0x0205: case 0x0206: case 0x0207: case 0x0208: case 0x0209:
                case 0x020B: case 0x020C: case 0x020D:
                    m.LParam = UiDpi.ScaleMouseLParam(m.LParam);
                    break;
            }
            base.WndProc(ref m);
        }
    }

    public class DpiPanel : Panel
    {
        public new int Width { get { return UiDpi.Lp(base.Width); } set { base.Width = UiDpi.Px(value); } }
        public new int Height { get { return UiDpi.Lp(base.Height); } set { base.Height = UiDpi.Px(value); } }
        public new Size Size { get { return UiDpi.Lp(base.Size); } set { base.Size = UiDpi.P(value); } }
        public new Point Location { get { return UiDpi.Lp(base.Location); } set { base.Location = UiDpi.P(value); } }
        public new Rectangle Bounds { get { return UiDpi.Lp(base.Bounds); } set { base.Bounds = UiDpi.P(value); } }
        public new int Left { get { return UiDpi.Lp(base.Left); } set { base.Left = UiDpi.Px(value); } }
        public new int Top { get { return UiDpi.Lp(base.Top); } set { base.Top = UiDpi.Px(value); } }
        public new int Right { get { return UiDpi.Lp(base.Right); } }
        public new int Bottom { get { return UiDpi.Lp(base.Bottom); } }
        public new Size ClientSize { get { return UiDpi.Lp(base.ClientSize); } set { base.ClientSize = UiDpi.P(value); } }
        public new Rectangle ClientRectangle { get { return new Rectangle(0, 0, ClientSize.Width, ClientSize.Height); } }
        public new Padding Padding { get { return UiDpi.Lp(base.Padding); } set { base.Padding = UiDpi.P(value); } }
        public new Point PointToClient(Point p) { return UiDpi.Lp(base.PointToClient(p)); }
        public new Point PointToScreen(Point p) { return base.PointToScreen(UiDpi.P(p)); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84)
            {
                int hit = NativeMethods.ResizeHitFromCursor(this);
                if (hit != 0) { m.Result = (IntPtr)hit; return; }
            }
            base.WndProc(ref m);
        }
    }
}
