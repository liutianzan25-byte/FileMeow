using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FileMeow.Native
{
    /// <summary>
    /// PDF counterpart of the source find panel. PDFium's text search is
    /// read-only, so this keeps the input, match count, "Aa"/"ab" filters and
    /// previous/next/close controls without the replace row or any toolbar icon.
    /// </summary>
    public sealed class PdfFindWidget : DpiUserControl
    {
        private readonly PdfDocumentView owner;
        private readonly TextBox findInput = new TextBox();
        private readonly Timer debounce = new Timer();
        private readonly List<KeyValuePair<string, Rectangle>> hits = new List<KeyValuePair<string, Rectangle>>();
        private Rectangle findRect, countRect;
        private string query = "", lastQuery = "", hover = "";
        private bool caseSensitive, wholeWord, suppress, openState, searching, failed;
        private int index;

        public bool IsOpen { get { return openState; } }
        internal string Query { get { return query; } }
        internal int MatchCount { get { return owner.SearchMatchCount; } }
        internal int CurrentMatch { get { return owner.SearchMatchCount == 0 ? 0 : index + 1; } }
        internal bool CaseSensitive { get { return caseSensitive; } }
        internal bool WholeWord { get { return wholeWord; } }
        internal string StatusText
        {
            get
            {
                if (failed) return "查找失败";
                if (query.Length == 0) return "";
                if (searching) return "查找中…";
                if (MatchCount == 0) return "无结果";
                return (index + 1) + " / " + MatchCount;
            }
        }

        public PdfFindWidget(PdfDocumentView pdfOwner)
        {
            owner = pdfOwner;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Current.BgTop;
            Visible = false;
            ConfigureInput();
            findInput.TextChanged += delegate
            {
                if (suppress) return;
                query = findInput.Text ?? "";
                RestartDebounce();
            };
            findInput.KeyDown += FindInputKeyDown;
            debounce.Interval = 140;
            debounce.Tick += delegate { debounce.Stop(); CollectMatches(); };
            Palette.Changed += OnPaletteChanged;
            ApplyPalette();
        }

        private void ConfigureInput()
        {
            findInput.BorderStyle = BorderStyle.None;
            findInput.AutoSize = false;
            findInput.Font = UiFonts.Body;
            findInput.Margin = new Padding(0);
            findInput.ShortcutsEnabled = true;
            findInput.HandleCreated += delegate { try { NativeMethods.SendMessage(findInput.Handle, 0x1501, (IntPtr)1, "在 PDF 中查找"); } catch { } };
            Controls.Add(findInput);
        }

        private void OnPaletteChanged(object sender, EventArgs e) { ApplyPalette(); Invalidate(); }
        private void ApplyPalette()
        {
            Palette p = Palette.Current;
            BackColor = p.BgTop;
            findInput.BackColor = p.BgInput;
            findInput.ForeColor = p.Text;
        }

        private void RestartDebounce()
        {
            debounce.Stop();
            searching = true;
            failed = false;
            Invalidate();
            if (query.Length == 0)
            {
                searching = false;
                index = 0;
                owner.ApplySearchHighlights(new List<PdfiumViewer.PdfMatch>(), -1, false);
                Invalidate();
                return;
            }
            debounce.Start();
        }

        public void Open()
        {
            bool wasOpen = Visible;
            if (!wasOpen)
            {
                query = lastQuery ?? "";
                suppress = true;
                if (findInput.Text != query) findInput.Text = query;
                suppress = false;
            }
            openState = true;
            Visible = true;
            owner.LayoutFindWidget();
            BringToFront();
            findInput.Focus();
            findInput.SelectAll();
            if (query.Length > 0) CollectMatches();
            else { searching = false; index = 0; owner.ApplySearchHighlights(new List<PdfiumViewer.PdfMatch>(), -1, false); Invalidate(); }
        }

        public void Close()
        {
            if (!openState) return;
            lastQuery = query ?? "";
            debounce.Stop();
            searching = false;
            openState = false;
            Visible = false;
            owner.ApplySearchHighlights(new List<PdfiumViewer.PdfMatch>(), -1, false);
            try { owner.FocusContent(); } catch { }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutRects();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutRects();
        }

        private void LayoutRects()
        {
            hits.Clear();
            int w = Width, h = Height;
            int rowW = Math.Max(40, w - 16), x = 8, y = 8;
            int countW = 72, togglesW = 48, btnW = 82;
            int inputW = Math.Max(36, rowW - countW - togglesW - btnW - 14);
            findRect = new Rectangle(x, y, inputW, 24);
            findInput.Bounds = UiDpi.P(new Rectangle(findRect.X + 8, findRect.Y + 3, Math.Max(8, findRect.Width - 16), 18));
            x += inputW + 4;
            countRect = new Rectangle(x, y, countW, 24);
            x += countW + 4;
            string[] toggleKeys = new string[] { "case", "word" };
            for (int i = 0; i < toggleKeys.Length; i++)
            {
                Rectangle r = new Rectangle(x, y + 1, 22, 22);
                hits.Add(new KeyValuePair<string, Rectangle>("toggle:" + toggleKeys[i], r));
                x += 24;
            }
            x += 4;
            string[] buttonKeys = new string[] { "prev", "next", "close" };
            for (int i = 0; i < buttonKeys.Length; i++)
            {
                Rectangle r = new Rectangle(x, y + 1, 22, 22);
                hits.Add(new KeyValuePair<string, Rectangle>(buttonKeys[i], r));
                x += 26;
            }
        }

        private bool ToggleOn(string key) { return key == "case" ? caseSensitive : wholeWord; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current;
            Graphics g = UiDpi.BeginPaint(e.Graphics);
            g.Clear(p.BgTop);
            UiDraw.StrokeRound(g, new Rectangle(0, 0, Width, Height), 8, p.BorderStrong);
            if (findInput.Focused) UiDraw.StrokeRound(g, Rectangle.Inflate(findRect, 2, 2), 7, p.BgSell);
            UiDraw.FillRound(g, findRect, 5, p.BgInput);
            UiDraw.StrokeRound(g, findRect, 5, findInput.Focused ? p.AccentSoft : p.Border);
            UiDraw.Text(g, StatusText, UiFonts.Small, failed ? p.Danger : p.TextDim, countRect, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            foreach (KeyValuePair<string, Rectangle> h in hits)
            {
                string key = h.Key; Rectangle r = h.Value; bool hovered = hover == key;
                if (key.StartsWith("toggle:"))
                {
                    string tk = key.Substring(7); bool on = ToggleOn(tk);
                    if (on) UiDraw.FillRound(g, r, 4, p.BgSell);
                    else if (hovered) UiDraw.FillRound(g, r, 4, p.BgHover);
                    string label = tk == "case" ? "Aa" : "ab";
                    UiDraw.Text(g, label, UiFonts.Tiny, on ? p.Accent : (hovered ? p.Text : p.TextDim), r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                else
                {
                    if (hovered) UiDraw.FillRound(g, r, 4, p.BgHover);
                    string icon = key == "prev" ? "arrow-up" : key == "next" ? "arrow-down" : "close";
                    FileIcons.Draw(g, icon, hovered ? p.Text : p.TextDim, new Rectangle(r.X + 4, r.Y + 4, 14, 14));
                }
            }
        }

        private string Hit(Point pt)
        {
            foreach (KeyValuePair<string, Rectangle> h in hits) if (h.Value.Contains(pt)) return h.Key;
            return "";
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string h = Hit(e.Location);
            if (h != hover) { hover = h; Cursor = h == "" ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = ""; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            string key = Hit(e.Location);
            if (key == "") return;
            if (key.StartsWith("toggle:"))
            {
                string tk = key.Substring(7);
                if (tk == "case") caseSensitive = !caseSensitive;
                else if (tk == "word") wholeWord = !wholeWord;
                debounce.Stop();
                CollectMatches();
            }
            else if (key == "prev") Step(-1);
            else if (key == "next") Step(1);
            else if (key == "close") Close();
        }

        private void FindInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Enter) { Step(e.Shift ? -1 : 1); e.Handled = true; e.SuppressKeyPress = true; }
        }

        internal void CollectMatches()
        {
            debounce.Stop();
            searching = false;
            failed = false;
            if (query.Length == 0)
            {
                index = 0;
                owner.ApplySearchHighlights(new List<PdfiumViewer.PdfMatch>(), -1, false);
                Invalidate();
                return;
            }
            List<PdfiumViewer.PdfMatch> found = owner.SearchPdf(query, caseSensitive, wholeWord);
            if (found == null)
            {
                failed = true;
                index = 0;
                owner.ApplySearchHighlights(new List<PdfiumViewer.PdfMatch>(), -1, false);
                Invalidate();
                return;
            }
            index = 0;
            owner.ApplySearchHighlights(found, found.Count > 0 ? 0 : -1, found.Count > 0);
            Invalidate();
        }

        private void Step(int direction)
        {
            if (!openState) return;
            int count = owner.SearchMatchCount;
            if (count == 0)
            {
                if (query.Length > 0) CollectMatches();
                count = owner.SearchMatchCount;
            }
            if (count == 0) return;
            index = (index + direction + count) % count;
            owner.NavigateToSearchMatch(index);
            Invalidate();
        }

        internal void TestSetQuery(string text)
        {
            query = text ?? "";
            suppress = true;
            findInput.Text = query;
            suppress = false;
            debounce.Stop();
            CollectMatches();
            findInput.Focus();
            findInput.Select(query.Length, 0);
            Invalidate();
        }

        internal void TestStep(int delta) { Step(delta); }
        internal void TestToggleCase() { caseSensitive = !caseSensitive; CollectMatches(); }
        internal void TestToggleWholeWord() { wholeWord = !wholeWord; CollectMatches(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Palette.Changed -= OnPaletteChanged;
                debounce.Stop();
                debounce.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
