using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    public enum SidebarMode { Explorer, Search, Recent, Favorites, Outline, Settings }

    /// <summary>Top chrome, aligned with the original 1.1.2 titlebar.</summary>
    public sealed class TopBar : DpiControl
    {
        public event Action<string> Command;
        private string hover = "";
        private readonly Icon appIcon;

        public TopBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 44; BackColor = Palette.Current.BgTop;
            try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgTop; Invalidate(); }

        private Rectangle SearchRect()
        {
            int w = Math.Min(420, Math.Max(180, Width * 31 / 100));
            return new Rectangle((Width - w) / 2, 8, w, 27);
        }

        private List<KeyValuePair<string, Rectangle>> Buttons()
        {
            List<KeyValuePair<string, Rectangle>> list = new List<KeyValuePair<string, Rectangle>>();
            // Leave the outer 5 logical pixels free for the borderless resize rim.
            int x = Width - 6;
            Rectangle close = new Rectangle(x - 40, 7, 40, 30); x -= 40;
            Rectangle max = new Rectangle(x - 40, 7, 40, 30); x -= 40;
            Rectangle min = new Rectangle(x - 40, 7, 40, 30); x -= 40;
            x -= 6; // .win-controls margin-left
            list.Add(new KeyValuePair<string, Rectangle>("min", min));
            list.Add(new KeyValuePair<string, Rectangle>("max", max));
            list.Add(new KeyValuePair<string, Rectangle>("close", close));
            list.Add(new KeyValuePair<string, Rectangle>("shortcuts", new Rectangle(x - 27, 8, 27, 27))); x -= 29;
            list.Add(new KeyValuePair<string, Rectangle>("theme", new Rectangle(x - 27, 8, 27, 27))); x -= 29;
            list.Add(new KeyValuePair<string, Rectangle>("new", new Rectangle(x - 27, 8, 27, 27)));
            return list;
        }

        public Point NewButtonAnchorScreen()
        {
            foreach (KeyValuePair<string, Rectangle> b in Buttons())
                if (b.Key == "new") return PointToScreen(new Point(b.Value.X, b.Value.Bottom));
            return PointToScreen(new Point(Width - 190, Height));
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
            Graphics g = UiDpi.BeginPaint(e.Graphics);
            using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Height), p.BgElev, p.BgTop, LinearGradientMode.Vertical))
                g.FillRectangle(bg, 0, 0, Width, Height);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            if (appIcon != null) { try { UiDraw.IconImage(g, appIcon, new Rectangle(12, 9, 26, 26)); } catch { } }
            UiDraw.Text(g, "FileMeow", UiFonts.Title, p.Text, new Rectangle(46, 0, 140, Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            Rectangle sr = SearchRect();
            bool searchHover = hover == "search";
            UiDraw.FillRound(g, sr, 8, p.BgInput);
            UiDraw.StrokeRound(g, sr, 8, searchHover ? p.AccentSoft : p.Border);
            FileIcons.Draw(g, "search", searchHover ? p.TextMuted : p.TextDim, new Rectangle(sr.X + 10, sr.Y + (sr.Height - 14) / 2, 14, 14));
            UiDraw.Text(g, "搜索文件…", UiFonts.Body, searchHover ? p.TextMuted : p.TextDim, new Rectangle(sr.X + 31, sr.Y, Math.Max(20, sr.Width - 40), sr.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            foreach (KeyValuePair<string, Rectangle> b in Buttons())
            {
                string k = b.Key; Rectangle r = b.Value; bool h = hover == k;
                bool win = k == "min" || k == "max" || k == "close";
                if (k == "close" && h) UiDraw.FillRound(g, r, 5, p.Danger);
                else if (h) UiDraw.FillRound(g, win ? r : Rectangle.Inflate(r, -1, -1), 5, p.BgActive);
                Color col = k == "close" && h ? Color.White : (h ? p.Text : (k == "theme" || k == "new" || k == "shortcuts" ? p.TextMuted : p.Text));
                if (win)
                {
                    DrawWindowGlyph(g, k, r, col);
                }
                else
                {
                    string name = k == "min" ? "close" : k == "new" ? "plus" : k == "theme" ? (p.IsLight ? "sun" : "moon") : "keyboard";
                    FileIcons.Draw(g, name, col, new Rectangle(r.X + (r.Width - 15) / 2, r.Y + (r.Height - 15) / 2, 15, 15));
                }
            }
        }

        private void DrawWindowGlyph(Graphics g, string key, Rectangle r, Color col)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (Pen pen = new Pen(col, 1.15f))
            {
                if (key == "min")
                {
                    g.DrawLine(pen, cx - 5f, cy, cx + 5f, cy);
                }
                else if (key == "max")
                {
                    Form f = FindForm();
                    bool restored = f != null && f.WindowState == FormWindowState.Maximized;
                    if (restored)
                    {
                        g.DrawRectangle(pen, cx - 3.5f, cy - 5f, 8f, 8f);
                        g.DrawLine(pen, cx - 5f, cy - 3.5f, cx - 5f, cy + 5f);
                        g.DrawLine(pen, cx - 5f, cy + 5f, cx + 3.5f, cy + 5f);
                    }
                    else g.DrawRectangle(pen, cx - 5f, cy - 5f, 10f, 10f);
                }
                else if (key == "close")
                {
                    g.DrawLine(pen, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f);
                    g.DrawLine(pen, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f);
                }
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
            for (int i = 0; i < topModes.Length; i++) list.Add(new KeyValuePair<SidebarMode, Rectangle>(topModes[i], new Rectangle(6, 8 + i * 37, 34, 34)));
            list.Add(new KeyValuePair<SidebarMode, Rectangle>(SidebarMode.Settings, new Rectangle(6, Math.Max(8, Height - 42), 34, 34)));
            return list;
        }
        private string IconName(SidebarMode m)
        {
            switch (m)
            {
                case SidebarMode.Explorer: return "files";
                case SidebarMode.Search: return "search";
                case SidebarMode.Recent: return "history";
                case SidebarMode.Favorites: return "star";
                case SidebarMode.Outline: return "outline";
                default: return "settings";
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgTop);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            foreach (KeyValuePair<SidebarMode, Rectangle> b in Buttons())
            {
                Rectangle r = b.Value; bool active = SidebarVisible && ActiveMode == b.Key; bool h = hover == b.Key.ToString();
                if (active)
                {
                    UiDraw.FillRound(g, r, 8, p.BgSell);
                    using (SolidBrush sb = new SolidBrush(p.Accent)) g.FillRectangle(sb, 0, r.Y + 7, 2.5f, r.Height - 14);
                }
                else if (h) UiDraw.FillRound(g, r, 8, p.BgHover);
                FileIcons.Draw(g, IconName(b.Key), active ? p.Accent : (h ? p.Text : p.TextDim), new Rectangle(r.X + (r.Width - 19) / 2, r.Y + (r.Height - 19) / 2, 19, 19));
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

    public sealed class BarButton
    {
        public string Key; public string Label; public string Icon; public bool Active; public bool Enabled = true;
        public BarButton(string key, string label, string icon, bool active, bool enabled) { Key = key; Label = label; Icon = icon; Active = active; Enabled = enabled; }
    }

    /// <summary>Original-style tab strip: file icons + the 104px Preview/Source/Split segment and favorite star.</summary>
    public sealed class TabStrip : DpiControl
    {
        public event Action<TabItem> TabSelected;
        public event Action<TabItem> TabCloseRequested;
        public event Action<TabItem, Point> ContextRequested;
        public event Action<string> ModeClicked;
        public event Action FavoriteClicked;
        public event Action<List<TabItem>> TabsReordered;
        public List<TabItem> Tabs = new List<TabItem>();
        public TabItem ActiveTab;
        public List<BarButton> ModeButtons = new List<BarButton>();
        public bool Favorite;
        public bool FavoriteEnabled;
        public bool PrintEnabled;
        public event Action PrintClicked;
        public PdfDocumentView PdfView;
        private readonly TextBox pdfPageEditor = new TextBox();
        private bool pdfEditingPage;
        private string hoverPart = "";
        private int scrollX = 0;
        private TabItem shownActive;
        private const int ScrollbarThumbH = 4;
        private const int ScrollbarHitH = 7;
        private const int ScrollbarMinThumbW = 32;
        private const int TabDragThreshold = 5;
        private Rectangle scrollTrackRect;
        private Rectangle scrollThumbRect;
        private bool scrollThumbDragging;
        private int scrollThumbGrab;
        private TabItem dragTab;
        private bool draggingTab;
        private List<TabItem> dragStartOrder;
        private int dragStartScrollX;
        private Point dragStart;
        private Point dragPoint;
        private int dragOffsetX;
        private int dragWidth;
        private int dragAutoDirection;
        private readonly System.Windows.Forms.Timer dragAutoTimer = new System.Windows.Forms.Timer();

        private sealed class TabRect { public TabItem Tab; public Rectangle Bounds; public Rectangle Close; public Rectangle Hit; public bool Active; }
        private List<TabRect> layout = new List<TabRect>();
        private List<KeyValuePair<BarButton, Rectangle>> modeHits = new List<KeyValuePair<BarButton, Rectangle>>();
        private Rectangle modeSegRect;
        private Rectangle pdfMinusRect;
        private Rectangle pdfPlusRect;
        private Rectangle pdfPageRect;
        private Rectangle favoriteRect;
        private Rectangle printRect;
        private const int ModeSegW = 104;
        private const int PdfSegW = 132;
        private int RightSectionW { get { return 8 + (PdfView != null ? PdfSegW : ModeSegW) + 6 + 27 + 2 + 27 + 8; } }

        public TabStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 33; BackColor = Palette.Current.BgTop;
            pdfPageEditor.Visible = false;
            pdfPageEditor.BorderStyle = BorderStyle.None;
            pdfPageEditor.AutoSize = false;
            pdfPageEditor.Font = UiFonts.Small;
            pdfPageEditor.TextAlign = HorizontalAlignment.Center;
            pdfPageEditor.Margin = new Padding(0);
            pdfPageEditor.BackColor = Palette.Current.BgInput;
            pdfPageEditor.ForeColor = Palette.Current.Text;
            pdfPageEditor.KeyDown += PdfPageEditorKeyDown;
            pdfPageEditor.LostFocus += delegate { if (pdfEditingPage) CommitPdfPageEdit(false); };
            Controls.Add(pdfPageEditor);
            Palette.Changed += PaletteChanged;
            dragAutoTimer.Interval = 35;
            dragAutoTimer.Tick += delegate { DragAutoTick(); };
        }
        private void PaletteChanged(object sender, EventArgs e)
        {
            BackColor = Palette.Current.BgTop;
            pdfPageEditor.BackColor = Palette.Current.BgInput;
            pdfPageEditor.ForeColor = Palette.Current.Text;
            Rebuild(); Invalidate();
        }

        public void Rebuild()
        {
            // Reveal an off-screen active tab when the selection changes, but
            // not on every repaint/status refresh: otherwise scrolling the
            // strip to inspect later files would immediately snap back.
            bool reveal = !ReferenceEquals(shownActive, ActiveTab);
            shownActive = ActiveTab;
            RebuildCore(reveal);
        }

        private void RebuildCore(bool revealActive)
        {
            modeHits.Clear();
            printRect = new Rectangle(Width - 8 - 27, (Height - 27) / 2, 27, 27);
            favoriteRect = new Rectangle(printRect.X - 2 - 27, (Height - 27) / 2, 27, 27);
            int segW = PdfView != null ? PdfSegW : ModeSegW;
            modeSegRect = new Rectangle(favoriteRect.X - 6 - segW, (Height - 28) / 2, segW, 28);
            if (PdfView != null)
            {
                int by = modeSegRect.Y + 3, bh = modeSegRect.Height - 6;
                pdfMinusRect = new Rectangle(modeSegRect.X + 3, by, 27, bh);
                pdfPlusRect = new Rectangle(pdfMinusRect.Right + 1, by, 27, bh);
                int px = pdfPlusRect.Right + 3;
                pdfPageRect = new Rectangle(px, by, Math.Max(1, modeSegRect.Right - 3 - px), bh);
                if (pdfEditingPage) pdfPageEditor.Bounds = UiDpi.P(pdfPageRect);
            }
            else { pdfMinusRect = pdfPlusRect = pdfPageRect = Rectangle.Empty; }
            Rectangle inner = new Rectangle(modeSegRect.X + 3, modeSegRect.Y + 3, modeSegRect.Width - 6, modeSegRect.Height - 6);
            List<BarButton> modes = ModeButtons ?? new List<BarButton>();
            if (modes.Count == 0)
            {
                inner = new Rectangle(inner.X, inner.Y, Math.Max(1, inner.Width), Math.Max(1, inner.Height));
            }
            else
            {
                for (int i = 0; i < modes.Count; i++)
                {
                    int x0 = inner.X + inner.Width * i / modes.Count;
                    int x1 = inner.X + inner.Width * (i + 1) / modes.Count;
                    modeHits.Add(new KeyValuePair<BarButton, Rectangle>(modes[i], new Rectangle(x0, inner.Y, Math.Max(1, x1 - x0), inner.Height)));
                }
            }
            int maxX = ViewportWidth();
            BuildTabLayout();
            // Keep the active tab reachable after a selection change (and after
            // a resize). Wheel/scrollbar movement deliberately skips this path.
            if (revealActive)
            {
                TabRect activeRect = null;
                foreach (TabRect item in layout) if (item.Active) { activeRect = item; break; }
                if (activeRect != null && maxX > 0)
                {
                    if (activeRect.Bounds.X < 0) scrollX = Math.Max(0, scrollX + activeRect.Bounds.X);
                    else if (activeRect.Bounds.Right > maxX) scrollX += activeRect.Bounds.Right - maxX;
                }
            }
            int maxScroll = Math.Max(0, TabContentWidth() - maxX);
            scrollX = Math.Max(0, Math.Min(maxScroll, scrollX));
            BuildTabLayout();
        }
        private int TabWidth(TabItem t)
        {
            string title = t.DisplayTitle;
            Font tf = t.IsDirty ? UiFonts.BodyItalic : UiFonts.Body;
            int tw = UiDraw.TextSize(title, tf).Width;
            return Math.Max(96, Math.Min(220, tw + 56));
        }
        private int TabContentWidth()
        {
            int total = 0;
            foreach (TabItem t in Tabs) total += TabWidth(t);
            return total;
        }
        private void BuildTabLayout()
        {
            layout.Clear();
            // The original .tabs strip is flush with the workspace/rail edge;
            // there is no artificial left gutter before the first tab.
            int x = -scrollX;
            foreach (TabItem t in Tabs)
            {
                int w = TabWidth(t);
                TabRect r = new TabRect(); r.Tab = t; r.Active = t == ActiveTab;
                r.Bounds = new Rectangle(x, 0, w, Height); r.Hit = new Rectangle(x, 0, w, Height);
                r.Close = new Rectangle(x + w - 26, (Height - 18) / 2, 18, 18);
                layout.Add(r); x += w;
            }
            UpdateScrollbarMetrics();
        }
        private int ViewportWidth()
        {
            return Math.Max(0, Width - RightSectionW);
        }
        private void UpdateScrollbarMetrics()
        {
            int view = ViewportWidth();
            int total = TabContentWidth();
            if (view <= 0 || total <= view + 1)
            {
                scrollTrackRect = scrollThumbRect = Rectangle.Empty;
                return;
            }
            int thumbW = Math.Max(ScrollbarMinThumbW, (int)Math.Round((double)view * view / total));
            thumbW = Math.Min(view, thumbW);
            int range = Math.Max(0, view - thumbW);
            int maxScroll = Math.Max(1, total - view);
            int thumbX = range == 0 ? 0 : (int)Math.Round((double)scrollX * range / maxScroll);
            thumbX = Math.Max(0, Math.Min(range, thumbX));
            scrollTrackRect = new Rectangle(0, Height - ScrollbarThumbH, view, ScrollbarThumbH);
            scrollThumbRect = new Rectangle(thumbX, Height - ScrollbarThumbH, thumbW, ScrollbarThumbH);
        }
        private bool SetScrollX(int value)
        {
            int max = Math.Max(0, TabContentWidth() - ViewportWidth());
            int next = Math.Max(0, Math.Min(max, value));
            if (next == scrollX) return false;
            scrollX = next;
            BuildTabLayout();
            Invalidate();
            return true;
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // A narrower window can hide the active tab; a wider one may remove
            // the scrollbar altogether.
            RebuildCore(true);
        }
        private bool TextMode
        {
            get
            {
                if (ModeButtons == null || ModeButtons.Count != 3) return false;
                return ModeButtons[0].Key == "preview" && ModeButtons[1].Key == "source" && ModeButtons[2].Key == "split";
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgTop);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            // Tabs live in their own scroll/clip region like the original
            // .tabs flex child; the fixed Preview/Source/Split controls must
            // never be overdrawn by an overflowing tab.
            int tabsClipW = TabsClipWidth();
            g.SetClip(new Rectangle(0, 0, tabsClipW, Height));
            foreach (TabRect r in layout)
            {
                if (r.Bounds.Right < 0 || r.Bounds.X >= tabsClipW) continue;
                TabItem t = r.Tab; bool h = hoverPart == "tab:" + t.Key; bool closeH = hoverPart == "close:" + t.Key;
                if (draggingTab && ReferenceEquals(t, dragTab))
                {
                    // The dragged tab becomes the drop slot in its new place;
                    // the lifted copy below follows the pointer.
                    Rectangle slot = Rectangle.Inflate(r.Bounds, -4, -4);
                    UiDraw.FillRound(g, slot, 5, p.IsLight ? p.BgElev : p.BgHover);
                    using (Pen dash = new Pen(p.BorderStrong, 1f))
                    using (GraphicsPath path = UiDraw.Round(new Rectangle(slot.X, slot.Y, Math.Max(1, slot.Width - 1), Math.Max(1, slot.Height - 1)), 5))
                    {
                        dash.DashStyle = DashStyle.Dash;
                        g.DrawPath(dash, path);
                    }
                    continue;
                }
                if (r.Active) { using (SolidBrush sb = new SolidBrush(p.Bg)) g.FillRectangle(sb, r.Bounds); }
                else if (h) { using (SolidBrush sb = new SolidBrush(p.BgHover)) g.FillRectangle(sb, r.Bounds); }
                using (Pen sep = new Pen(r.Active ? p.Border : p.LineSoft))
                {
                    sep.Alignment = PenAlignment.Inset;
                    g.DrawLine(sep, r.Bounds.Right - 1, 0, r.Bounds.Right - 1, Height - 1);
                }
                if (r.Active) using (SolidBrush sb = new SolidBrush(p.Accent)) g.FillRectangle(sb, r.Bounds.X, 0, r.Bounds.Width - 1, 2);
                Color accent = FileVisual.ColorForPath(t.Path ?? t.Title);
                FileIcons.Draw(g, FileVisual.IconForPath(t.Path ?? t.Title), accent, new Rectangle(r.Bounds.X + 11, (Height - 14) / 2, 14, 14));
                bool showClose = (r.Active || h) && (!t.IsDirty || h || closeH);
                if (t.IsDirty && !h && !closeH)
                {
                    using (SolidBrush sb = new SolidBrush(p.Amber)) g.FillEllipse(sb, r.Close.X + 5, r.Close.Y + 5, 8, 8);
                }
                else if (showClose)
                {
                    if (closeH) UiDraw.FillRound(g, r.Close, 4, p.BgActive);
                    FileIcons.Draw(g, "close", closeH ? p.Text : p.TextDim, new Rectangle(r.Close.X + 3, r.Close.Y + 3, 12, 12));
                }
                Rectangle titleRect = new Rectangle(r.Bounds.X + 31, 0, Math.Max(1, r.Bounds.Width - 31 - 30), Height);
                Color titleColor = r.Active ? p.Text : (h ? p.TextMuted : p.TextDim);
                // GDI TextRenderer ignores Graphics.SetClip at the right-hand
                // edge, so trim the title rectangle itself for a partly
                // visible tab. Otherwise its text paints over Preview/PDF
                // controls after the clip is reset.
                if (titleRect.X < tabsClipW)
                {
                    if (titleRect.Right > tabsClipW) titleRect.Width = Math.Max(1, tabsClipW - titleRect.X);
                    UiDraw.Text(g, t.DisplayTitle, t.IsDirty ? UiFonts.BodyItalic : UiFonts.Body, titleColor, titleRect, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
            }
            g.ResetClip();

            // right hand controls: 104px mode segment + favorite star (original style)
            if (modeSegRect.X > 0)
            {
                using (Pen pen = new Pen(p.LineSoft)) g.DrawLine(pen, modeSegRect.X - 8, 0, modeSegRect.X - 8, Height - 1);
                UiDraw.FillRound(g, modeSegRect, 7, p.IsLight ? p.BgElev : p.BgInput);
                UiDraw.StrokeRound(g, modeSegRect, 7, p.Border);
                List<BarButton> modes = ModeButtons ?? new List<BarButton>();
                if (PdfView != null)
                {
                    DrawPdfControls(g, p);
                }
                else if (modes.Count == 0)
                {
                    // Preview-only formats show the eye + "Preview" label in the fixed segment.
                    FileIcons.Draw(g, "eye", ActiveTab == null ? p.TextDim : p.Accent, new Rectangle(modeSegRect.X + 10, modeSegRect.Y + 7, 14, 14));
                    UiDraw.Text(g, "Preview", UiFonts.Small, ActiveTab == null ? p.TextDim : p.Accent, new Rectangle(modeSegRect.X + 29, modeSegRect.Y + 2, modeSegRect.Width - 34, modeSegRect.Height - 4), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                else
                {
                    for (int i = 0; i < modeHits.Count; i++)
                    {
                        BarButton b = modeHits[i].Key; Rectangle r = modeHits[i].Value; bool h = hoverPart == "mode:" + b.Key;
                        if (b.Active) UiDraw.FillRound(g, Rectangle.Inflate(r, -1, -1), 5, p.BgSell);
                        else if (h && b.Enabled) UiDraw.FillRound(g, Rectangle.Inflate(r, -1, -1), 5, p.BgHover);
                        Color col = !b.Enabled ? p.TextFaint : (b.Active ? p.Accent : (h ? p.Text : p.TextDim));
                        if (TextMode)
                        {
                            string icon = b.Key == "preview" ? "eye" : (b.Key == "source" ? "code" : "split");
                            int size = b.Key == "source" ? 15 : 14;
                            FileIcons.Draw(g, icon, col, new Rectangle(r.X + (r.Width - size) / 2, r.Y + (r.Height - size) / 2, size, size));
                        }
                        else
                        {
                            string label = b.Label ?? "";
                            Size ts = UiDraw.TextSize(label, UiFonts.Small);
                            int tw = ts.Width;
                            int total = 14 + (tw > 0 ? 5 + tw : 0);
                            int sx = r.X + Math.Max(2, (r.Width - total) / 2);
                            if (b.Key == "preview") FileIcons.Draw(g, "eye", col, new Rectangle(sx, r.Y + (r.Height - 14) / 2, 14, 14));
                            if (tw > 0) UiDraw.Text(g, label, UiFonts.Small, col, new Rectangle(sx + (b.Key == "preview" ? 19 : 0), r.Y, Math.Max(1, tw + 2), r.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                        }
                    }
                }

                bool favHover = hoverPart == "favorite";
                if (favHover && FavoriteEnabled) UiDraw.FillRound(g, Rectangle.Inflate(favoriteRect, -2, -2), 6, p.BgHover);
                FileIcons.Draw(g, "star", !FavoriteEnabled ? p.TextFaint : (Favorite ? p.Accent : (favHover ? p.Text : p.TextMuted)), new Rectangle(favoriteRect.X + 6, favoriteRect.Y + 6, 15, 15));
                bool printHover = hoverPart == "print";
                if (printHover && PrintEnabled) UiDraw.FillRound(g, Rectangle.Inflate(printRect, -2, -2), 6, p.BgHover);
                FileIcons.Draw(g, "printer", !PrintEnabled ? p.TextFaint : (printHover ? p.Text : p.TextMuted), new Rectangle(printRect.X + 6, printRect.Y + 6, 15, 15));
            }
            g.ResetClip();
            DrawScrollbar(g, p);
            DrawTabGhost(g, p);
        }
        private int TabsClipWidth()
        {
            return ViewportWidth();
        }
        private void DrawScrollbar(Graphics g, Palette p)
        {
            if (scrollThumbRect.IsEmpty) return;
            using (SolidBrush track = new SolidBrush(p.IsLight ? p.BgRaised : p.BgInput))
                g.FillRectangle(track, scrollTrackRect);
            Color thumbColor = scrollThumbDragging ? p.Accent : (hoverPart == "scroll" ? p.TextMuted : p.BorderStrong);
            UiDraw.FillRound(g, scrollThumbRect, ScrollbarThumbH / 2, thumbColor);
        }
        private void DrawTabGhost(Graphics g, Palette p)
        {
            if (!draggingTab || dragTab == null) return;
            int gx = dragPoint.X - dragOffsetX;
            int gy = dragPoint.Y - dragStart.Y;
            Rectangle r = new Rectangle(gx, gy, dragWidth, Height);
            UiDraw.FillRound(g, new Rectangle(gx + 1, gy + 2, dragWidth, Height), 6, p.Shadow);
            UiDraw.FillRound(g, r, 6, p.IsLight ? p.BgOverlay : p.BgRaised);
            UiDraw.StrokeRound(g, r, 6, p.Accent, 1.3f);
            Color accent = FileVisual.ColorForPath(dragTab.Path ?? dragTab.Title);
            FileIcons.Draw(g, FileVisual.IconForPath(dragTab.Path ?? dragTab.Title), accent, new Rectangle(r.X + 11, (Height - 14) / 2, 14, 14));
            Rectangle titleRect = new Rectangle(r.X + 31, 0, Math.Max(1, r.Width - 31 - 26), Height);
            UiDraw.Text(g, dragTab.DisplayTitle, dragTab.IsDirty ? UiFonts.BodyItalic : UiFonts.Body, p.Text, titleRect,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        private void DrawPdfControls(Graphics g, Palette p)
        {
            PdfDocumentView pdf = PdfView;
            bool minusHover = hoverPart == "pdf-minus" && pdf.CanZoomOut;
            bool plusHover = hoverPart == "pdf-plus" && pdf.CanZoomIn;
            bool pageHover = hoverPart == "pdf-page";
            if (minusHover) UiDraw.FillRound(g, pdfMinusRect, 5, p.BgHover);
            if (plusHover) UiDraw.FillRound(g, pdfPlusRect, 5, p.BgHover);
            if (pageHover) UiDraw.FillRound(g, pdfPageRect, 5, p.BgHover);
            DrawPdfSign(g, pdfMinusRect, false, !pdf.CanZoomOut ? p.TextFaint : (minusHover ? p.Text : p.TextMuted));
            DrawPdfSign(g, pdfPlusRect, true, !pdf.CanZoomIn ? p.TextFaint : (plusHover ? p.Text : p.TextMuted));
            using (Pen sep = new Pen(p.Border))
                g.DrawLine(sep, pdfPageRect.X - 1.5f, modeSegRect.Y + 8, pdfPageRect.X - 1.5f, modeSegRect.Bottom - 8);
            if (!pdfEditingPage)
            {
                string label = pdf.CurrentPage + "/" + pdf.PageCount;
                UiDraw.Text(g, label, UiFonts.Small, pageHover ? p.Accent : p.Text, pdfPageRect,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
        private static void DrawPdfSign(Graphics g, Rectangle r, bool plus, Color color)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (Pen pen = new Pen(color, 1.5f))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                g.DrawLine(pen, cx - 4.5f, cy, cx + 4.5f, cy);
                if (plus) g.DrawLine(pen, cx, cy - 4.5f, cx, cy + 4.5f);
            }
        }
        private string Hit(Point pt, out TabItem closeTab)
        {
            closeTab = null;
            if (pt.X >= 0 && pt.X < TabsClipWidth()) foreach (TabRect r in layout)
            {
                if (r.Close.Contains(pt) && r.Bounds.Contains(pt)) { closeTab = r.Tab; return "close:" + r.Tab.Key; }
                if (r.Hit.Contains(pt)) return "tab:" + r.Tab.Key;
            }
            if (PdfView != null)
            {
                if (pdfMinusRect.Contains(pt)) return PdfView.CanZoomOut ? "pdf-minus" : "";
                if (pdfPlusRect.Contains(pt)) return PdfView.CanZoomIn ? "pdf-plus" : "";
                if (pdfPageRect.Contains(pt)) return "pdf-page";
            }
            else foreach (KeyValuePair<BarButton, Rectangle> h in modeHits) if (h.Value.Contains(pt)) return "mode:" + h.Key.Key;
            if (favoriteRect.Contains(pt)) return "favorite";
            if (printRect.Contains(pt)) return "print";
            return "";
        }
        private bool OnScrollbar(Point pt)
        {
            return !scrollTrackRect.IsEmpty && pt.X >= 0 && pt.X < scrollTrackRect.Width
                && pt.Y >= Height - ScrollbarHitH && pt.Y <= Height;
        }
        private void BeginScrollbarDrag(Point pt)
        {
            if (scrollThumbRect.IsEmpty) return;
            if (pt.X >= scrollThumbRect.Left && pt.X < scrollThumbRect.Right) scrollThumbGrab = pt.X - scrollThumbRect.Left;
            else
            {
                scrollThumbGrab = scrollThumbRect.Width / 2;
                DragScrollThumbTo(pt.X);
            }
            scrollThumbDragging = true;
            hoverPart = "scroll";
            Cursor = Cursors.SizeWE;
            Capture = true;
            Invalidate();
        }
        private void DragScrollThumbTo(int mouseX)
        {
            int range = scrollTrackRect.Width - scrollThumbRect.Width;
            if (range <= 0) return;
            int thumbX = Math.Max(0, Math.Min(range, mouseX - scrollThumbGrab));
            int max = Math.Max(0, TabContentWidth() - ViewportWidth());
            int value = (int)Math.Round((double)thumbX * max / range);
            SetScrollX(value);
        }
        private void BeginTabPress(TabItem tab, Point pt)
        {
            dragTab = tab;
            draggingTab = false;
            dragStartOrder = new List<TabItem>(Tabs);
            dragStart = pt;
            dragPoint = pt;
            dragStartScrollX = scrollX;
            dragAutoDirection = 0;
            dragWidth = TabWidth(tab);
            dragOffsetX = 0;
            foreach (TabRect r in layout)
            {
                if (!ReferenceEquals(r.Tab, tab)) continue;
                dragWidth = r.Bounds.Width;
                dragOffsetX = Math.Max(0, Math.Min(dragWidth, pt.X - r.Bounds.X));
                break;
            }
            Cursor = Cursors.Hand;
            Capture = true;
        }
        private void UpdateTabDrag(Point pt)
        {
            dragPoint = pt;
            int view = ViewportWidth();
            if (pt.X <= 24) dragAutoDirection = scrollX > 0 ? -1 : 0;
            else if (pt.X >= view - 24) dragAutoDirection = 1;
            else dragAutoDirection = 0;
            if (dragAutoDirection != 0 && !dragAutoTimer.Enabled) dragAutoTimer.Start();
            else if (dragAutoDirection == 0) dragAutoTimer.Stop();
            ReorderTabDragTo(pt.X);
            Invalidate();
        }
        private void DragAutoTick()
        {
            if (!draggingTab || dragAutoDirection == 0) { dragAutoTimer.Stop(); return; }
            int max = Math.Max(0, TabContentWidth() - ViewportWidth());
            int next = Math.Max(0, Math.Min(max, scrollX + dragAutoDirection * 16));
            if (next == scrollX) { dragAutoTimer.Stop(); return; }
            scrollX = next;
            BuildTabLayout();
            ReorderTabDragTo(dragPoint.X);
            Invalidate();
        }
        private void ReorderTabDragTo(int x)
        {
            if (dragTab == null) return;
            int target = 0;
            foreach (TabRect r in layout)
            {
                if (ReferenceEquals(r.Tab, dragTab)) continue;
                if (x > r.Bounds.X + r.Bounds.Width / 2) target++;
            }
            int current = Tabs.IndexOf(dragTab);
            if (current < 0 || current == target) return;
            Tabs.RemoveAt(current);
            Tabs.Insert(target, dragTab);
            BuildTabLayout();
        }
        private void EndTabDrag(bool commit)
        {
            TabItem dragged = dragTab;
            bool wasDragging = draggingTab;
            List<TabItem> original = dragStartOrder;
            bool orderChanged = false;
            if (wasDragging && original != null && original.Count == Tabs.Count)
            {
                for (int i = 0; i < original.Count; i++)
                    if (!ReferenceEquals(original[i], Tabs[i])) { orderChanged = true; break; }
            }
            dragTab = null;
            draggingTab = false;
            dragStartOrder = null;
            dragAutoDirection = 0;
            dragAutoTimer.Stop();
            if (!commit && original != null)
            {
                Tabs = original;
                scrollX = dragStartScrollX;
            }
            if (Capture) Capture = false;
            dragWidth = 0;
            dragOffsetX = 0;
            hoverPart = "";
            Cursor = Cursors.Default;
            int max = Math.Max(0, TabContentWidth() - ViewportWidth());
            scrollX = Math.Max(0, Math.Min(max, scrollX));
            BuildTabLayout();
            Invalidate();
            if (commit && orderChanged && dragged != null && TabsReordered != null)
                TabsReordered(new List<TabItem>(Tabs));
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (dragTab != null && !Capture) EndTabDrag(false);
            if (scrollThumbDragging && !Capture)
            {
                scrollThumbDragging = false;
                hoverPart = "";
                Cursor = Cursors.Default;
                Invalidate();
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (scrollThumbDragging) { DragScrollThumbTo(e.X); return; }
            if (dragTab != null)
            {
                dragPoint = e.Location;
                if (!draggingTab && (Math.Abs(e.X - dragStart.X) >= TabDragThreshold || Math.Abs(e.Y - dragStart.Y) >= TabDragThreshold))
                {
                    draggingTab = true;
                    dragAutoDirection = 0;
                    Cursor = Cursors.SizeAll;
                }
                if (draggingTab) { UpdateTabDrag(e.Location); return; }
            }
            TabItem dummy;
            string h = OnScrollbar(e.Location) ? "scroll" : Hit(e.Location, out dummy);
            if (h != hoverPart)
            {
                hoverPart = h;
                Cursor = h == "" ? Cursors.Default : (h == "scroll" ? Cursors.SizeWE : Cursors.Hand);
                Invalidate();
            }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (!scrollThumbDragging && !draggingTab) hoverPart = ""; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            TabItem closeTab; string h = Hit(e.Location, out closeTab);
            if (OnScrollbar(e.Location))
            {
                if (e.Button == MouseButtons.Left) BeginScrollbarDrag(e.Location);
                return;
            }
            if (e.Button == MouseButtons.Middle)
            {
                if (e.X < TabsClipWidth()) foreach (TabRect r in layout) if (r.Hit.Contains(e.Location)) { if (TabCloseRequested != null) TabCloseRequested(r.Tab); return; }
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                if (e.X < TabsClipWidth()) foreach (TabRect r in layout) if (r.Hit.Contains(e.Location)) { if (ContextRequested != null) ContextRequested(r.Tab, PointToScreen(e.Location)); return; }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (h == "pdf-minus") { if (PdfView != null) PdfView.ZoomOut(); return; }
            if (h == "pdf-plus") { if (PdfView != null) PdfView.ZoomIn(); return; }
            if (h == "pdf-page") { if (PdfView != null && !pdfEditingPage) BeginPdfPageEdit(); return; }
            if (h == "favorite") { if (FavoriteEnabled && FavoriteClicked != null) FavoriteClicked(); return; }
            if (h == "print") { if (PrintEnabled && PrintClicked != null) PrintClicked(); return; }
            if (h.StartsWith("mode:")) { foreach (KeyValuePair<BarButton, Rectangle> m in modeHits) if ("mode:" + m.Key.Key == h) { if (m.Key.Enabled && ModeClicked != null) ModeClicked(m.Key.Key); return; } return; }
            if (closeTab != null) { if (TabCloseRequested != null) TabCloseRequested(closeTab); return; }
            if (h.StartsWith("tab:"))
            {
                TabItem pressed = null;
                foreach (TabRect r in layout) if ("tab:" + r.Tab.Key == h) { pressed = r.Tab; break; }
                if (pressed == null) return;
                // Selection refreshes the whole native chrome; arm the drag
                // afterwards so that refresh cannot clear the gesture state.
                if (TabSelected != null) TabSelected(pressed);
                BeginTabPress(pressed, e.Location);
            }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            if (scrollThumbDragging)
            {
                scrollThumbDragging = false;
                if (Capture) Capture = false;
                hoverPart = "";
                Cursor = Cursors.Default;
                Invalidate();
                return;
            }
            if (dragTab != null) EndTabDrag(true);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (layout.Count == 0) return;
            int delta = e.Delta / 2;
            if (delta == 0 && e.Delta != 0) delta = Math.Sign(e.Delta);
            SetScrollX(scrollX - delta);
        }
        public bool HasPdfControls { get { return PdfView != null; } }
        public string PdfPageLabel { get { return PdfView == null ? "" : PdfView.CurrentPage + "/" + PdfView.PageCount; } }
        internal bool PdfPageEditorVisible { get { return pdfEditingPage; } }
        internal void TestBeginPdfPageEdit() { if (PdfView != null && !pdfEditingPage) BeginPdfPageEdit(); }
        internal void TestSetPdfPageText(string text) { if (pdfEditingPage) pdfPageEditor.Text = text ?? ""; }
        internal void TestCommitPdfPage() { CommitPdfPageEdit(true); }
        public void SetPdfView(PdfDocumentView view)
        {
            if (ReferenceEquals(PdfView, view)) return;
            if (pdfEditingPage) EndPdfPageEdit(false);
            PdfView = view;
            Rebuild(); Invalidate();
        }
        private void BeginPdfPageEdit()
        {
            if (PdfView == null) return;
            pdfEditingPage = true;
            pdfPageEditor.ForeColor = Palette.Current.Text;
            pdfPageEditor.BackColor = Palette.Current.BgInput;
            pdfPageEditor.Text = PdfView.CurrentPage.ToString();
            pdfPageEditor.Bounds = UiDpi.P(pdfPageRect);
            pdfPageEditor.Visible = true;
            pdfPageEditor.BringToFront();
            pdfPageEditor.Focus();
            pdfPageEditor.SelectAll();
            Invalidate();
        }
        private void PdfPageEditorKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                EndPdfPageEdit(false); e.Handled = true; e.SuppressKeyPress = true;
                if (PdfView != null) PdfView.FocusContent();
            }
            else if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true; e.SuppressKeyPress = true;
                CommitPdfPageEdit(true);
            }
        }
        private void CommitPdfPageEdit(bool fromEnter)
        {
            if (!pdfEditingPage) return;
            PdfDocumentView pdf = PdfView;
            int requested = 0;
            bool valid = pdf != null && int.TryParse((pdfPageEditor.Text ?? "").Trim(), out requested) && requested >= 1 && requested <= pdf.PageCount;
            if (fromEnter && !valid)
            {
                pdfPageEditor.ForeColor = Palette.Current.Danger;
                pdfPageEditor.SelectAll();
                return;
            }
            EndPdfPageEdit(false);
            if (valid && pdf != null) { pdf.GoToPage(requested); pdf.FocusContent(); }
        }
        private void EndPdfPageEdit(bool unused)
        {
            if (!pdfEditingPage) return;
            pdfEditingPage = false;
            pdfPageEditor.Visible = false;
            pdfPageEditor.ForeColor = Palette.Current.Text;
            Invalidate();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                dragAutoTimer.Stop();
                dragAutoTimer.Dispose();
                Palette.Changed -= PaletteChanged;
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>Original-style 25px statusbar; the full file path is the left-hand item.</summary>
    public sealed class StatusBar : DpiControl
    {
        public event Action PathClicked;
        private string left = "FileMeow", detail = "", cursor = "", right = "";
        private Color tone = Palette.Current.Green;
        private Rectangle pathRect;
        public StatusBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 25; BackColor = Palette.Current.BgTop;
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgTop; Invalidate(); }
        public void Set(string leftText, Color toneColor, string detailText, string cursorText, string rightText)
        {
            bool changed = left != leftText || detail != detailText || cursor != cursorText || right != rightText || tone != toneColor;
            left = leftText ?? ""; tone = toneColor; detail = detailText ?? ""; cursor = cursorText ?? ""; right = rightText ?? "";
            if (changed) Invalidate();
        }
        internal string DetailText { get { return detail; } }
        internal string RightText { get { return right; } }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgTop);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, 0, Width, 0);
            int rx = Width - 8;
            Size rs = UiDraw.TextSize(right, UiFonts.Small);
            int rightW = Math.Min(Width / 2, rs.Width + 8);
            UiDraw.Text(g, right, UiFonts.Small, p.TextDim, new Rectangle(rx - rightW, 0, rightW, Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            rx -= rightW + 14;
            Size cs = UiDraw.TextSize(cursor, UiFonts.Small);
            int cursorW = Math.Min(Width / 3, cs.Width + 8);
            if (cursor.Length > 0) { UiDraw.Text(g, cursor, UiFonts.Small, p.TextDim, new Rectangle(rx - cursorW, 0, cursorW, Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding); rx -= cursorW + 12; }
            Size ds = UiDraw.TextSize(detail, UiFonts.Small);
            int detailW = Math.Min(Math.Max(0, Width / 2), ds.Width + 8);
            int detailX = Math.Max(80, rx - detailW);
            if (detailW > 10 && rx > 80) UiDraw.Text(g, detail, UiFonts.Small, p.TextDim, new Rectangle(detailX, 0, rx - detailX, Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            int pathW = Math.Max(24, (detailW > 10 ? detailX : rx) - 16);
            pathRect = new Rectangle(8, 0, pathW, Height);
            UiDraw.Text(g, left, UiFonts.Small, p.TextMuted, pathRect, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = pathRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && pathRect.Contains(e.Location) && PathClicked != null) PathClicked();
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }
}
