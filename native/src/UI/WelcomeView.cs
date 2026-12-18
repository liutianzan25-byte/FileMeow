using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    /// <summary>First screen (no open tabs): hero, quick actions and visible recents, all GDI+ drawn.</summary>
    public sealed class WelcomeView : ScrollableControl
    {
        public event Action<string> OpenPath;
        public event Action<string> Command;
        public AppStore Store;
        private sealed class HitRegion { public Rectangle Rect; public string Key; public bool IsRecent; }
        private readonly List<HitRegion> regions = new List<HitRegion>();
        private List<RecentEntry> recents = new List<RecentEntry>();
        private string hover = "";

        public WelcomeView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Current.Bg;
            AutoScroll = true;
            AutoScrollMinSize = new Size(0, 670);
            Palette.Changed += PaletteChanged;
        }
        private void PaletteChanged(object sender, EventArgs e) { BackColor = Palette.Current.Bg; Invalidate(); }
        public void RefreshData()
        {
            if (Store == null) return;
            recents = Store.VisibleRecents(AppStore.NowMs());
            Invalidate();
        }
        private Rectangle AddRegion(Rectangle r, string key, bool recent) { HitRegion g = new HitRegion(); g.Rect = r; g.Key = key; g.IsRecent = recent; regions.Add(g); return r; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current; Graphics g = e.Graphics; g.Clear(p.Bg);
            g.TranslateTransform(0, AutoScrollPosition.Y);
            regions.Clear();
            int W = ClientSize.Width; int x = Math.Max(34, Math.Min(64, W / 16)); int w = Math.Max(320, W - x * 2); int y = 34;
            UiDraw.Text(g, "LIGHTWEIGHT FILE WORKSPACE", UiFonts.Small, p.Accent, new Rectangle(x, y, w, 20), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            y += 24;
            using (Font hero = new Font("Microsoft YaHei UI", 31F, FontStyle.Bold))
                UiDraw.Text(g, "FileMeow", hero, p.Text, new Rectangle(x, y, w, 60), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            y += 64;
            UiDraw.Text(g, "打开快、找得到、看得清、改得动。", UiFonts.Section, p.TextMuted, new Rectangle(x, y, w, 32), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            y += 44;
            int chipX = x;
            chipX = DrawChip(g, p, chipX, y, "原生 Win32 界面");
            chipX = DrawChip(g, p, chipX, y, "单进程");
            chipX = DrawChip(g, p, chipX, y, "无 Chromium / Electron / WebView");
            y += 56;

            UiDraw.Text(g, "快速开始", UiFonts.Title, p.Text, new Rectangle(x, y, w, 26), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            y += 34;
            int gap = 12; int cw = (w - gap * 2) / 3;
            Rectangle open = new Rectangle(x, y, cw, 78);
            Rectangle quick = new Rectangle(x + cw + gap, y, cw, 78);
            Rectangle folder = new Rectangle(x + (cw + gap) * 2, y, cw, 78);
            DrawAction(g, p, open, "打开文件", "从任意磁盘位置打开  Ctrl+O", "\uE8E5", "open");
            DrawAction(g, p, quick, "快速打开", "在当前工作区搜索最近文件  Ctrl+P", "\uE721", "quick");
            DrawAction(g, p, folder, "选择工作区", "让资源管理器与全文搜索有根可循", "\uE8B7", "folder");
            y += 104;

            string sub = Store != null && RangeSpec.Normalize(Store.Settings.RecentDays, 3) == 0 ? "历史记录已关闭（设置 → 历史记录查看范围）" : "按你的查看范围显示 · 最近 " + RangeSpec.Normalize(Store == null ? 3 : Store.Settings.RecentDays, 3) + " 天";
            UiDraw.Text(g, "最近打开", UiFonts.Title, p.Text, new Rectangle(x, y, 140, 26), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            UiDraw.Text(g, sub, UiFonts.Small, p.TextDim, new Rectangle(x + 96, y, w - 96, 26), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            y += 34;
            if (recents.Count == 0)
            {
                Rectangle empty = new Rectangle(x, y, w, 68);
                UiDraw.FillRound(g, empty, 10, p.Card); UiDraw.StrokeRound(g, empty, 10, p.Border);
                string msg = Store != null && RangeSpec.Normalize(Store.Settings.RecentDays, 3) == 0 ? "历史记录已关闭。可随时在 设置 → 历史记录查看范围 中重新开启。" : "还没有最近打开的文件。按 Ctrl+O 打开第一个文件，它会出现在这里。";
                UiDraw.Text(g, msg, UiFonts.Body, p.TextMuted, new Rectangle(empty.X + 20, empty.Y, empty.Width - 40, empty.Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                y += 80;
            }
            else
            {
                int limit = Math.Min(recents.Count, 5);
                for (int i = 0; i < limit; i++)
                {
                    RecentEntry re = recents[i]; Rectangle r = new Rectangle(x, y, w, 44);
                    bool h = hover == "recent:" + re.Path;
                    UiDraw.FillRound(g, r, 9, h ? p.BgHover : p.Card);
                    UiDraw.StrokeRound(g, r, 9, h ? p.BorderStrong : p.Border);
                    Color ac = FileClassifier.Accent(FileClassifier.ClassifyByExtension(re.Path), re.Path);
                    Rectangle badge = new Rectangle(r.X + 14, r.Y + 11, 34, 22);
                    UiDraw.FillRound(g, badge, 5, UiDraw.Alpha(ac, 34));
                    UiDraw.Text(g, FileClassifier.Badge(FileClassifier.ClassifyByExtension(re.Path), re.Path), UiFonts.Tiny, ac, badge, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    UiDraw.Text(g, re.Name, UiFonts.Body, p.Text, new Rectangle(r.X + 60, r.Y + 4, r.Width - 200, 20), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    UiDraw.Text(g, re.Path, UiFonts.Tiny, p.TextDim, new Rectangle(r.X + 60, r.Y + 22, r.Width - 200, 17), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    UiDraw.Text(g, UiDraw.TimeAgo(re.At, AppStore.NowMs()), UiFonts.Small, p.TextDim, new Rectangle(r.Right - 128, r.Y, 112, r.Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    AddRegion(r, re.Path, true);
                    y += 49;
                }
            }
            y += 14;
            UiDraw.Text(g, "FileMeow " + AppInfo.Version + " · Native  ·  记录最多保留 30 天，可在设置中调整查看与恢复范围", UiFonts.Tiny, p.TextDim, new Rectangle(x, y, w, 20), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            g.ResetTransform();
        }
        private int DrawChip(Graphics g, Palette p, int x, int y, string text)
        {
            int tw = UiDraw.TextSize(text, UiFonts.Small).Width;
            Rectangle r = new Rectangle(x, y, tw + 22, 26);
            UiDraw.FillRound(g, r, 13, p.BgElev); UiDraw.StrokeRound(g, r, 13, p.Border);
            UiDraw.Text(g, text, UiFonts.Small, p.TextMuted, r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return x + r.Width + 8;
        }
        private void DrawAction(Graphics g, Palette p, Rectangle r, string title, string hint, string glyph, string key)
        {
            bool h = hover == "cmd:" + key;
            UiDraw.FillRound(g, r, 10, h ? p.BgHover : p.Card);
            UiDraw.StrokeRound(g, r, 10, h ? p.AccentSoft : p.Border);
            Rectangle ic = new Rectangle(r.X + 14, r.Y + 18, 36, 36);
            UiDraw.FillRound(g, ic, 9, p.BgSell);
            UiDraw.Icon(g, glyph, UiFonts.IconLarge, p.Accent, ic);
            UiDraw.Text(g, title, UiFonts.Bold, p.Text, new Rectangle(r.X + 60, r.Y + 13, r.Width - 68, 24), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            UiDraw.Text(g, hint, UiFonts.Tiny, p.TextMuted, new Rectangle(r.X + 60, r.Y + 38, r.Width - 68, 26), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            AddRegion(r, "cmd:" + key, false);
        }
        private HitRegion RegionAt(Point pt)
        {
            int px = pt.X, py = pt.Y - AutoScrollPosition.Y;
            foreach (HitRegion r in regions) if (r.Rect.Contains(px, py)) return r;
            return null;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); HitRegion r = RegionAt(e.Location); string key = r == null ? "" : (r.IsRecent ? "recent:" + r.Key : r.Key);
            if (key != hover) { hover = key; Cursor = key == "" ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = ""; Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { int y = Math.Max(0, -AutoScrollPosition.Y - Math.Sign(e.Delta) * 64); AutoScrollPosition = new Point(0, y); Invalidate(); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e); if (e.Button != MouseButtons.Left) return;
            HitRegion r = RegionAt(e.Location); if (r == null) return;
            if (r.IsRecent) { if (OpenPath != null) OpenPath(r.Key); }
            else if (r.Key.StartsWith("cmd:")) { if (Command != null) Command(r.Key.Substring(4)); }
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= PaletteChanged; base.Dispose(disposing); }
    }
}
