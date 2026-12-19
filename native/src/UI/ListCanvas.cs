using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    public sealed class CanvasRow
    {
        public string Text = "";
        public string Tag = "";
        public string Badge = "";
        public string IconKey = "";
        public string Glyph = "";
        public Color Accent = Palette.Current.Accent;
        public bool IsFolder;
        public bool Expanded;
        public bool Bold;
        public int Indent;
        public object Data;
    }

    /// <summary>Compact owner-drawn list with its own native scrollbar. Used by every sidebar view.</summary>
    public sealed class ListCanvas : DpiControl
    {
        public event Action<CanvasRow, MouseEventArgs> RowClicked;
        public event Action<CanvasRow, MouseEventArgs> RowRightClicked;
        private readonly VScrollBar scroll = new VScrollBar();
        private readonly List<CanvasRow> rows = new List<CanvasRow>();
        private int hoverIndex = -1;
        private int selectedIndex = -1;
        private string emptyText = "这里还没有内容。";
        public const int RowHeight = 32;

        public ListCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Palette.Current.BgPanel;
            TabStop = true;
            scroll.Dock = DockStyle.Right; scroll.Visible = false; scroll.Width = SystemInformation.VerticalScrollBarWidth;
            scroll.ValueChanged += delegate { Invalidate(); };
            Controls.Add(scroll);
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.BgPanel; Invalidate(); }
        public void SetEmptyText(string text) { emptyText = text ?? ""; Invalidate(); }
        public void SetRows(List<CanvasRow> newRows)
        {
            rows.Clear(); if (newRows != null) rows.AddRange(newRows);
            selectedIndex = -1; hoverIndex = -1;
            UpdateScroll(true);
            Invalidate();
        }
        public List<CanvasRow> Rows { get { return rows; } }
        public void ClearSelection() { selectedIndex = -1; Invalidate(); }
        public void SelectRow(CanvasRow row) { selectedIndex = rows.IndexOf(row); Invalidate(); }
        private void UpdateScroll(bool reset)
        {
            int total = rows.Count * RowHeight;
            scroll.Visible = total > Height && Height > 0;
            scroll.Minimum = 0;
            scroll.Maximum = Math.Max(0, total);
            scroll.LargeChange = Math.Max(1, Height);
            scroll.SmallChange = RowHeight;
            if (reset) scroll.Value = 0;
            else if (scroll.Value > Math.Max(0, scroll.Maximum - scroll.LargeChange + 1)) scroll.Value = Math.Max(0, scroll.Maximum - scroll.LargeChange + 1);
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateScroll(false); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!scroll.Visible) return;
            int max = Math.Max(0, scroll.Maximum - scroll.LargeChange + 1);
            int val = Math.Max(0, Math.Min(max, scroll.Value - Math.Sign(e.Delta) * RowHeight * 3));
            scroll.Value = val; Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = RowAt(e.Location); if (idx != hoverIndex) { hoverIndex = idx; Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverIndex = -1; Invalidate(); }
        private int RowAt(Point p)
        {
            if (p.X < 0 || p.X >= Width - (scroll.Visible ? scroll.Width : 0)) return -1;
            int y = p.Y + scroll.Value; int idx = y / RowHeight;
            return idx >= 0 && idx < rows.Count ? idx : -1;
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int idx = RowAt(e.Location); if (idx < 0) return;
            selectedIndex = idx; Focus(); Invalidate();
            if (e.Button == MouseButtons.Left) { if (RowClicked != null) RowClicked(rows[idx], e); }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                int idx = RowAt(e.Location);
                if (idx >= 0) { selectedIndex = idx; Invalidate(); if (RowRightClicked != null) RowRightClicked(rows[idx], e); }
            }
            else if (e.Button == MouseButtons.Left) Focus();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (rows.Count == 0) return;
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                int next = selectedIndex < 0 ? 0 : Math.Max(0, Math.Min(rows.Count - 1, selectedIndex + (e.KeyCode == Keys.Down ? 1 : -1)));
                selectedIndex = next; EnsureVisible(next); Invalidate(); e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter && selectedIndex >= 0 && selectedIndex < rows.Count)
            {
                if (RowClicked != null) RowClicked(rows[selectedIndex], new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));
                e.Handled = true;
            }
        }
        private void EnsureVisible(int index)
        {
            int top = index * RowHeight; int bottom = top + RowHeight;
            if (top < scroll.Value) scroll.Value = Math.Max(0, top);
            else if (bottom > scroll.Value + Height) scroll.Value = Math.Min(Math.Max(0, scroll.Maximum - scroll.LargeChange + 1), bottom - Height);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = UiDpi.BeginPaint(e.Graphics);
            g.Clear(p.BgPanel);
            if (rows.Count == 0)
            {
                string text = emptyText ?? "";
                if (text.Length > 0)
                {
                    Size ts = UiDraw.MeasureText(text, UiFonts.Body, new Size(Math.Max(80, Width - 40), 1000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    int ty = Math.Min(Math.Max(20, Height / 5), 110);
                    UiDraw.Text(g, text, UiFonts.Body, p.TextDim, new Rectangle(20, ty, Math.Max(60, Width - 40), ts.Height + 4), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                }
                return;
            }
            int width = Width - (scroll.Visible ? scroll.Width : 0);
            int offset = scroll.Value;
            int first = offset / RowHeight;
            g.SetClip(new Rectangle(0, 0, width, Height));
            for (int i = first; i < rows.Count; i++)
            {
                int y = i * RowHeight - offset;
                if (y >= Height) break;
                if (y + RowHeight <= 0) continue;
                CanvasRow row = rows[i]; Rectangle r = new Rectangle(0, y, width, RowHeight);
                if (i == selectedIndex) UiDraw.FillRound(g, new Rectangle(r.X + 4, r.Y + 1, r.Width - 8, r.Height - 2), 6, p.BgSell);
                else if (i == hoverIndex) UiDraw.FillRound(g, new Rectangle(r.X + 4, r.Y + 1, r.Width - 8, r.Height - 2), 6, p.BgHover);
                int x = 12 + row.Indent * 13;
                string iconKey = row.IconKey ?? "";
                if (row.IsFolder && iconKey.Length == 0) iconKey = row.Expanded ? "folder-open" : "folder";
                if (row.IsFolder)
                {
                    UiDraw.Icon(g, row.Expanded ? "\uE70D" : "\uE76C", UiFonts.IconSmall, p.TextDim, new Rectangle(x, r.Y, 16, r.Height), false);
                    x += 16;
                }
                if (iconKey.Length > 0)
                {
                    FileIcons.Draw(g, iconKey, row.Accent, new Rectangle(x, r.Y + (RowHeight - 16) / 2, 16, 16));
                    x += 24;
                }
                else if (row.Glyph.Length > 0)
                {
                    UiDraw.Icon(g, row.Glyph, UiFonts.IconSmall, row.Accent, new Rectangle(x, r.Y, 24, r.Height), false);
                    x += 28;
                }
                else if (!string.IsNullOrEmpty(row.Badge))
                {
                    Rectangle badge = new Rectangle(x, r.Y + 7, 30, 18);
                    UiDraw.FillRound(g, badge, 4, UiDraw.Alpha(row.Accent, 34));
                    UiDraw.Text(g, row.Badge, UiFonts.Tiny, row.Accent, badge, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    x += 38;
                }
                else x += 4;
                string tag = row.Tag ?? "";
                int tagW = 0;
                if (tag.Length > 0)
                {
                    tagW = UiDraw.TextSize(tag, UiFonts.Tiny).Width + 8;
                    UiDraw.Text(g, tag, UiFonts.Tiny, p.TextDim, new Rectangle(r.Right - tagW - 8, r.Y, tagW, r.Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
                int textW = Math.Max(10, r.Right - x - tagW - 12);
                UiDraw.Text(g, row.Text ?? "", row.Bold ? UiFonts.Bold : UiFonts.Body, i == selectedIndex ? p.Text : p.Text, new Rectangle(x, r.Y, textW, r.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
            g.ResetClip();
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UpdateScroll(false); }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }
}
