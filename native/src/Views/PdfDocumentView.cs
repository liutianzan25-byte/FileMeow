using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using FileMeow.Core;
using PdfiumViewer;

namespace FileMeow.Native
{
    /// <summary>Embedded PDF rendering through the native PDFium library (single local process, no JS).</summary>
    public sealed class PdfDocumentView : DocumentView
    {
        private readonly PdfViewer viewer = new PdfViewer();
        private readonly PdfFindWidget findWidget;
        private readonly Timer pageTimer = new Timer();
        private PdfDocument document;
        private int currentPage = 1;
        private bool suppressScrollTracking;
        private readonly List<PdfMatch> searchMatches = new List<PdfMatch>();
        private int searchCurrent = -1;
        private const int MaxSearchMatches = 2000;

        public event EventHandler ViewStateChanged;

        public int PageCount { get { return document == null ? 0 : document.PageCount; } }
        public int CurrentPage { get { return Math.Max(1, Math.Min(Math.Max(1, PageCount), currentPage)); } }
        public double Zoom
        {
            get
            {
                try { return viewer.Renderer.Zoom; }
                catch { return 1; }
            }
        }
        public int ZoomPercent { get { return (int)Math.Round(Zoom * 100); } }
        public bool CanZoomIn { get { return Zoom < 5.0 - 0.001; } }
        public bool CanZoomOut { get { return Zoom > 0.1 + 0.001; } }
        public override bool SupportsFind { get { return true; } }
        public override bool SupportsFindReplace { get { return false; } }
        public override string StatusDetail
        {
            get { return PageCount + " 页  ·  缩放 " + ZoomPercent + "%  ·  PDFium 原生渲染（只读）"; }
        }
        public override string CursorDetail { get { return "Ctrl+H 查找  ·  顶部 + / − 缩放、点击页码跳转  ·  Ctrl+Alt+P 打印"; } }
        internal PdfFindWidget FindWindow { get { return findWidget; } }
        internal PdfDocument SourceDocument { get { return document; } }
        internal int SearchMatchCount { get { return searchMatches.Count; } }
        internal int SearchCurrentMatch { get { return searchCurrent; } }
        internal bool StockToolbarVisible { get { return viewer.ShowToolbar; } }
        internal int RawRendererPage { get { try { return viewer.Renderer.Page; } catch { return -1; } } }
        internal void TestScrollPageDown()
        {
            try { viewer.Renderer.PerformScroll(ScrollAction.PageDown, Orientation.Vertical); } catch { }
        }
        internal int SearchMarkerCount
        {
            get
            {
                try { return viewer.Renderer.Markers.Count; }
                catch { return 0; }
            }
        }

        public PdfDocumentView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            BackColor = Palette.Current.Bg;
            viewer.Dock = DockStyle.Fill;
            viewer.BorderStyle = BorderStyle.None;
            // The stock PdfiumViewer toolbar is a row of tiny, ordinary-looking
            // icons. PDF controls now live in the tab strip (+ / − / page).
            viewer.ShowToolbar = false;
            viewer.ShowBookmarks = false;
            viewer.ZoomMode = PdfViewerZoomMode.FitWidth;
            Controls.Add(viewer);
            document = PdfDocument.Load(tab.Path);
            viewer.Document = document;
            viewer.Renderer.Scroll += RendererScroll;
            viewer.Renderer.ZoomChanged += RendererZoomChanged;
            // PDFium updates its visible-page index during painting; wheel,
            // scrollbar and programmatic scrolls do not all surface a
            // Scroll event. A light poll keeps the header label truthful.
            pageTimer.Interval = 120;
            pageTimer.Tick += delegate { SyncCurrentPageFromRenderer(); };
            pageTimer.Start();
            findWidget = new PdfFindWidget(this);
            findWidget.Visible = false;
            Controls.Add(findWidget);
            ApplyTheme();
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e) { ApplyTheme(); }

        public override void ApplyTheme()
        {
            Palette p = Palette.Current;
            BackColor = p.Bg;
            viewer.BackColor = p.Bg;
            try { viewer.Renderer.BackColor = p.Bg; } catch { }
            if (findWidget != null) findWidget.Invalidate();
            viewer.Invalidate(true);
        }

        private void RendererScroll(object sender, ScrollEventArgs e) { SyncCurrentPageFromRenderer(); }
        private void RendererZoomChanged(object sender, EventArgs e) { NotifyViewStateChanged(); }

        private void SyncCurrentPageFromRenderer()
        {
            if (suppressScrollTracking || document == null) return;
            int page;
            try { page = viewer.Renderer.Page + 1; }
            catch { return; }
            page = Math.Max(1, Math.Min(PageCount, page));
            if (page == currentPage) return;
            currentPage = page;
            NotifyViewStateChanged();
        }

        private void NotifyViewStateChanged()
        {
            if (ViewStateChanged != null) ViewStateChanged(this, EventArgs.Empty);
        }

        public void ZoomIn()
        {
            try { if (CanZoomIn) viewer.Renderer.ZoomIn(); } catch { }
            NotifyViewStateChanged();
            try { FocusContent(); } catch { }
        }

        public void ZoomOut()
        {
            try { if (CanZoomOut) viewer.Renderer.ZoomOut(); } catch { }
            NotifyViewStateChanged();
            try { FocusContent(); } catch { }
        }

        public void GoToPage(int pageNumber)
        {
            int target = Math.Max(1, Math.Min(Math.Max(1, PageCount), pageNumber));
            suppressScrollTracking = true;
            try { viewer.Renderer.Page = target - 1; }
            catch { }
            finally { suppressScrollTracking = false; }
            currentPage = target;
            NotifyViewStateChanged();
        }

        public override void ShowFind(bool replace)
        {
            // Ctrl+H is a find-only shortcut for PDFs: read-only documents have
            // no replace mode, and no search icon is placed in the header.
            findWidget.Open();
        }

        internal void LayoutFindWidget()
        {
            if (findWidget == null) return;
            int w = Math.Min(402, Math.Max(300, Width - 36));
            findWidget.Bounds = new Rectangle(Math.Max(0, Width - w - 18), 8, w, 40);
        }

        internal List<PdfMatch> SearchPdf(string query, bool matchCase, bool wholeWord)
        {
            if (document == null || string.IsNullOrEmpty(query)) return new List<PdfMatch>();
            try
            {
                PdfMatches found = document.Search(query, matchCase, wholeWord);
                List<PdfMatch> result = new List<PdfMatch>();
                if (found != null && found.Items != null)
                {
                    foreach (PdfMatch match in found.Items)
                    {
                        if (match == null) continue;
                        result.Add(match);
                        if (result.Count >= MaxSearchMatches) break;
                    }
                }
                return result;
            }
            catch { return null; }
        }

        internal void ApplySearchHighlights(IList<PdfMatch> matches, int currentIndex, bool navigate)
        {
            searchMatches.Clear();
            if (matches != null) foreach (PdfMatch match in matches) if (match != null) searchMatches.Add(match);
            searchCurrent = searchMatches.Count == 0 ? -1 : Math.Max(0, Math.Min(searchMatches.Count - 1, currentIndex));
            RebuildSearchMarkers();
            if (navigate && searchCurrent >= 0) NavigateToSearchMatch(searchCurrent);
            else
            {
                try { viewer.Renderer.Invalidate(true); } catch { }
            }
        }

        internal void NavigateToSearchMatch(int index)
        {
            if (index < 0 || index >= searchMatches.Count) return;
            searchCurrent = index;
            PdfMatch match = searchMatches[index];
            int page = Math.Max(0, Math.Min(Math.Max(0, PageCount - 1), match.Page));
            suppressScrollTracking = true;
            try
            {
                viewer.Renderer.Page = page;
                IList<PdfRectangle> bounds = document == null ? null : document.GetTextBounds(match.TextSpan);
                if (bounds != null && bounds.Count > 0) viewer.Renderer.ScrollIntoView(bounds[0]);
            }
            catch { }
            finally { suppressScrollTracking = false; }
            currentPage = page + 1;
            RebuildSearchMarkers();
            NotifyViewStateChanged();
            try { viewer.Renderer.Invalidate(true); } catch { }
        }

        private void RebuildSearchMarkers()
        {
            try { viewer.Renderer.Markers.Clear(); } catch { return; }
            if (document == null || searchMatches.Count == 0) return;
            Palette p = Palette.Current;
            for (int i = 0; i < searchMatches.Count; i++)
            {
                bool current = i == searchCurrent;
                Color fill = current ? Color.FromArgb(125, p.Amber) : Color.FromArgb(60, p.Amber);
                Color border = current ? p.Orange : Color.FromArgb(150, p.Amber);
                try
                {
                    IList<PdfRectangle> bounds = document.GetTextBounds(searchMatches[i].TextSpan);
                    if (bounds == null) continue;
                    foreach (PdfRectangle rect in bounds)
                    {
                        if (!rect.IsValid) continue;
                        viewer.Renderer.Markers.Add(new PdfMarker(rect.Page, rect.Bounds, fill, border, current ? 1.5f : 1f));
                    }
                }
                catch { }
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutFindWidget();
        }

        public override void FocusContent()
        {
            try { viewer.Renderer.Focus(); } catch { try { viewer.Focus(); } catch { } }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Palette.Changed -= PaletteChanged;
                pageTimer.Stop(); pageTimer.Dispose();
                try { viewer.Renderer.Scroll -= RendererScroll; } catch { }
                try { viewer.Renderer.ZoomChanged -= RendererZoomChanged; } catch { }
                try { viewer.Renderer.Markers.Clear(); } catch { }
                try { viewer.Document = null; } catch { }
                if (document != null) { document.Dispose(); document = null; }
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>Quiet flat toolbar renderer matching the FileMeow palette.</summary>
    internal sealed class NativeToolStripRenderer : ToolStripProfessionalRenderer
    {
        private readonly Palette p;
        public NativeToolStripRenderer(Palette palette) : base(new NativeColorTable(palette)) { p = palette; RoundedEdges = false; }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(p.BgElev); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen pen = new Pen(p.Border)) e.Graphics.DrawLine(pen, 0, e.ToolStrip.Height - 1, e.ToolStrip.Width, e.ToolStrip.Height - 1);
        }
        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Pressed || e.Item.Selected)
            {
                Rectangle r = new Rectangle(1, 1, e.Item.Width - 2, e.Item.Height - 2);
                UiDraw.FillRound(e.Graphics, r, 6, e.Item.Pressed ? p.BgSell : p.BgHover);
            }
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? p.Text : p.TextDim;
            base.OnRenderItemText(e);
        }
    }

    internal sealed class NativeColorTable : ProfessionalColorTable
    {
        private readonly Palette p;
        public NativeColorTable(Palette palette) { p = palette; UseSystemColors = false; }
        public override Color ToolStripBorder { get { return p.Border; } }
        public override Color ToolStripGradientBegin { get { return p.BgElev; } }
        public override Color ToolStripGradientMiddle { get { return p.BgElev; } }
        public override Color ToolStripGradientEnd { get { return p.BgElev; } }
        public override Color ButtonSelectedHighlight { get { return p.BgHover; } }
        public override Color ButtonSelectedHighlightBorder { get { return p.BorderStrong; } }
        public override Color ButtonPressedHighlight { get { return p.BgSell; } }
        public override Color ButtonPressedHighlightBorder { get { return p.AccentSoft; } }
        public override Color ButtonCheckedHighlight { get { return p.BgSell; } }
        public override Color ButtonCheckedGradientBegin { get { return p.BgSell; } }
        public override Color ButtonCheckedGradientEnd { get { return p.BgSell; } }
        public override Color ButtonSelectedGradientBegin { get { return p.BgHover; } }
        public override Color ButtonSelectedGradientEnd { get { return p.BgHover; } }
        public override Color SeparatorDark { get { return p.Border; } }
        public override Color SeparatorLight { get { return p.Border; } }
        public override Color MenuItemSelected { get { return p.BgHover; } }
        public override Color MenuBorder { get { return p.BorderStrong; } }
        public override Color ToolStripDropDownBackground { get { return p.BgElev; } }
        public override Color ImageMarginGradientBegin { get { return p.BgElev; } }
        public override Color ImageMarginGradientMiddle { get { return p.BgElev; } }
        public override Color ImageMarginGradientEnd { get { return p.BgElev; } }
        public override Color MenuItemSelectedGradientBegin { get { return p.BgHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return p.BgHover; } }
        public override Color MenuItemBorder { get { return p.Border; } }
    }
}
