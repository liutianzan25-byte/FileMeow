using System;
using System.Drawing;
using System.Windows.Forms;

namespace FileMeow.Native
{
    /// <summary>
    /// Thin, theme-aware vertical separator handle. Dragging reports horizontal
    /// movement in logical pixels; double-click restores the original size.
    /// </summary>
    internal sealed class PaneGrip : DpiControl
    {
        public event Action<int> Moved;
        public event Action DragCompleted;
        public event Action ResetRequested;
        public bool PanelTone;
        private bool dragging, hover;
        private int lastScreenX;

        public PaneGrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Width = 5;
            BackColor = Palette.Current.Bg;
            TabStop = false;
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e)
        {
            BackColor = PanelTone ? Palette.Current.BgPanel : Palette.Current.Bg;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current;
            Graphics g = UiDpi.BeginPaint(e.Graphics);
            g.Clear(PanelTone ? p.BgPanel : p.Bg);
            int x = Math.Max(0, Width / 2);
            using (Pen pen = new Pen(dragging || hover ? p.Accent : p.LineSoft, dragging || hover ? 1.5f : 1f))
                g.DrawLine(pen, x + 0.5f, 0, x + 0.5f, Height);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hover = true; Cursor = Cursors.SizeWE; Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = false; if (!dragging) Cursor = Cursors.Default; Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks == 2)
            {
                dragging = false;
                if (ResetRequested != null) ResetRequested();
                return;
            }
            dragging = true;
            hover = true;
            // Use the event's own screen position rather than Cursor.Position:
            // this stays correct while the handle moves under pointer capture
            // (and also for window-directed input that does not move the
            // desktop cursor).
            lastScreenX = PointToScreen(e.Location).X;
            Capture = true;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;
            int now = PointToScreen(e.Location).X;
            int delta = UiDpi.Lp(now - lastScreenX);
            if (delta == 0) return;
            lastScreenX = now;
            if (Moved != null) Moved(delta);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging) return;
            dragging = false;
            Capture = false;
            if (!ClientRectangle.Contains(e.Location)) hover = false;
            Cursor = ClientRectangle.Contains(e.Location) ? Cursors.SizeWE : Cursors.Default;
            Invalidate();
            if (DragCompleted != null) DragCompleted();
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            if (ResetRequested != null) ResetRequested();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Palette.Changed -= PaletteChanged;
            base.Dispose(disposing);
        }
    }
}
