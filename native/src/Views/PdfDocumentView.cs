using System;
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
        private PdfDocument document;
        private long byteLength;

        public int PageCount { get { return document == null ? 0 : document.PageCount; } }
        public override string StatusDetail
        {
            get { return PageCount + " 页  ·  " + UiDraw.FormatBytes(byteLength) + "  ·  PDFium 原生渲染（只读）"; }
        }
        public override string CursorDetail { get { return "工具栏可翻页、缩放、打印"; } }

        public PdfDocumentView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            BackColor = Palette.Current.Bg;
            byteLength = new System.IO.FileInfo(tab.Path).Length;
            viewer.Dock = DockStyle.Fill;
            viewer.BorderStyle = BorderStyle.None;
            viewer.ShowToolbar = true;
            viewer.ShowBookmarks = false;
            viewer.ZoomMode = PdfViewerZoomMode.FitWidth;
            Controls.Add(viewer);
            document = PdfDocument.Load(tab.Path);
            viewer.Document = document;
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
            try { ApplyToolStripTheme(viewer, p); } catch { }
            viewer.Invalidate(true);
        }

        private static void ApplyToolStripTheme(Control root, Palette p)
        {
            foreach (Control c in root.Controls)
            {
                ToolStrip ts = c as ToolStrip;
                if (ts != null)
                {
                    ts.BackColor = p.BgElev;
                    ts.ForeColor = p.Text;
                    ts.GripStyle = ToolStripGripStyle.Hidden;
                    ts.Renderer = new NativeToolStripRenderer(p);
                    foreach (ToolStripItem item in ts.Items)
                    {
                        item.BackColor = p.BgElev; item.ForeColor = p.Text;
                        ToolStripTextBox tb = item as ToolStripTextBox;
                        if (tb != null && tb.TextBox != null) { tb.TextBox.BackColor = p.BgInput; tb.TextBox.ForeColor = p.Text; tb.TextBox.BorderStyle = BorderStyle.None; }
                        ToolStripComboBox cb = item as ToolStripComboBox;
                        if (cb != null && cb.ComboBox != null) { cb.ComboBox.BackColor = p.BgInput; cb.ComboBox.ForeColor = p.Text; cb.ComboBox.FlatStyle = FlatStyle.Flat; }
                        ToolStripButton btn = item as ToolStripButton;
                        if (btn != null) { btn.ForeColor = p.Text; btn.BackColor = p.BgElev; }
                    }
                }
                if (c.HasChildren) ApplyToolStripTheme(c, p);
            }
        }

        public override void FocusContent() { viewer.Focus(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Palette.Changed -= PaletteChanged;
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
