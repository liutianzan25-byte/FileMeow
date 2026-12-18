using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    public enum SidebarMode { Explorer, Search, Recent, Favorites, Outline, Settings }

    public sealed class TopBar : DpiControl
    {
        public event Action<string> Command;
        private string hover = "";
        private readonly Icon appIcon;

        public TopBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 42; BackColor = Palette.Current.BgTop;
            try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgTop; Invalidate(); }

        private Rectangle SearchRect()
        {
            int w = Math.Min(440, Math.Max(210, Width * 34 / 100));
            return new Rectangle((Width - w) / 2 - 20, 7, w, 28);
        }

        private List<KeyValuePair<string, Rectangle>> Buttons()
        {
            List<KeyValuePair<string, Rectangle>> list = new List<KeyValuePair<string, Rectangle>>();
            int x = Width - 10;
            Rectangle close = new Rectangle(x - 42, 0, 42, 42); x -= 43;
            Rectangle max = new Rectangle(x - 40, 0, 40, 42); x -= 40;
            Rectangle min = new Rectangle(x - 40, 0, 40, 42); x -= 40;
            list.Add(new KeyValuePair<string, Rectangle>("min", min));
            list.Add(new KeyValuePair<string, Rectangle>("max", max));
            list.Add(new KeyValuePair<string, Rectangle>("close", close));
            x -= 10;
            list.Add(new KeyValuePair<string, Rectangle>("settings", new Rectangle(x - 36, 4, 32, 34))); x -= 36;
            list.Add(new KeyValuePair<string, Rectangle>("theme", new Rectangle(x - 36, 4, 32, 34)));
            return list;
        }

        private string Hit(Point pt)
        {
            if (SearchRect().Contains(pt)) return "search";
            foreach (KeyValuePair<string, Rectangle> b in Buttons()) if (b.Value.Contains(pt)) return b.Key;
            return "";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current;
            Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgTop);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            if (appIcon != null) { try { UiDraw.IconImage(g, appIcon, new Rectangle(14, 9, 24, 24)); } catch { } }
            UiDraw.Text(g, "FileMeow", UiFonts.Title, p.Text, new Rectangle(46, 0, 100, Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            string badge = "NATIVE";
            Size bs = UiDraw.TextSize(badge, UiFonts.Tiny);
            Rectangle br = new Rectangle(124, 14, bs.Width + 14, 17);
            UiDraw.FillRound(g, br, 5, p.BgSell);
            UiDraw.Text(g, badge, UiFonts.Tiny, p.Accent, br, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            Rectangle sr = SearchRect();
            UiDraw.FillRound(g, sr, 7, hover == "search" ? p.BgHover : p.BgInput);
            UiDraw.StrokeRound(g, sr, 7, hover == "search" ? p.BorderStrong : p.Border);
            UiDraw.Icon(g, "\uE721", UiFonts.IconSmall, p.TextMuted, new Rectangle(sr.X + 10, sr.Y, 22, sr.Height), false);
            UiDraw.Text(g, "搜索文件…", UiFonts.Body, p.TextDim, new Rectangle(sr.X + 34, sr.Y, sr.Width - 108, sr.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            // Ctrl P keycap hint
            int kx = sr.Right - 62;
            UiDraw.Text(g, "Ctrl", UiFonts.Tiny, p.TextDim, new Rectangle(kx, sr.Y, 30, sr.Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Rectangle kp = new Rectangle(kx + 34, sr.Y + 6, 20, 16);
            UiDraw.FillRound(g, kp, 4, p.BgTop); UiDraw.StrokeRound(g, kp, 4, p.BorderStrong);
            UiDraw.Text(g, "P", UiFonts.Tiny, p.TextMuted, kp, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            foreach (KeyValuePair<string, Rectangle> b in Buttons())
            {
                string k = b.Key; Rectangle r = b.Value; bool h = hover == k;
                if (k == "close" && h) { using (SolidBrush sb = new SolidBrush(p.Danger)) g.FillRectangle(sb, r); }
                else if (h) UiDraw.FillRound(g, Rectangle.Inflate(r, -3, -5), 6, p.BgHover);
                string glyph = k == "min" ? "\uE921" : k == "max" ? (FindForm() != null && FindForm().WindowState == FormWindowState.Maximized ? "\uE923" : "\uE922") : k == "close" ? "\uE8BB" : k == "settings" ? "\uE713" : (p.Bg.R < 100 ? "\uE706" : "\uE793");
                Color col = k == "close" && h ? Color.White : (h ? p.Text : p.TextMuted);
                UiDraw.Icon(g, glyph, k == "min" || k == "max" || k == "close" ? UiFonts.IconSmall : UiFonts.Icon, col, r);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); string h = Hit(e.Location); if (h != hover) { hover = h; Cursor = h == "" ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = ""; Cursor = Cursors.Default; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            string h = Hit(e.Location);
            if (h.Length > 0) { if (Command != null) Command(h); return; }
            if (e.Clicks == 2) { if (Command != null) Command("max"); return; }
            Form f = FindForm();
            if (f != null) { NativeMethods.ReleaseCapture(); NativeMethods.SendMessage(f.Handle, NativeMethods.WM_NCLBUTTONDOWN, (IntPtr)NativeMethods.HTCAPTION, IntPtr.Zero); }
        }
        protected override void Dispose(bool disposing) { if (disposing) { Palette.Changed -= PaletteChanged; if (appIcon != null) appIcon.Dispose(); } base.Dispose(disposing); }
    }

    public sealed class ActivityRail : DpiControl
    {
        public event Action<SidebarMode> Selected;
        public SidebarMode ActiveMode = SidebarMode.Explorer;
        public bool SidebarVisible = false;
        private string hover = "";
        private readonly SidebarMode[] topModes = new SidebarMode[] { SidebarMode.Explorer, SidebarMode.Search, SidebarMode.Recent, SidebarMode.Favorites, SidebarMode.Outline };

        public ActivityRail()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Width = 46; BackColor = Palette.Current.BgTop;
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgTop; Invalidate(); }
        private List<KeyValuePair<SidebarMode, Rectangle>> Buttons()
        {
            List<KeyValuePair<SidebarMode, Rectangle>> list = new List<KeyValuePair<SidebarMode, Rectangle>>();
            for (int i = 0; i < topModes.Length; i++) list.Add(new KeyValuePair<SidebarMode, Rectangle>(topModes[i], new Rectangle(7, 12 + i * 42, 32, 32)));
            list.Add(new KeyValuePair<SidebarMode, Rectangle>(SidebarMode.Settings, new Rectangle(7, Math.Max(12, Height - 46), 32, 32)));
            return list;
        }
        private string Glyph(SidebarMode m)
        {
            switch (m) { case SidebarMode.Explorer: return "\uE8B7"; case SidebarMode.Search: return "\uE721"; case SidebarMode.Recent: return "\uE81C"; case SidebarMode.Favorites: return "\uE734"; case SidebarMode.Outline: return "\uE8FD"; default: return "\uE713"; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgTop);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            foreach (KeyValuePair<SidebarMode, Rectangle> b in Buttons())
            {
                Rectangle r = b.Value; bool active = SidebarVisible && ActiveMode == b.Key; bool h = hover == b.Key.ToString();
                if (active) { UiDraw.FillRound(g, r, 8, p.BgSell); using (SolidBrush sb = new SolidBrush(p.Accent)) g.FillRectangle(sb, 0, r.Y + 7, 3, r.Height - 14); }
                else if (h) UiDraw.FillRound(g, r, 8, p.BgHover);
                UiDraw.Icon(g, Glyph(b.Key), UiFonts.IconLarge, active ? p.Accent : (h ? p.Text : p.TextMuted), r);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); string h = "";
            foreach (KeyValuePair<SidebarMode, Rectangle> b in Buttons()) if (b.Value.Contains(e.Location)) h = b.Key.ToString();
            if (h != hover) { hover = h; Cursor = h == "" ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = ""; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return;
            foreach (KeyValuePair<SidebarMode, Rectangle> b in Buttons()) if (b.Value.Contains(e.Location)) { if (Selected != null) Selected(b.Key); return; }
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }

    public sealed class TabStrip : DpiControl
    {
        public event Action<TabItem> TabSelected;
        public event Action<TabItem> TabCloseRequested;
        public event Action NewRequested;
        public event Action<TabItem, Point> ContextRequested;
        public List<TabItem> Tabs = new List<TabItem>();
        public TabItem ActiveTab;
        private string hoverPart = "";
        private int scrollX = 0;

        private sealed class TabRect { public TabItem Tab; public Rectangle Bounds; public Rectangle Close; public Rectangle Hit; public bool Active; }
        private List<TabRect> layout = new List<TabRect>();
        private Rectangle plusRect;

        public TabStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 36; BackColor = Palette.Current.BgPanel;
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgPanel; Rebuild(); Invalidate(); }
        public void Rebuild()
        {
            layout.Clear(); int x = 8 - scrollX; int maxX = Width - 44;
            foreach (TabItem t in Tabs)
            {
                string title = t.DisplayTitle + (t.IsDirty ? " ●" : "");
                int tw = UiDraw.TextSize(title, UiFonts.Body).Width;
                int w = Math.Max(96, Math.Min(196, tw + 64));
                TabRect r = new TabRect(); r.Tab = t; r.Active = t == ActiveTab;
                r.Bounds = new Rectangle(x, 0, w, Height - 1); r.Hit = new Rectangle(x, 0, w, Height);
                r.Close = new Rectangle(x + w - 28, 7, 22, 22);
                layout.Add(r); x += w + 1;
            }
            plusRect = new Rectangle(Math.Max(8, x + 2), 5, 28, 26);
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Rebuild(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgPanel);
            if (layout.Count == 0) { } // Rebuild called by owner
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            g.SetClip(new Rectangle(0, 0, Width, Height));
            foreach (TabRect r in layout)
            {
                if (r.Bounds.Right < 0 || r.Bounds.X > Width) continue;
                TabItem t = r.Tab; bool h = hoverPart == "tab:" + t.Key; bool closeH = hoverPart == "close:" + t.Key;
                Color bg = r.Active ? p.Bg : (h ? p.BgHover : p.BgPanel);
                using (SolidBrush sb = new SolidBrush(bg)) g.FillRectangle(sb, r.Bounds);
                if (r.Active) using (SolidBrush sb = new SolidBrush(p.Accent)) g.FillRectangle(sb, r.Bounds.X, Height - 3, r.Bounds.Width, 2);
                Color accent = FileClassifier.Accent(t.Kind, t.Path ?? t.Title);
                Rectangle badge = new Rectangle(r.Bounds.X + 10, 9, 26, 18);
                UiDraw.FillRound(g, badge, 4, UiDraw.Alpha(accent, 34));
                UiDraw.Text(g, FileClassifier.Badge(t.Kind, t.Path ?? t.Title), UiFonts.Tiny, accent, badge, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                Rectangle titleRect = new Rectangle(r.Bounds.X + 42, r.Bounds.Y, r.Bounds.Width - 42 - (t.IsDirty && !h ? 28 : 32), r.Bounds.Height);
                UiDraw.Text(g, t.DisplayTitle, r.Active ? UiFonts.Body : UiFonts.Body, r.Active ? p.Text : p.TextMuted, titleRect, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                if (t.IsDirty && !h && !closeH)
                {
                    using (SolidBrush sb = new SolidBrush(p.Amber)) g.FillEllipse(sb, r.Close.X + 7, r.Close.Y + 7, 7, 7);
                }
                else
                {
                    if (closeH) UiDraw.FillRound(g, r.Close, 5, p.BgHover);
                    UiDraw.Icon(g, "\uE8BB", UiFonts.IconSmall, closeH || r.Active ? p.Text : p.TextDim, r.Close);
                }
                if (r.Hit.Contains(PointToClient(Cursor.Position)) && hoverPart.StartsWith("tab:") && hoverPart != "tab:" + t.Key) { using (SolidBrush sb = new SolidBrush(p.Border)) g.FillRectangle(sb, r.Bounds.Right, 9, 1, Height - 18); }
            }
            if (hoverPart == "plus") UiDraw.FillRound(g, plusRect, 6, p.BgHover);
            UiDraw.Icon(g, "\uE710", UiFonts.Icon, hoverPart == "plus" ? p.Text : p.TextMuted, plusRect);
            g.ResetClip();
        }
        private string Hit(Point pt, out TabItem closeTab)
        {
            closeTab = null;
            foreach (TabRect r in layout)
            {
                if (r.Close.Contains(pt) && r.Bounds.Contains(pt)) { closeTab = r.Tab; return "close:" + r.Tab.Key; }
                if (r.Hit.Contains(pt)) return "tab:" + r.Tab.Key;
            }
            if (plusRect.Contains(pt)) return "plus";
            return "";
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); TabItem dummy; string h = Hit(e.Location, out dummy);
            if (h != hoverPart) { hoverPart = h; Cursor = h == "" ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverPart = ""; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            TabItem closeTab; string h = Hit(e.Location, out closeTab);
            if (e.Button == MouseButtons.Middle)
            {
                foreach (TabRect r in layout) if (r.Hit.Contains(e.Location)) { if (TabCloseRequested != null) TabCloseRequested(r.Tab); return; }
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                foreach (TabRect r in layout) if (r.Hit.Contains(e.Location)) { if (ContextRequested != null) ContextRequested(r.Tab, PointToScreen(e.Location)); return; }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (h == "plus") { if (NewRequested != null) NewRequested(); return; }
            if (closeTab != null) { if (TabCloseRequested != null) TabCloseRequested(closeTab); return; }
            if (h.StartsWith("tab:")) { foreach (TabRect r in layout) if ("tab:" + r.Tab.Key == h) { if (TabSelected != null) TabSelected(r.Tab); return; } }
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (layout.Count == 0) return;
            int content = layout[layout.Count - 1].Bounds.Right + 40;
            int max = Math.Max(0, content - Width);
            scrollX = Math.Max(0, Math.Min(max, scrollX - e.Delta / 2));
            Rebuild(); Invalidate();
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }

    public sealed class BarButton
    {
        public string Key; public string Label; public string Icon; public bool Active; public bool Enabled = true;
        public BarButton(string key, string label, string icon, bool active, bool enabled) { Key = key; Label = label; Icon = icon; Active = active; Enabled = enabled; }
    }

    public sealed class PathToolbar : DpiControl
    {
        public event Action<string> ModeClicked;
        public event Action<string> ActionClicked;
        public string PathText = "";
        public List<BarButton> ModeButtons = new List<BarButton>();
        public List<BarButton> ActionButtons = new List<BarButton>();
        private string hover = "";
        private List<KeyValuePair<BarButton, Rectangle>> hits = new List<KeyValuePair<BarButton, Rectangle>>();

        public PathToolbar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 38; BackColor = Palette.Current.BgPanel;
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgPanel; Invalidate(); }
        private static string Glyph(string key)
        {
            switch (key) { case "save": return "\uE74E"; case "find": return "\uE721"; case "refresh": return "\uE72C"; case "external": return "\uE8A7"; case "favorite": return "\uE734"; case "favorite-on": return "\uE735"; case "zoomfit": return "\uE9A6"; case "zoom1": return "\uE71D"; case "browser": return "\uE774"; case "officeweb": return "\uE774"; default: return ""; }
        }
        private int MeasureButton(Graphics g, BarButton b, bool mode)
        {
            string glyph = mode ? "" : Glyph(b.Icon);
            int tw = UiDraw.TextSize(b.Label ?? "", UiFonts.Body).Width;
            return (glyph.Length > 0 ? 24 : 0) + tw + (mode ? 22 : 18);
        }
        private void LayoutButtons(Graphics g)
        {
            hits.Clear(); int right = Width - 12;
            List<BarButton> actions = ActionButtons ?? new List<BarButton>();
            for (int i = actions.Count - 1; i >= 0; i--)
            {
                BarButton b = actions[i]; int w = MeasureButton(g, b, false);
                if (right - w < 90) break;
                Rectangle r = new Rectangle(right - w, 5, w, 28); hits.Add(new KeyValuePair<BarButton, Rectangle>(b, r)); right -= w + 4;
            }
            right -= 6;
            List<BarButton> modes = ModeButtons ?? new List<BarButton>();
            for (int i = modes.Count - 1; i >= 0; i--)
            {
                BarButton b = modes[i]; int w = MeasureButton(g, b, true);
                if (right - w < 48) break;
                Rectangle r = new Rectangle(right - w, 5, w, 28); hits.Add(new KeyValuePair<BarButton, Rectangle>(b, r)); right -= w + 2;
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgPanel);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            LayoutButtons(g);
            int rightLimit = Width - 12; foreach (KeyValuePair<BarButton, Rectangle> h in hits) rightLimit = Math.Min(rightLimit, h.Value.X);
            Rectangle pathRect = new Rectangle(16, 0, Math.Max(40, rightLimit - 24), Height);
            string path = string.IsNullOrEmpty(PathText) ? "" : PathText.Replace("/", " › ").Replace("\\", " › ");
            UiDraw.Text(g, path, UiFonts.Small, p.TextMuted, pathRect, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            foreach (KeyValuePair<BarButton, Rectangle> h in hits)
            {
                BarButton b = h.Key; Rectangle r = h.Value; bool hovered = hover == b.Key; bool mode = (ModeButtons ?? new List<BarButton>()).Contains(b);
                if (!b.Enabled) { }
                else if (b.Active && mode) { UiDraw.FillRound(g, r, 6, p.BgSell); UiDraw.StrokeRound(g, r, 6, p.AccentSoft); }
                else if (b.Active) { UiDraw.FillRound(g, r, 6, p.BgSell); }
                else if (hovered) UiDraw.FillRound(g, r, 6, p.BgHover);
                Color col = !b.Enabled ? p.TextDim : (b.Active ? p.Accent : (hovered ? p.Text : p.TextMuted));
                int tx = r.X + (mode ? 11 : 8);
                if (!mode)
                {
                    string glyph = Glyph(b.Icon);
                    if (glyph.Length > 0) { UiDraw.Icon(g, glyph, UiFonts.IconSmall, col, new Rectangle(tx, r.Y, 20, r.Height), false); tx += 22; }
                }
                UiDraw.Text(g, b.Label ?? "", UiFonts.Body, col, new Rectangle(tx, r.Y, r.Right - tx - (mode ? 8 : 6), r.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
        private string Hit(Point pt) { foreach (KeyValuePair<BarButton, Rectangle> h in hits) if (h.Value.Contains(pt)) return h.Key.Key; return ""; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); string h = Hit(e.Location); if (h != hover) { hover = h; Cursor = h == "" ? Cursors.Default : Cursors.Hand; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = ""; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return;
            foreach (KeyValuePair<BarButton, Rectangle> h in hits) if (h.Value.Contains(e.Location))
            {
                if (!h.Key.Enabled) return;
                bool mode = (ModeButtons ?? new List<BarButton>()).Contains(h.Key);
                if (mode) { if (ModeClicked != null) ModeClicked(h.Key.Key); }
                else { if (ActionClicked != null) ActionClicked(h.Key.Key); }
                return;
            }
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }

    public sealed class StatusBar : DpiControl
    {
        private string left = "就绪", detail = "", cursor = "", right = "";
        private Color tone = Palette.Current.Green;
        public StatusBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 26; BackColor = Palette.Current.BgTop;
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgTop; Invalidate(); }
        public void Set(string leftText, Color toneColor, string detailText, string cursorText, string rightText)
        {
            bool changed = left != leftText || detail != detailText || cursor != cursorText || right != rightText || tone != toneColor;
            left = leftText ?? ""; tone = toneColor; detail = detailText ?? ""; cursor = cursorText ?? ""; right = rightText ?? "";
            if (changed) Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgTop);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, 0, Width, 0);
            using (SolidBrush b = new SolidBrush(tone)) g.FillEllipse(b, 12, Height / 2 - 3, 6, 6);
            Size ls = UiDraw.TextSize(left, UiFonts.Body);
            UiDraw.Text(g, left, UiFonts.Body, p.Text, new Rectangle(24, 0, Math.Min(Width / 3, ls.Width + 8), Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            int rx = Width - 12;
            Size rs = UiDraw.TextSize(right, UiFonts.Small);
            int rightW = Math.Min(Width / 2, rs.Width + 8);
            UiDraw.Text(g, right, UiFonts.Small, p.TextDim, new Rectangle(rx - rightW, 0, rightW, Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            rx -= rightW + 14;
            Size cs = UiDraw.TextSize(cursor, UiFonts.Small);
            int cursorW = Math.Min(Width / 3, cs.Width + 8);
            if (cursor.Length > 0) { UiDraw.Text(g, cursor, UiFonts.Small, p.TextDim, new Rectangle(rx - cursorW, 0, cursorW, Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding); rx -= cursorW + 12; }
            int detailX = Math.Min(Width / 4, ls.Width + 34);
            int detailW = Math.Max(0, rx - detailX - 12);
            if (detailW > 20) UiDraw.Text(g, detail, UiFonts.Small, p.TextMuted, new Rectangle(detailX, 0, detailW, Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }
}
