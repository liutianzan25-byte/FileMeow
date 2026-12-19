using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FileMeow.Native
{
    /// <summary>Native rendering of the original "键盘快捷键" modal.</summary>
    public sealed class KeyboardShortcutsDialog : Form
    {
        private sealed class ShortcutRow { public string Label; public string Keys; public ShortcutRow(string label, string keys) { Label = label; Keys = keys; } }
        private sealed class ShortcutGroup { public string Title; public List<ShortcutRow> Rows = new List<ShortcutRow>(); public ShortcutGroup(string title, params string[] pairs) { Title = title; for (int i = 0; i + 1 < pairs.Length; i += 2) Rows.Add(new ShortcutRow(pairs[i], pairs[i + 1])); } }

        private readonly List<ShortcutGroup> groups = new List<ShortcutGroup>();
        private Rectangle closeRect;
        private bool closeHover;
        private const int W = 560;
        private const int HeaderH = 82;
        private const int Side = 18;
        private const int RowStep = 21;
        private const int GroupTitleStep = 23;
        private const int GroupGap = 16;
        private const int FooterH = 48;

        public KeyboardShortcutsDialog()
        {
            groups.Add(new ShortcutGroup("文件",
                "打开文件", "Ctrl O",
                "快速打开文件", "Ctrl P",
                "新建空白文件", "Ctrl N",
                "命令面板", "Ctrl Shift P",
                "保存当前文件", "Ctrl S",
                "打印当前文件", "Ctrl Alt P",
                "重新加载", "Ctrl R / F5",
                "关闭标签", "Ctrl W",
                "复制完整路径", "Ctrl Shift C"));
            groups.Add(new ShortcutGroup("视图",
                "预览 / 源码切换", "Ctrl Shift V",
                "源码模式", "Ctrl Shift S",
                "分屏编辑", "Ctrl Shift D",
                "深色 / 浅色", "Ctrl Shift L",
                "显示 / 隐藏侧边栏", "Ctrl B",
                "资源管理器", "Ctrl Shift E",
                "全文搜索", "Ctrl Shift F",
                "大纲", "Ctrl Shift O"));
            groups.Add(new ShortcutGroup("编辑",
                "查找（文本 / PDF）", "Ctrl F",
                "查找并替换（PDF 仅查找）", "Ctrl H",
                "撤销 / 重做", "Ctrl Z / Y",
                "缩进 / 反缩进", "Tab / Shift Tab",
                "下一个标签", "Ctrl Tab",
                "跳到第 N 个标签", "Ctrl 1…9"));
            Text = "键盘快捷键";
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            BackColor = CardColor;
            Padding = new Padding(0);
            Font = UiFonts.Body;
            int h = ComputeHeight();
            ClientSize = UiDpi.P(new Size(W, h));
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
                else if (e.KeyCode == Keys.Enter) { Close(); e.Handled = true; }
            };
            Palette.Changed += OnPaletteChanged;
        }

        private Color CardColor { get { Palette p = Palette.Current; return p.IsLight ? p.BgTop : Color.FromArgb(35, 42, 51); } }

        private int ComputeHeight()
        {
            int y = HeaderH + 8;
            foreach (ShortcutGroup group in groups)
            {
                y += GroupTitleStep + group.Rows.Count * RowStep + GroupGap;
            }
            return y - GroupGap + 8 + FooterH;
        }

        private void OnPaletteChanged(object sender, EventArgs e) { BackColor = CardColor; Invalidate(); }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            try
            {
                if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
                using (System.Drawing.Drawing2D.GraphicsPath p = UiDraw.Round(new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), UiDpi.Px(12)))
                    Region = new Region(p);
            }
            catch { }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current;
            Graphics g = UiDpi.BeginPaint(e.Graphics);
            g.Clear(CardColor);
            // Graphics is scaled by UiDpi, so all coordinates below stay in
            // 96-DPI logical units; Convert the physical ClientSize for layout.
            int w = UiDpi.Lp(Width), h = UiDpi.Lp(Height);
            UiDraw.StrokeRound(g, new Rectangle(0, 0, w, h), 12, p.BorderStrong);
            using (Font hf = new Font(UiFonts.Family, 11.25F, FontStyle.Bold))
                UiDraw.Text(g, "键盘快捷键", hf, p.Text, new Rectangle(Side, 15, w - Side * 2, 25), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            UiDraw.Text(g, "所有快捷键在预览与源码视图中均可使用。", UiFonts.Body, p.TextDim, new Rectangle(Side, 43, w - Side * 2, 20), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (Pen line = new Pen(p.Border)) g.DrawLine(line, 0, HeaderH - 1, w, HeaderH - 1);

            int y = HeaderH + 8;
            using (Font gf = new Font(UiFonts.Family, 8F, FontStyle.Bold))
            {
                foreach (ShortcutGroup group in groups)
                {
                    UiDraw.Text(g, group.Title, gf, p.TextDim, new Rectangle(Side, y, w - Side * 2, GroupTitleStep - 3), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    y += GroupTitleStep;
                    foreach (ShortcutRow row in group.Rows)
                    {
                        UiDraw.Text(g, row.Label, UiFonts.Body, p.TextMuted, new Rectangle(Side, y, w - Side * 2 - 150, RowStep), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                        DrawKeys(g, p, row.Keys, w - Side, y, RowStep);
                        y += RowStep;
                    }
                    y += GroupGap;
                }
            }

            int footerY = h - FooterH;
            using (Pen line = new Pen(p.Border)) g.DrawLine(line, 0, footerY, w, footerY);
            closeRect = new Rectangle(w - Side - 76, footerY + 10, 76, 28);
            UiDraw.FillRound(g, closeRect, 6, closeHover ? UiDraw.Mix(p.Accent, p.Text, 0.10f) : p.Accent);
            UiDraw.Text(g, "知道了", UiFonts.Body, p.AccentText, closeRect, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void DrawKeys(Graphics g, Palette p, string keys, int right, int y, int rowH)
        {
            string[] tokens = (keys ?? "").Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int x = right;
            for (int i = tokens.Length - 1; i >= 0; i--)
            {
                string token = tokens[i];
                int tw = UiDraw.TextSize(token, UiFonts.Tiny).Width;
                int kw = Math.Max(18, tw + 10);
                Rectangle r = new Rectangle(x - kw, y + (rowH - 18) / 2, kw, 18);
                Color bg = UiDraw.Mix(p.BgTop, p.Text, p.IsLight ? 0.04f : 0.06f);
                UiDraw.FillRound(g, r, 4, bg);
                UiDraw.StrokeRound(g, r, 4, p.BorderStrong);
                UiDraw.Text(g, token, UiFonts.Tiny, p.TextDim, new Rectangle(r.X, r.Y - 1, r.Width, r.Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                x = r.X - 3;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool h = closeRect.Contains(UiDpi.Lp(e.Location));
            if (h != closeHover) { closeHover = h; Cursor = h ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); closeHover = false; Cursor = Cursors.Default; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && closeRect.Contains(UiDpi.Lp(e.Location))) Close();
        }
        protected override void Dispose(bool disposing) { if (disposing) Palette.Changed -= OnPaletteChanged; base.Dispose(disposing); }
    }
}
