using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    /// <summary>Read-only DOCX reading view (paragraphs, headings, lists, tables) drawn by RichTextBox.</summary>
    public sealed class WordView : DocumentView
    {
        private readonly RichTextBox box = new RichTextBox();
        private WordDocumentData doc;
        private bool rendering;

        public override string StatusDetail
        {
            get { return (doc == null ? 0 : doc.Blocks.Count) + " 个内容块  ·  " + (doc == null ? 0 : doc.HeadingCount) + " 个标题  ·  DOCX 只读预览"; }
        }
        public override string CursorDetail { get { return "只读 · 按 Ctrl+O 打开其他文件 · 可复制文本"; } }

        public override string ActiveMode { get { return "native"; } }
        public override List<ModeOption> GetModes()
        {
            List<ModeOption> m = new List<ModeOption>();
            m.Add(new ModeOption("webview", "WebView"));
            m.Add(new ModeOption("native", "原生只读"));
            return m;
        }
        public override void SetMode(string key)
        {
            if (key == "webview" && Tab != null && Host != null)
            {
                Tab.PreferNativeOffice = false;
                Host.SwitchOfficeViewToWebView(Tab, "已切换到 WebView2 Word 编辑器");
            }
        }

        public WordView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            BackColor = Palette.Current.Bg;
            box.Dock = DockStyle.Fill;
            box.BorderStyle = BorderStyle.None;
            box.ReadOnly = true;
            box.BackColor = Palette.Current.Bg;
            box.ForeColor = Palette.Current.Text;
            box.DetectUrls = false;
            box.WordWrap = true;
            box.HideSelection = false;
            box.TabStop = true;
            box.HandleCreated += delegate { if (!rendering && doc != null) Render(); };
            Padding = new Padding(34, 24, 34, 26);
            Controls.Add(box);
            doc = OfficeFormats.ReadDocx(tab.Path);
            VisibleChanged += delegate { if (Visible && doc != null) Render(); };
            Render();
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e) { ApplyTheme(); }
        private void Append(string text, Font font, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            int start = box.TextLength;
            box.Select(start, 0);
            box.AppendText(text);
            int end = box.TextLength;
            if (end > start)
            {
                box.Select(start, end - start);
                box.SelectionBackColor = Palette.Current.Bg;
                box.SelectionColor = color;
                box.SelectionFont = font;
            }
            box.Select(end, 0);
        }

        private void Render()
        {
            if (rendering) return;
            rendering = true;
            try { RenderCore(); }
            finally { rendering = false; }
        }

        private void RenderCore()
        {
            Palette p = Palette.Current;
            box.SuspendLayout();
            box.ReadOnly = false;
            box.BackColor = p.Bg; box.ForeColor = p.Text;
            box.Clear();
            float basePt = 10.5f;
            int count = 0;
            foreach (WordBlock b in doc.Blocks)
            {
                if (b.Type == WordBlockType.Heading)
                {
                    if (count > 0) Append("\n", new Font("Microsoft YaHei UI", 6f), p.Text);
                    float size = b.Level <= 1 ? 21f : (b.Level == 2 ? 16f : (b.Level == 3 ? 13.5f : 11.5f));
                    Append(b.Text + "\n", new Font("Microsoft YaHei UI", size, FontStyle.Bold), b.Level <= 2 ? p.Text : p.Text);
                    if (b.Level <= 2)
                    {
                        Append(new string('─', 72) + "\n", new Font("Consolas", 6.5f), p.AccentSoft);
                    }
                    Append("\n", new Font("Microsoft YaHei UI", 6f), p.Text);
                }
                else if (b.Type == WordBlockType.ListItem)
                {
                    box.SelectionIndent = 14 + Math.Min(4, b.ListLevel) * 16;
                    Append("•  ", new Font("Microsoft YaHei UI", basePt), p.Accent);
                    Append(b.Text + "\n", new Font("Microsoft YaHei UI", basePt), p.Text);
                    box.SelectionIndent = 0;
                }
                else if (b.Type == WordBlockType.Table)
                {
                    Append("\n", new Font("Microsoft YaHei UI", 4f), p.Text);
                    box.SelectionTabs = new int[] { 170, 360, 540, 720, 900, 1080, 1260, 1440 };
                    for (int r = 0; r < b.Rows.Count; r++)
                    {
                        List<string> row = b.Rows[r];
                        for (int c = 0; c < row.Count; c++)
                        {
                            Append((row[c] ?? "").Replace("\n", " ") , new Font("Microsoft YaHei UI", basePt, r == 0 ? FontStyle.Bold : FontStyle.Regular), r == 0 ? p.Accent : p.Text);
                            if (c < row.Count - 1) Append("\t", new Font("Microsoft YaHei UI", basePt), p.Text);
                        }
                        Append("\n", new Font("Microsoft YaHei UI", basePt), p.Text);
                        if (r == 0) Append(new string('─', 84) + "\n", new Font("Consolas", 6.5f), p.AccentSoft);
                    }
                    Append("\n", new Font("Microsoft YaHei UI", 5f), p.Text);
                }
                else
                {
                    Append(b.Text + "\n\n", new Font("Microsoft YaHei UI", basePt), p.Text);
                }
                count++;
            }
            if (doc.Blocks.Count == 0) Append("这个 Word 文档没有可显示的正文内容。", new Font("Microsoft YaHei UI", basePt, FontStyle.Italic), p.TextMuted);
            box.SelectionStart = 0; box.SelectionLength = 0;
            box.ReadOnly = true;
            box.ResumeLayout();
        }

        public override void ApplyTheme() { Render(); Invalidate(true); }

        public override void ReloadFromDisk()
        {
            if (Tab == null || Tab.Path == null) return;
            doc = OfficeFormats.ReadDocx(Tab.Path);
            Render();
            NotifyStateChanged();
        }

        public override void FocusContent() { box.Focus(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Palette.Changed -= PaletteChanged;
            base.Dispose(disposing);
        }
    }

    /// <summary>Read-only workbook viewer: virtualized DataGridView + native custom sheet tabs.</summary>
    public sealed class WorkbookView : DocumentView
    {
        private sealed class SheetTabs : Control
        {
            public List<string> Names = new List<string>();
            public int Active;
            public event EventHandler ActiveChanged;
            private int hover = -1;
            public SheetTabs()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                Height = 36; Cursor = Cursors.Hand;
            }
            private List<Rectangle> Tabs()
            {
                List<Rectangle> rects = new List<Rectangle>(); int x = 12;
                foreach (string name in Names)
                {
                    int w = Math.Max(72, Math.Min(200, UiDraw.TextSize(name, UiFonts.Body).Width + 30));
                    rects.Add(new Rectangle(x, 4, w, 28)); x += w + 4;
                }
                return rects;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Palette p = Palette.Current;
                e.Graphics.Clear(p.BgPanel);
                using (Pen pen = new Pen(p.Border)) e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
                List<Rectangle> rects = Tabs();
                for (int i = 0; i < rects.Count; i++)
                {
                    Rectangle r = rects[i]; if (r.X > Width) break;
                    if (i == Active) { UiDraw.FillRound(e.Graphics, r, 6, p.BgSell); e.Graphics.FillRectangle(new SolidBrush(p.Accent), r.X + 12, r.Bottom - 2, r.Width - 24, 2); }
                    else if (i == hover) UiDraw.FillRound(e.Graphics, r, 6, p.BgHover);
                    UiDraw.Text(e.Graphics, Names[i], i == Active ? UiFonts.Bold : UiFonts.Body, i == Active ? p.Accent : p.TextMuted, new Rectangle(r.X + 10, r.Y, r.Width - 20, r.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e); int h = -1; List<Rectangle> rs = Tabs();
                for (int i = 0; i < rs.Count; i++) if (rs[i].Contains(e.Location)) h = i;
                if (h != hover) { hover = h; Invalidate(); }
            }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e); List<Rectangle> rs = Tabs();
                for (int i = 0; i < rs.Count; i++) if (rs[i].Contains(e.Location) && i != Active) { Active = i; Invalidate(); if (ActiveChanged != null) ActiveChanged(this, EventArgs.Empty); }
            }
        }

        private readonly BufferedGrid grid = new BufferedGrid();
        private readonly SheetTabs tabs = new SheetTabs();
        private List<SheetData> sheets;
        private SheetData active;

        public override string StatusDetail
        {
            get
            {
                if (sheets == null || active == null) return "空工作簿";
                return "工作表 " + (tabs.Active + 1) + "/" + sheets.Count + "  ·  " + active.Rows.Count + " 行 × " + active.ColumnCount + " 列  ·  只读" + (active.Truncated ? "  ·  大表已限量预览" : "");
            }
        }
        public override string CursorDetail { get { return "只读 · 下拉虚拟化表格，仅按需绘制可见单元格"; } }

        public override string ActiveMode { get { return "native"; } }
        public override List<ModeOption> GetModes()
        {
            List<ModeOption> m = new List<ModeOption>();
            m.Add(new ModeOption("webview", "WebView"));
            m.Add(new ModeOption("native", "原生只读"));
            return m;
        }
        public override void SetMode(string key)
        {
            if (key == "webview" && Tab != null && Host != null)
            {
                Tab.PreferNativeOffice = false;
                Host.SwitchOfficeViewToWebView(Tab, "已切换到 WebView2 Excel 富预览");
            }
        }

        public WorkbookView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            BackColor = Palette.Current.Bg;
            sheets = OfficeFormats.ReadWorkbook(tab.Path);
            grid.Dock = DockStyle.Fill;
            grid.BorderStyle = BorderStyle.None;
            grid.ReadOnly = true;
            grid.VirtualMode = true;
            grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
            grid.RowHeadersWidth = 56; grid.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 30; grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.ScrollBars = ScrollBars.Both;
            grid.ShowCellErrors = false; grid.ShowEditingIcon = false;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
            grid.CellValueNeeded += GridCellValueNeeded;
            grid.RowPostPaint += GridRowPostPaint;
            tabs.Dock = DockStyle.Top;
            Controls.Add(grid);
            Controls.Add(tabs);
            tabs.BringToFront();
            tabs.ActiveChanged += delegate { ShowSheet(tabs.Active); };
            for (int i = 0; i < sheets.Count; i++) tabs.Names.Add(sheets[i].Name);
            ApplyTheme();
            if (sheets.Count > 0) ShowSheet(0);
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e) { ApplyTheme(); }

        private void GridRowPostPaint(object sender, DataGridViewRowPostPaintEventArgs e)
        {
            if (e.RowIndex < 0) return;
            Palette p = Palette.Current;
            Rectangle r = new Rectangle(0, e.RowBounds.Top, grid.RowHeadersWidth, e.RowBounds.Height);
            using (SolidBrush b = new SolidBrush(p.BgElev)) e.Graphics.FillRectangle(b, r);
            UiDraw.Text(e.Graphics, (e.RowIndex + 1).ToString(), UiFonts.MonoSmall, p.TextDim, r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void GridCellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (active == null || e.RowIndex < 0 || e.RowIndex >= active.Rows.Count) { e.Value = ""; return; }
            List<string> row = active.Rows[e.RowIndex];
            e.Value = e.ColumnIndex < row.Count ? row[e.ColumnIndex] : "";
        }

        private static string ColumnName(int index)
        {
            string s = ""; index++;
            while (index > 0) { int rem = (index - 1) % 26; s = (char)('A' + rem) + s; index = (index - 1) / 26; }
            return s;
        }

        private void ShowSheet(int index)
        {
            if (index < 0 || index >= sheets.Count) return;
            tabs.Active = index; active = sheets[index];
            grid.Columns.Clear(); grid.Rows.Clear();
            int cols = Math.Max(1, active.ColumnCount);
            for (int c = 0; c < cols; c++)
            {
                DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn();
                col.HeaderText = ColumnName(c); col.Name = "c" + c; col.Width = 112; col.SortMode = DataGridViewColumnSortMode.NotSortable;
                grid.Columns.Add(col);
            }
            grid.RowCount = active.Rows.Count;
            grid.Invalidate(); tabs.Invalidate(); NotifyStateChanged();
        }

        public override void ApplyTheme()
        {
            Palette p = Palette.Current;
            BackColor = p.Bg;
            grid.BackgroundColor = p.Bg;
            grid.GridColor = p.Border;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = p.BgElev; grid.ColumnHeadersDefaultCellStyle.ForeColor = p.TextMuted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.BgElev; grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = p.Text;
            grid.ColumnHeadersDefaultCellStyle.Font = UiFonts.Bold;
            grid.RowHeadersDefaultCellStyle.BackColor = p.BgElev; grid.RowHeadersDefaultCellStyle.ForeColor = p.TextDim;
            grid.RowHeadersDefaultCellStyle.SelectionBackColor = p.BgElev; grid.RowHeadersDefaultCellStyle.SelectionForeColor = p.TextDim;
            grid.RowHeadersDefaultCellStyle.Font = UiFonts.MonoSmall;
            grid.DefaultCellStyle.BackColor = p.Bg; grid.DefaultCellStyle.ForeColor = p.Text;
            grid.DefaultCellStyle.SelectionBackColor = p.BgSell; grid.DefaultCellStyle.SelectionForeColor = p.Text;
            grid.DefaultCellStyle.Font = UiFonts.Body;
            grid.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            grid.AlternatingRowsDefaultCellStyle.BackColor = UiDraw.Mix(p.Bg, p.BgElev, 0.35f);
            grid.AlternatingRowsDefaultCellStyle.ForeColor = p.Text;
            grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = p.BgSell; grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = p.Text;
            tabs.Invalidate(); Invalidate(true);
        }

        public override void ReloadFromDisk()
        {
            if (Tab == null || Tab.Path == null) return;
            sheets = OfficeFormats.ReadWorkbook(Tab.Path);
            tabs.Names.Clear(); foreach (SheetData s in sheets) tabs.Names.Add(s.Name);
            if (sheets.Count > 0) ShowSheet(0); else { active = null; grid.Rows.Clear(); grid.Columns.Clear(); }
            tabs.Invalidate();
        }

        public override void FocusContent() { grid.Focus(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Palette.Changed -= PaletteChanged;
            base.Dispose(disposing);
        }
    }

    /// <summary>Read-only slide deck cards drawn natively with GDI+ text layout. No browser renderer.</summary>
    public sealed class SlidesView : DocumentView
    {
        private readonly SlideDeckData deck;
        private int totalHeight = 0;
        private const int CardMaxWidth = 920;

        public override string StatusDetail { get { return deck.Slides.Count + " 页幻灯片  ·  只读  ·  原生文本布局"; } }
        public override string CursorDetail { get { return "滚轮滚动 · 原生 PPTX 文本提取"; } }

        public override string ActiveMode { get { return "native"; } }
        public override List<ModeOption> GetModes()
        {
            List<ModeOption> m = new List<ModeOption>();
            m.Add(new ModeOption("webview", "WebView"));
            m.Add(new ModeOption("native", "原生只读"));
            return m;
        }
        public override void SetMode(string key)
        {
            if (key == "webview" && Tab != null && Host != null)
            {
                Tab.PreferNativeOffice = false;
                Host.SwitchOfficeViewToWebView(Tab, "已切换到 WebView2 PowerPoint 富预览");
            }
        }

        public SlidesView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            BackColor = Palette.Current.Bg;
            AutoScroll = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            deck = OfficeFormats.ReadPptx(tab.Path);
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e) { Invalidate(); }

        private int CardWidth { get { return Math.Min(CardMaxWidth, Math.Max(280, ClientSize.Width - 56)); } }

        private Size MeasureCard(SlideData s, int width)
        {
            Palette p = Palette.Current;
            int inner = width - 56;
            int h = 24;
            h += UiDraw.TextSize("SLIDE 00 / 00", UiFonts.Small).Height + 9;
            Font titleFont = new Font("Microsoft YaHei UI", 17F, FontStyle.Bold);
            Size ts = TextRenderer.MeasureText(s.Title ?? "", titleFont, new Size(inner, 10000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            h += Math.Max(30, ts.Height) + 12;
            h += 1 + 16;
            Font bodyFont = new Font("Microsoft YaHei UI", 10.5F);
            foreach (string line in s.Lines)
            {
                Size ls = TextRenderer.MeasureText(line ?? "", bodyFont, new Size(inner - 22, 10000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                h += Math.Max(24, ls.Height + 8);
            }
            if (!string.IsNullOrEmpty(s.Notes))
            {
                h += 12;
                Size ns = TextRenderer.MeasureText(s.Notes, UiFonts.Small, new Size(inner - 24, 10000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                h += ns.Height + 20;
            }
            h += 22;
            return new Size(width, h);
        }

        private int CalculateTotal()
        {
            int w = CardWidth; int y = 24;
            foreach (SlideData s in deck.Slides) y += MeasureCard(s, w).Height + 24;
            return y + 20;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            totalHeight = CalculateTotal();
            AutoScrollMinSize = new Size(0, totalHeight);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Palette p = Palette.Current;
            Graphics g = e.Graphics;
            g.Clear(p.Bg);
            g.TranslateTransform(0, AutoScrollPosition.Y);
            int w = CardWidth; int x = Math.Max(24, (ClientSize.Width - w) / 2); int y = 24;
            for (int i = 0; i < deck.Slides.Count; i++)
            {
                SlideData s = deck.Slides[i];
                Size size = MeasureCard(s, w);
                Rectangle card = new Rectangle(x, y, size.Width, size.Height);
                UiDraw.FillRound(g, new Rectangle(card.X + 2, card.Y + 5, card.Width, card.Height), 14, UiDraw.Alpha(p.Shadow, 55));
                UiDraw.FillRound(g, card, 14, p.Card);
                UiDraw.StrokeRound(g, card, 14, p.Border);
                // accent spine
                using (SolidBrush accent = new SolidBrush(i == 0 ? p.Accent : p.AccentSoft)) g.FillRectangle(accent, card.X, card.Y + 22, 4, 46);
                int tx = card.X + 28, ty = card.Y + 22, inner = card.Width - 56;
                string label = "SLIDE " + (i + 1).ToString("00") + " / " + deck.Slides.Count.ToString("00");
                UiDraw.Text(g, label, UiFonts.Small, p.Accent, new Rectangle(tx, ty, inner, 18), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                ty += 22;
                Font titleFont = new Font("Microsoft YaHei UI", 17F, FontStyle.Bold);
                Size titleSize = TextRenderer.MeasureText(s.Title ?? "", titleFont, new Size(inner, 10000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                UiDraw.Text(g, s.Title ?? "", titleFont, p.Text, new Rectangle(tx, ty, inner, Math.Max(30, titleSize.Height)), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                ty += Math.Max(30, titleSize.Height) + 12;
                using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, tx, ty, tx + inner, ty);
                ty += 16;
                Font bodyFont = new Font("Microsoft YaHei UI", 10.5F);
                foreach (string line in s.Lines)
                {
                    string clean = line ?? "";
                    Size ls = TextRenderer.MeasureText(clean, bodyFont, new Size(inner - 22, 10000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    UiDraw.Text(g, "•", bodyFont, p.Accent, new Rectangle(tx, ty + 1, 16, 22), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding);
                    UiDraw.Text(g, clean, bodyFont, p.Text, new Rectangle(tx + 18, ty, inner - 18, Math.Max(24, ls.Height + 8)), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    ty += Math.Max(24, ls.Height + 8);
                }
                if (s.Lines.Count == 0 && string.IsNullOrEmpty(s.Notes))
                {
                    UiDraw.Text(g, "（此页没有可提取的文本）", UiFonts.Body, p.TextDim, new Rectangle(tx, ty, inner, 24), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    ty += 24;
                }
                if (!string.IsNullOrEmpty(s.Notes))
                {
                    ty += 12;
                    Rectangle note = new Rectangle(tx, ty, inner, 1000);
                    Size ns = TextRenderer.MeasureText(s.Notes, UiFonts.Small, new Size(inner - 24, 10000), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    note.Height = ns.Height + 20;
                    UiDraw.FillRound(g, note, 8, p.BgElev);
                    UiDraw.Text(g, "备注", UiFonts.Tiny, p.TextDim, new Rectangle(note.X + 12, note.Y + 6, 80, 16), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    UiDraw.Text(g, s.Notes, UiFonts.Small, p.TextMuted, new Rectangle(note.X + 12, note.Y + 22, note.Width - 24, note.Height - 26), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    ty = note.Bottom;
                }
                y += size.Height + 24;
            }
            if (deck.Slides.Count == 0)
            {
                UiDraw.Text(g, "这个演示文稿没有可显示的幻灯片。", UiFonts.Section, p.TextMuted, new Rectangle(40, 50, Math.Max(200, ClientSize.Width - 80), 30), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        public override void ReloadFromDisk() { /* deck is rebuilt only by reopening; read-only */ }
        public override void FocusContent() { Focus(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Palette.Changed -= PaletteChanged;
            base.Dispose(disposing);
        }
    }
}
