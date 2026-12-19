using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace FileMeow.Native
{
    public sealed class PaletteItem
    {
        public string Title = "";
        public string Subtitle = "";
        public string Tag = "";
        public string Badge = "";
        public string IconKey = "";
        public string Key = "";
        public Color Accent = Palette.Current.Accent;
    }

    /// <summary>Quick-open / command palette overlay. Owned-drawn native list with one real TextBox for input.</summary>
    public sealed class PalettePanel : DpiUserControl
    {
        public event Action<PaletteItem> Chosen;
        public event Action Cancelled;
        private readonly TextBox input = new TextBox();
        private readonly List<PaletteItem> all = new List<PaletteItem>();
        private readonly List<PaletteItem> filtered = new List<PaletteItem>();
        private int selected = 0, topIndex = 0;
        private const int RowH = 42, ListTop = 56, FooterH = 34;
        private string mode = "open";
        private bool suppressText;

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; }
        }

        public PalettePanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Current.BgElev;
            input.BorderStyle = BorderStyle.None;
            input.Font = new Font(UiFonts.Family, 11F);
            input.BackColor = Palette.Current.BgInput; input.ForeColor = Palette.Current.Text;
            input.TextChanged += delegate { if (!suppressText) Filter(); };
            input.KeyDown += InputKeyDown;
            input.HandleCreated += delegate { try { NativeMethods.SendMessage(input.Handle, 0x1501, (IntPtr)1, "输入文件、路径或命令…"); } catch { } };
            Controls.Add(input);
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgElev; input.BackColor = Palette.Current.BgInput; input.ForeColor = Palette.Current.Text; Invalidate(); }

        public void Open(string paletteMode, List<PaletteItem> items, string placeholder)
        {
            mode = paletteMode; all.Clear(); all.AddRange(items);
            suppressText = true; input.Text = ""; suppressText = false;
            selected = 0; topIndex = 0;
            Filter();
            try { NativeMethods.SendMessage(input.Handle, 0x1501, (IntPtr)1, placeholder); } catch { }
            input.Focus(); input.SelectAll();
        }
        public void FocusInput() { input.Focus(); input.SelectAll(); }
        public void TestChooseFirst() { if (filtered.Count > 0 && Chosen != null) Chosen(filtered[0]); }
        private void Filter()
        {
            filtered.Clear();
            string q = (input.Text ?? "").Trim().ToLowerInvariant();
            if (q.Length == 0) filtered.AddRange(all);
            else
            {
                string[] tokens = q.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                List<KeyValuePair<int, PaletteItem>> scored = new List<KeyValuePair<int, PaletteItem>>();
                int idx = 0;
                foreach (PaletteItem it in all)
                {
                    string hay = ((it.Title ?? "") + " " + (it.Subtitle ?? "") + " " + (it.Tag ?? "")).ToLowerInvariant();
                    bool ok = true; foreach (string t in tokens) if (hay.IndexOf(t, StringComparison.Ordinal) < 0) { ok = false; break; }
                    if (!ok) { idx++; continue; }
                    int score = 1000;
                    string title = (it.Title ?? "").ToLowerInvariant();
                    if (title.StartsWith(q)) score = 0; else if (title.IndexOf(q, StringComparison.Ordinal) >= 0) score = 10; else if ((it.Subtitle ?? "").ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) >= 0) score = 20; else score = 30;
                    scored.Add(new KeyValuePair<int, PaletteItem>(score * 1000 + idx, it)); idx++;
                }
                foreach (KeyValuePair<int, PaletteItem> pair in scored.OrderBy(delegate(KeyValuePair<int, PaletteItem> kv) { return kv.Key; })) filtered.Add(pair.Value);
            }
            if (selected >= filtered.Count) selected = Math.Max(0, filtered.Count - 1);
            if (selected < 0) selected = 0;
            topIndex = 0;
            EnsureVisible();
            Invalidate();
        }
        private int VisibleRows { get { return Math.Max(1, (Height - ListTop - FooterH) / RowH); } }
        private void EnsureVisible()
        {
            if (selected < topIndex) topIndex = selected;
            if (selected >= topIndex + VisibleRows) topIndex = selected - VisibleRows + 1;
            if (topIndex < 0) topIndex = 0;
            if (topIndex > Math.Max(0, filtered.Count - VisibleRows)) topIndex = Math.Max(0, filtered.Count - VisibleRows);
        }
        private void InputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down) { if (filtered.Count > 0) { selected = Math.Min(filtered.Count - 1, selected + 1); EnsureVisible(); Invalidate(); } e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Up) { if (filtered.Count > 0) { selected = Math.Max(0, selected - 1); EnsureVisible(); Invalidate(); } e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.PageDown) { selected = Math.Min(filtered.Count - 1, selected + VisibleRows); EnsureVisible(); Invalidate(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.PageUp) { selected = Math.Max(0, selected - VisibleRows); EnsureVisible(); Invalidate(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true; e.SuppressKeyPress = true;
                if (selected >= 0 && selected < filtered.Count && Chosen != null) Chosen(filtered[selected]);
            }
            else if (e.KeyCode == Keys.Escape) { e.Handled = true; e.SuppressKeyPress = true; if (Cancelled != null) Cancelled(); }
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            input.Bounds = UiDpi.P(new Rectangle(16, 14, Math.Max(40, Width - 32), 30));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics); g.Clear(p.BgElev);
            UiDraw.StrokeRound(g, new Rectangle(0, 0, Width, Height), 10, p.BorderStrong);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, ListTop - 1, Width, ListTop - 1);
            int visible = VisibleRows;
            if (filtered.Count == 0)
            {
                UiDraw.Text(g, "没有匹配的结果。试试更短的关键词。", UiFonts.Body, p.TextMuted, new Rectangle(18, ListTop + 12, Width - 36, 28), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else
            {
                int rowW = Width - 16;
                for (int i = topIndex; i < filtered.Count && i < topIndex + visible; i++)
                {
                    PaletteItem it = filtered[i]; Rectangle r = new Rectangle(8, ListTop + (i - topIndex) * RowH, rowW, RowH);
                    if (i == selected) UiDraw.FillRound(g, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), 6, p.BgSell);
                    if (!string.IsNullOrEmpty(it.IconKey))
                    {
                        FileIcons.Draw(g, it.IconKey, it.Accent, new Rectangle(r.X + 14, r.Y + 12, 18, 18));
                    }
                    else
                    {
                        Rectangle badge = new Rectangle(r.X + 12, r.Y + 10, 34, 22);
                        UiDraw.FillRound(g, badge, 5, UiDraw.Alpha(it.Accent, 36));
                        UiDraw.Text(g, string.IsNullOrEmpty(it.Badge) ? "›" : it.Badge, UiFonts.Tiny, it.Accent, badge, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    }
                    int tagW = string.IsNullOrEmpty(it.Tag) ? 0 : Math.Min(160, UiDraw.TextSize(it.Tag, UiFonts.Tiny).Width + 12);
                    if (tagW > 0) UiDraw.Text(g, it.Tag, UiFonts.Tiny, p.TextDim, new Rectangle(r.Right - tagW - 10, r.Y, tagW, r.Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    UiDraw.Text(g, it.Title, UiFonts.Body, i == selected ? p.Text : p.Text, new Rectangle(r.X + 54, r.Y + 4, r.Width - 54 - tagW - 14, 19), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    UiDraw.Text(g, it.Subtitle, UiFonts.Tiny, p.TextDim, new Rectangle(r.X + 54, r.Y + 22, r.Width - 54 - tagW - 14, 17), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
            }
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, 0, Height - FooterH, Width, Height - FooterH);
            UiDraw.Text(g, mode == "commands" ? "命令面板" : "快速打开", UiFonts.Tiny, p.Accent, new Rectangle(16, Height - FooterH, 80, FooterH), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            UiDraw.Text(g, "↑↓ 选择   Enter 确认   Esc 取消", UiFonts.Tiny, p.TextDim, new Rectangle(Width - 220, Height - FooterH, 204, FooterH), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        private int RowAt(Point pt)
        {
            if (pt.Y < ListTop || pt.Y >= Height - FooterH) return -1;
            int idx = topIndex + (pt.Y - ListTop) / RowH;
            return idx >= 0 && idx < filtered.Count ? idx : -1;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); int idx = RowAt(e.Location); Cursor = idx >= 0 ? Cursors.Hand : Cursors.IBeam;
            if (idx >= 0 && idx != selected) { selected = idx; Invalidate(); }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return;
            int idx = RowAt(e.Location); if (idx >= 0) { selected = idx; Invalidate(); if (Chosen != null) Chosen(filtered[idx]); }
            else FocusInput();
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }
}
