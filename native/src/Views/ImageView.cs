using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    /// <summary>Native GDI+ image canvas: zoom, pan, fit/actual size, double-buffered with no browser layers.</summary>
    public sealed class ImageView : DocumentView
    {
        private Image image;
        private MemoryStream imageStream;
        private float zoom = 1f;
        private bool fit = true;
        private PointF pan = new PointF(0, 0);
        private bool dragging;
        private Point dragStart;
        private PointF panStart;
        private long byteLength;

        public override string StatusDetail
        {
            get
            {
                string s = image == null ? "无法读取图片" : image.Width + " × " + image.Height + " px  ·  缩放 " + (int)Math.Round(zoom * 100) + "%  ·  " + UiDraw.FormatBytes(byteLength) + "  ·  " + (fit ? "适应窗口" : "自由缩放");
                return s;
            }
        }
        public override string CursorDetail { get { return "滚轮缩放  ·  拖动平移  ·  双击切换适应/原始大小"; } }

        public ImageView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Current.Bg;
            byteLength = new FileInfo(tab.Path).Length;
            byte[] bytes = File.ReadAllBytes(tab.Path);
            imageStream = new MemoryStream(bytes);
            try
            {
                Image src = Image.FromStream(imageStream, true, true);
                image = new Bitmap(src);
                src.Dispose();
                try { if (image.RawFormat.Guid == ImageFormat.Gif.Guid) image.SelectActiveFrame(FrameDimension.Time, 0); } catch { }
            }
            catch
            {
                if (imageStream != null) imageStream.Dispose();
                throw new InvalidDataException("当前原生图像解码器无法读取此图片（可能是 WebP / AVIF 等较新的格式）。请点击上方「外部打开」使用系统默认应用。");
            }
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.Bg; Invalidate(); }

        public void ZoomToFit() { fit = true; pan = new PointF(0, 0); Invalidate(); NotifyStateChanged(); }
        public void ZoomActual() { fit = false; zoom = 1f; pan = new PointF(0, 0); Invalidate(); NotifyStateChanged(); }

        private float FitScale()
        {
            if (image == null || Width < 40 || Height < 40) return 1f;
            float sx = (Width - 72f) / image.Width;
            float sy = (Height - 72f) / image.Height;
            return Math.Max(0.02f, Math.Min(1f, Math.Min(sx, sy)));
        }

        private RectangleF ImageRect()
        {
            float z = fit ? FitScale() : zoom;
            float w = image.Width * z, h = image.Height * z;
            float x = (Width - w) / 2f + pan.X;
            float y = (Height - h) / 2f + pan.Y;
            return new RectangleF(x, y, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = UiDpi.BeginPaint(e.Graphics);
            Palette p = Palette.Current;
            g.Clear(p.Bg);
            if (image == null) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = zoom < 0.4f ? InterpolationMode.HighQualityBilinear : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            RectangleF dest = ImageRect();
            // Restrained checkerboard behind transparent images (drawn only inside a clip).
            RectangleF visible = RectangleF.Intersect(dest, new RectangleF(0, 0, Width, Height));
            if (visible.Width > 0 && visible.Height > 0)
            {
                using (SolidBrush dark = new SolidBrush(UiDraw.Mix(p.Bg, p.BgElev, 0.7f)))
                using (SolidBrush light = new SolidBrush(UiDraw.Mix(p.Bg, p.BgElev, 0.35f)))
                {
                    g.FillRectangle(dark, visible);
                    int tile = 16;
                    int startX = (int)Math.Floor(visible.Left / tile) * tile;
                    int startY = (int)Math.Floor(visible.Top / tile) * tile;
                    for (int y = startY; y < visible.Bottom; y += tile)
                    {
                        int step = ((y - startY) / tile) % 2 == 0 ? 2 : 1;
                        for (int x = startX + (step == 2 ? tile : 0); x < visible.Right; x += tile * 2)
                            g.FillRectangle(light, new Rectangle(x, y, tile, tile));
                    }
                }
            }
            using (SolidBrush shadow = new SolidBrush(UiDraw.Alpha(p.Shadow, 90)))
            {
                g.FillRectangle(shadow, dest.X + 4, dest.Y + 6, dest.Width, dest.Height);
            }
            g.DrawImage(image, dest);
            using (Pen border = new Pen(p.Border))
                g.DrawRectangle(border, dest.X, dest.Y, dest.Width, dest.Height);

            string tip = image.Width + " × " + image.Height + "   ·   " + (int)Math.Round((fit ? FitScale() : zoom) * 100) + "%   ·  滚轮缩放 / 拖动平移 / 双击切换";
            Size ts = UiDraw.TextSize(tip, UiFonts.Small);
            Rectangle pill = new Rectangle((Width - ts.Width - 28) / 2, Height - 46, ts.Width + 28, 30);
            if (pill.Width < Width - 20)
            {
                UiDraw.FillRound(g, pill, 15, UiDraw.Alpha(p.BgElev, 232));
                UiDraw.StrokeRound(g, pill, 15, p.Border);
                UiDraw.Text(g, tip, UiFonts.Small, p.TextMuted, pill, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (image == null) return;
            float current = fit ? FitScale() : zoom;
            float factor = e.Delta > 0 ? 1.12f : (1f / 1.12f);
            float next = Math.Max(0.02f, Math.Min(20f, current * factor));
            if (fit) { fit = false; zoom = current; pan = new PointF(0, 0); }
            zoom = next;
            Invalidate(); NotifyStateChanged();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                dragging = true; dragStart = e.Location; panStart = pan;
                Cursor = Cursors.SizeAll;
            }
            if (e.Button == MouseButtons.Middle) { fit = true; pan = new PointF(0, 0); Invalidate(); NotifyStateChanged(); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) { Cursor = Cursors.Hand; return; }
            if (fit) { fit = false; zoom = FitScale(); pan = new PointF(0, 0); panStart = pan; dragStart = e.Location; }
            pan = new PointF(panStart.X + (e.X - dragStart.X), panStart.Y + (e.Y - dragStart.Y));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) { dragging = false; Cursor = Cursors.Hand; }
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            if (fit) ZoomActual(); else ZoomToFit();
        }

        public override void FocusContent() { Focus(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Palette.Changed -= PaletteChanged;
                if (image != null) { image.Dispose(); image = null; }
                if (imageStream != null) { imageStream.Dispose(); imageStream = null; }
            }
            base.Dispose(disposing);
        }
    }
}
