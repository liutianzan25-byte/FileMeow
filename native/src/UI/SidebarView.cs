using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    /// <summary>Settings view rendered natively inside the sidebar. Rows are clickable and show native popup menus.</summary>
    public sealed class SettingsPane : DpiScrollableControl
    {
        public event Action<string, string> SettingChanged;
        public event Action<string> ActionRequested;
        private sealed class Hit { public Rectangle Rect; public string Key; public bool Action; }
        private readonly List<Hit> hits = new List<Hit>();
        private AppSettings settings = new AppSettings();
        private string memoryText = "";
        private string hoverKey = "";

        public SettingsPane()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Palette.Current.BgPanel;
            AutoScroll = true;
            AutoScrollMinSize = new Size(0, 640);
            TabStop = true;
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgPanel; Invalidate(); }
        public void SetData(AppSettings s, string memory)
        {
            settings = s == null ? new AppSettings() : s.Clone();
            memoryText = memory ?? "";
            Invalidate();
        }
        private void AddHit(Rectangle r, string key, bool action) { Hit h = new Hit(); h.Rect = r; h.Key = key; h.Action = action; hits.Add(h); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics);
            g.Clear(p.BgPanel);
            hits.Clear();
            int off = AutoScrollPosition.Y;
            g.TranslateTransform(0, off);
            int x = 16, right = Width - 18, w = Math.Max(120, right - x); int y = 10;
            DrawGroup(g, p, "外观", ref y);
            DrawChoice(g, p, x, right, ref y, "theme", "主题", settings.IsLight ? "浅色" : "深色");
            DrawChoice(g, p, x, right, ref y, "editorFontSize", "编辑器字号", settings.EditorFontSize + " px");
            DrawToggle(g, p, x, right, ref y, "wordWrap", "自动换行", settings.WordWrap);
            DrawToggle(g, p, x, right, ref y, "showHidden", "显示隐藏文件", settings.ShowHidden);
            y += 12;
            DrawGroup(g, p, "历史记录与恢复", ref y);
            DrawChoice(g, p, x, right, ref y, "recentDays", "历史记录查看范围", RangeSpec.RecentLabel(settings.RecentDays));
            DrawChoice(g, p, x, right, ref y, "restoreDays", "恢复未关闭的文件", RangeSpec.RestoreLabel(settings.RestoreDays));
            DrawHint(g, p, x, w, ref y, "记录最多在本地保留 30 天；缩小查看范围不会删除已存记录。选「从不保留」会立即清空并停止记录。");
            DrawHint(g, p, x, w, ref y, "恢复范围从上次保存标签页会话的时间开始计算；选「从不打开」则不恢复。");
            y += 4;
            DrawGroup(g, p, "性能", ref y);
            Rectangle mr = new Rectangle(x, y, w, 30);
            UiDraw.Text(g, "当前工作集", UiFonts.Body, p.Text, new Rectangle(x, y, 120, 30), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            UiDraw.Text(g, memoryText, UiFonts.Small, p.TextMuted, new Rectangle(x + 110, y, w - 110, 30), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            y += 32;
            int bx = x;
            bx = DrawPillButton(g, p, bx, y, "释放内存", "release", true);
            bx = DrawPillButton(g, p, bx, y, "检查更新", "update", false);
            DrawPillButton(g, p, bx, y, "GitHub", "github", false);
            y += 42;
            DrawGroup(g, p, "关于", ref y);
            UiDraw.Text(g, "FileMeow " + AppInfo.Version + " · Native", UiFonts.Bold, p.Text, new Rectangle(x, y, w, 26), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            y += 28;
            DrawHint(g, p, x, w, ref y, "原生界面 · .NET Framework 4.8 · Office 标签按需使用系统 WebView2，不内置 Chromium。");
            DrawHint(g, p, x, w, ref y, "配置、收藏与最近记录沿用 ~/.qoder-file-meow/config.json。");
            y += 20;
            AutoScrollMinSize = new Size(0, Math.Max(y, 500));
            g.ResetTransform();
        }
        private void DrawGroup(Graphics g, Palette p, string title, ref int y)
        {
            UiDraw.Text(g, title, UiFonts.Small, p.Accent, new Rectangle(16, y, Width - 32, 22), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            y += 25;
        }
        private void DrawHint(Graphics g, Palette p, int x, int w, ref int y, string text)
        {
            Size ts = UiDraw.MeasureText(text, UiFonts.Tiny, new Size(w, 1000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            UiDraw.Text(g, text, UiFonts.Tiny, p.TextDim, new Rectangle(x, y, w, ts.Height + 4), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            y += ts.Height + 8;
        }
        private Rectangle DrawRowFrame(Graphics g, Palette p, int x, int right, ref int y, string key, out bool hover)
        {
            Rectangle r = new Rectangle(x, y, Math.Max(40, right - x), 36);
            hover = hoverKey == key;
            if (hover) UiDraw.FillRound(g, r, 6, p.BgHover);
            AddHit(r, key, false);
            y += 37;
            return r;
        }
        private void DrawChoice(Graphics g, Palette p, int x, int right, ref int y, string key, string label, string value)
        {
            bool hover; Rectangle r = DrawRowFrame(g, p, x, right, ref y, key, out hover);
            UiDraw.Text(g, label, UiFonts.Body, p.Text, new Rectangle(r.X + 6, r.Y, r.Width - 106, r.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            UiDraw.Text(g, value, UiFonts.Small, hover ? p.Accent : p.TextMuted, new Rectangle(r.Right - 100, r.Y, 80, r.Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            UiDraw.Icon(g, "\uE76C", UiFonts.IconSmall, p.TextDim, new Rectangle(r.Right - 18, r.Y, 16, r.Height), false);
        }
        private void DrawToggle(Graphics g, Palette p, int x, int right, ref int y, string key, string label, bool on)
        {
            bool hover; Rectangle r = DrawRowFrame(g, p, x, right, ref y, key, out hover);
            UiDraw.Text(g, label, UiFonts.Body, p.Text, new Rectangle(r.X + 6, r.Y, r.Width - 66, r.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            Rectangle sw = new Rectangle(r.Right - 42, r.Y + 10, 32, 16);
            UiDraw.FillRound(g, sw, 8, on ? p.Accent : p.BorderStrong);
            int kx = on ? sw.Right - 14 : sw.X + 2;
            using (SolidBrush sb = new SolidBrush(on ? p.AccentText : p.BgTop)) g.FillEllipse(sb, kx, sw.Y + 2, 12, 12);
        }
        private int DrawPillButton(Graphics g, Palette p, int x, int y, string label, string action, bool primary)
        {
            int w = UiDraw.TextSize(label, UiFonts.Small).Width + 22;
            Rectangle r = new Rectangle(x, y, w, 28);
            bool h = hoverKey == action;
            UiDraw.FillRound(g, r, 6, primary ? (h ? p.Accent : p.BgSell) : (h ? p.BgHover : p.BgElev));
            UiDraw.StrokeRound(g, r, 6, primary ? p.AccentSoft : p.Border);
            UiDraw.Text(g, label, UiFonts.Small, primary ? p.Accent : (h ? p.Text : p.TextMuted), r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            AddHit(r, action, true);
            return x + w + 6;
        }
        private Hit HitAt(Point pt)
        {
            int px = pt.X, py = pt.Y - AutoScrollPosition.Y;
            foreach (Hit h in hits) if (h.Rect.Contains(px, py)) return h;
            return null;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); Hit h = HitAt(e.Location); string key = h == null ? "" : h.Key;
            if (key != hoverKey) { hoverKey = key; Cursor = key == "" ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverKey = ""; Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int y = Math.Max(0, -AutoScrollPosition.Y - Math.Sign(e.Delta) * 60);
            AutoScrollPosition = new Point(0, y);
            Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return;
            Hit h = HitAt(e.Location); if (h == null) return;
            if (h.Action) { if (ActionRequested != null) ActionRequested(h.Key); return; }
            string key = h.Key;
            if (key == "wordWrap" || key == "showHidden")
            {
                bool val = key == "wordWrap" ? !settings.WordWrap : !settings.ShowHidden;
                if (SettingChanged != null) SettingChanged(key, val ? "true" : "false");
                return;
            }
            string[] labels, values; string current;
            if (key == "theme") { labels = new string[] { "深色", "浅色" }; values = new string[] { "dark", "light" }; current = settings.Theme; }
            else if (key == "editorFontSize")
            {
                values = new string[10]; labels = new string[10];
                for (int i = 0; i < 10; i++) { int px = 11 + i; values[i] = px.ToString(); labels[i] = px + " px"; }
                current = settings.EditorFontSize.ToString();
            }
            else if (key == "recentDays")
            {
                int[] ch = RangeSpec.RecentChoices; values = new string[ch.Length]; labels = new string[ch.Length];
                for (int i = 0; i < ch.Length; i++) { values[i] = ch[i].ToString(); labels[i] = RangeSpec.RecentLabel(ch[i]); }
                current = RangeSpec.Normalize(settings.RecentDays, 3).ToString();
            }
            else if (key == "restoreDays")
            {
                int[] ch = RangeSpec.RestoreChoices; values = new string[ch.Length]; labels = new string[ch.Length];
                for (int i = 0; i < ch.Length; i++) { values[i] = ch[i].ToString(); labels[i] = RangeSpec.RestoreLabel(ch[i]); }
                current = RangeSpec.Normalize(settings.RestoreDays, 30).ToString();
            }
            else return;
            Rectangle row = h.Rect;
            // Open below the right-hand current value (the original select box
            // lives there), right-aligned to the row, instead of under the
            // left-hand label where the menu covered the explanatory text.
            // AutoScrollPosition is negative, so add it to get viewport Y.
            Point menuAnchor = PointToScreen(new Point(row.Right, row.Bottom + 2 + AutoScrollPosition.Y));
            UiMenu.ShowChoices(this, menuAnchor, labels, values, current, delegate(string picked)
            {
                if (SettingChanged != null) SettingChanged(key, picked);
            }, ToolStripDropDownDirection.BelowLeft);
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }

    /// <summary>Sidebar shell: header, optional search box, list or settings pane.</summary>
    public sealed class SidebarView : DpiUserControl
    {
        public event Action<CanvasRow, MouseEventArgs> RowClicked;
        public event Action<CanvasRow, MouseEventArgs> RowRightClicked;
        public event Action<string> SearchRequested;
        public event Action<string> HeaderAction;
        public event Action<string, string> SettingChanged;
        public event Action<string> SettingsAction;

        private readonly ListCanvas list = new ListCanvas();
        private readonly TextBox searchBox = new TextBox();
        private readonly SettingsPane settingsPane = new SettingsPane();
        public SidebarMode Mode = SidebarMode.Explorer;
        private string title = "资源管理器";
        private string subtitle = "";
        private readonly List<string> headerButtons = new List<string>();
        private sealed class HeaderHit { public Rectangle Rect; public string Key; }
        private readonly List<HeaderHit> headerHits = new List<HeaderHit>();
        private string hoverHeader = "";

        public SidebarView()
        {
            BackColor = Palette.Current.BgPanel;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            list.RowClicked += delegate(CanvasRow r, MouseEventArgs me) { if (RowClicked != null) RowClicked(r, me); };
            list.RowRightClicked += delegate(CanvasRow r, MouseEventArgs me) { if (RowRightClicked != null) RowRightClicked(r, me); };
            searchBox.BorderStyle = BorderStyle.FixedSingle;
            searchBox.Font = UiFonts.Body;
            searchBox.BackColor = Palette.Current.BgInput; searchBox.ForeColor = Palette.Current.Text;
            searchBox.KeyDown += delegate(object s, KeyEventArgs ke) { if (ke.KeyCode == Keys.Enter) { ke.SuppressKeyPress = true; if (SearchRequested != null) SearchRequested(searchBox.Text); } };
            searchBox.HandleCreated += delegate { try { NativeMethods.SendMessage(searchBox.Handle, 0x1501, (IntPtr)1, "搜索当前工作区…"); } catch { } };
            Controls.Add(list); Controls.Add(searchBox); Controls.Add(settingsPane);
            list.Visible = true; searchBox.Visible = false; settingsPane.Visible = false;
            settingsPane.SettingChanged += delegate(string k, string v) { if (SettingChanged != null) SettingChanged(k, v); };
            settingsPane.ActionRequested += delegate(string k) { if (SettingsAction != null) SettingsAction(k); };
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgPanel; searchBox.BackColor = Palette.Current.BgInput; searchBox.ForeColor = Palette.Current.Text; Invalidate(); }
        public ListCanvas List { get { return list; } }
        public void SetMode(SidebarMode mode, string headerTitle, string headerSubtitle, string[] actions)
        {
            Mode = mode; title = headerTitle ?? ""; subtitle = headerSubtitle ?? "";
            headerButtons.Clear(); if (actions != null) headerButtons.AddRange(actions);
            bool isSettings = mode == SidebarMode.Settings;
            list.Visible = !isSettings; settingsPane.Visible = isSettings; searchBox.Visible = mode == SidebarMode.Search;
            UpdateLayout(); Invalidate();
        }
        public void SetRows(List<CanvasRow> rows, string emptyText) { list.SetEmptyText(emptyText); list.SetRows(rows); }
        public void SetSettings(AppSettings s, string memoryText) { settingsPane.SetData(s, memoryText); }
        public void SetSearchText(string text) { if (searchBox.Text != text) searchBox.Text = text ?? ""; }
        public string SearchText { get { return searchBox.Text; } }
        public void FocusSearch() { if (searchBox.Visible) { searchBox.Focus(); searchBox.SelectAll(); } }
        public void SetSettingsMemory(string memoryText) { if (Mode == SidebarMode.Settings) settingsPane.SetData(HostingSettings, memoryText); }
        public AppSettings HostingSettings = new AppSettings();

        protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateLayout(); }
        private void UpdateLayout()
        {
            const int headerH = 46;
            list.Bounds = new Rectangle(0, headerH + (Mode == SidebarMode.Search ? 44 : 0), Width, Math.Max(0, Height - headerH - (Mode == SidebarMode.Search ? 44 : 0)));
            searchBox.Bounds = UiDpi.P(new Rectangle(12, headerH + 7, Math.Max(40, Width - 24), 27));
            settingsPane.Bounds = new Rectangle(0, headerH, Width, Math.Max(0, Height - headerH));
        }
        private string GlyphFor(string key)
        {
            switch (key) { case "folder": return "\uE8B7"; case "refresh": return "\uE72C"; case "clear": return "\uE74D"; case "collapse": return "\uE70E"; default: return ""; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgPanel);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            UiDraw.Text(g, title, UiFonts.Title, p.Text, new Rectangle(16, 6, Width - 90, 24), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (!string.IsNullOrEmpty(subtitle))
                UiDraw.Text(g, subtitle, UiFonts.Tiny, p.TextMuted, new Rectangle(16, 26, Width - 32, 16), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            headerHits.Clear();
            int bx = Width - 10;
            for (int i = headerButtons.Count - 1; i >= 0; i--)
            {
                string key = headerButtons[i]; Rectangle r = new Rectangle(bx - 26, 9, 26, 26); bx -= 28;
                HeaderHit hh = new HeaderHit(); hh.Rect = r; hh.Key = key; headerHits.Add(hh);
                if (hoverHeader == key) UiDraw.FillRound(g, r, 6, p.BgHover);
                UiDraw.Icon(g, GlyphFor(key), UiFonts.IconSmall, hoverHeader == key ? p.Text : p.TextMuted, r);
            }
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, 45, Width, 45);
        }
        private string HeaderHitKey(Point pt) { foreach (HeaderHit h in headerHits) if (h.Rect.Contains(pt)) return h.Key; return ""; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); string h = HeaderHitKey(e.Location); if (h != hoverHeader) { hoverHeader = h; Cursor = h == "" ? Cursors.Default : Cursors.Hand; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverHeader = ""; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return;
            string key = HeaderHitKey(e.Location); if (key.Length > 0 && HeaderAction != null) HeaderAction(key);
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }
}
