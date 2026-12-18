using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace FileMeow.Native
{
    public sealed class Palette
    {
        public Color Bg, BgTop, BgPanel, BgElev, BgInput, BgHover, BgSell, BgActive;
        public Color Border, BorderStrong, Text, TextMuted, TextDim, Accent, AccentSoft, AccentText, Danger;
        public Color EditorBg, EditorGutter, EditorLineHover, EditorCaret, EditorSel;
        public Color CodeComment, CodeKeyword, CodeString, CodeNumber, CodeType, CodeFunction, CodeOperator, CodeTag, CodeAttr, CodePreprocessor;
        public Color Card, Shadow, Green, Amber;
        public bool IsDark { get { return Bg.R < 100; } }
        public bool IsLight { get { return !IsDark; } }

        public static Palette Current = Dark();
        public static event EventHandler Changed;

        public static Palette Dark()
        {
            Palette p = new Palette();
            p.Bg = Color.FromArgb(12, 15, 20);
            p.BgTop = Color.FromArgb(13, 17, 23);
            p.BgPanel = Color.FromArgb(15, 19, 26);
            p.BgElev = Color.FromArgb(19, 25, 33);
            p.BgInput = Color.FromArgb(17, 22, 29);
            p.BgHover = Color.FromArgb(27, 36, 47);
            p.BgSell = Color.FromArgb(22, 53, 53);
            p.BgActive = Color.FromArgb(24, 48, 48);
            p.Border = Color.FromArgb(35, 44, 56);
            p.BorderStrong = Color.FromArgb(52, 66, 82);
            p.Text = Color.FromArgb(229, 235, 243);
            p.TextMuted = Color.FromArgb(151, 164, 181);
            p.TextDim = Color.FromArgb(104, 119, 137);
            p.Accent = Color.FromArgb(42, 205, 180);
            p.AccentSoft = Color.FromArgb(34, 103, 94);
            p.AccentText = Color.FromArgb(7, 24, 22);
            p.Danger = Color.FromArgb(243, 101, 101);
            p.EditorBg = Color.FromArgb(12, 15, 20);
            p.EditorGutter = Color.FromArgb(13, 17, 23);
            p.EditorLineHover = Color.FromArgb(18, 25, 33);
            p.EditorCaret = Color.FromArgb(230, 240, 240);
            p.EditorSel = Color.FromArgb(37, 83, 80);
            p.CodeComment = Color.FromArgb(112, 133, 151);
            p.CodeKeyword = Color.FromArgb(194, 155, 244);
            p.CodeString = Color.FromArgb(158, 211, 145);
            p.CodeNumber = Color.FromArgb(240, 171, 111);
            p.CodeType = Color.FromArgb(112, 200, 226);
            p.CodeFunction = Color.FromArgb(223, 207, 130);
            p.CodeOperator = Color.FromArgb(204, 214, 226);
            p.CodeTag = Color.FromArgb(241, 131, 114);
            p.CodeAttr = Color.FromArgb(223, 207, 130);
            p.CodePreprocessor = Color.FromArgb(193, 137, 224);
            p.Card = Color.FromArgb(18, 24, 32);
            p.Shadow = Color.FromArgb(4, 7, 11);
            p.Green = Color.FromArgb(62, 205, 135);
            p.Amber = Color.FromArgb(240, 184, 72);
            return p;
        }

        public static Palette Light()
        {
            Palette p = new Palette();
            p.Bg = Color.FromArgb(245, 247, 250);
            p.BgTop = Color.FromArgb(251, 252, 253);
            p.BgPanel = Color.FromArgb(250, 251, 253);
            p.BgElev = Color.FromArgb(255, 255, 255);
            p.BgInput = Color.FromArgb(242, 245, 248);
            p.BgHover = Color.FromArgb(233, 239, 244);
            p.BgSell = Color.FromArgb(220, 244, 239);
            p.BgActive = Color.FromArgb(224, 245, 240);
            p.Border = Color.FromArgb(220, 227, 235);
            p.BorderStrong = Color.FromArgb(196, 207, 219);
            p.Text = Color.FromArgb(28, 39, 52);
            p.TextMuted = Color.FromArgb(87, 103, 121);
            p.TextDim = Color.FromArgb(132, 147, 164);
            p.Accent = Color.FromArgb(10, 153, 134);
            p.AccentSoft = Color.FromArgb(96, 190, 178);
            p.AccentText = Color.FromArgb(255, 255, 255);
            p.Danger = Color.FromArgb(218, 66, 74);
            p.EditorBg = Color.FromArgb(252, 253, 254);
            p.EditorGutter = Color.FromArgb(247, 249, 251);
            p.EditorLineHover = Color.FromArgb(238, 243, 247);
            p.EditorCaret = Color.FromArgb(28, 39, 52);
            p.EditorSel = Color.FromArgb(190, 228, 222);
            p.CodeComment = Color.FromArgb(105, 125, 143);
            p.CodeKeyword = Color.FromArgb(132, 70, 176);
            p.CodeString = Color.FromArgb(46, 126, 83);
            p.CodeNumber = Color.FromArgb(190, 103, 38);
            p.CodeType = Color.FromArgb(28, 113, 143);
            p.CodeFunction = Color.FromArgb(137, 103, 22);
            p.CodeOperator = Color.FromArgb(64, 79, 96);
            p.CodeTag = Color.FromArgb(180, 64, 65);
            p.CodeAttr = Color.FromArgb(137, 103, 22);
            p.CodePreprocessor = Color.FromArgb(132, 70, 176);
            p.Card = Color.FromArgb(255, 255, 255);
            p.Shadow = Color.FromArgb(200, 207, 217);
            p.Green = Color.FromArgb(22, 156, 99);
            p.Amber = Color.FromArgb(186, 126, 20);
            return p;
        }

        public static void SetTheme(string theme)
        {
            Current = string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase) ? Light() : Dark();
            if (Changed != null) Changed(null, EventArgs.Empty);
        }
    }

    public static class UiFonts
    {
        private static string PickFamily(string[] candidates)
        {
            try
            {
                using (InstalledFontCollection installed = new InstalledFontCollection())
                {
                    List<string> available = new List<string>();
                    foreach (FontFamily family in installed.Families) available.Add(family.Name);
                    foreach (string candidate in candidates)
                        if (available.Exists(delegate(string n) { return string.Equals(n, candidate, StringComparison.OrdinalIgnoreCase); }))
                            return candidate;
                }
            }
            catch { }
            return candidates[candidates.Length - 1];
        }

        // Match the original 1.1.2 CSS stack: Segoe UI Variable for Latin, with
        // GDI font linking supplying the Windows CJK face. Older systems fall
        // back to Segoe UI / Microsoft YaHei UI; Noto Sans SC is the last resort.
        public static readonly string Family = PickFamily(new string[] { "Segoe UI Variable Text", "Segoe UI", "Microsoft YaHei UI", "Noto Sans SC" });
        public static readonly string MonoFamily = PickFamily(new string[] { "Cascadia Code", "Cascadia Mono", "Consolas" });
        public static readonly string IconFamily = PickFamily(new string[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" });

        public static Font Ui(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font(Family, size, style);
        }

        public static Font MonoFont(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font(MonoFamily, size, style);
        }

        public static readonly Font Body = new Font(Family, 9F);
        public static readonly Font Small = new Font(Family, 8F);
        public static readonly Font Tiny = new Font(Family, 7.5F);
        public static readonly Font Bold = new Font(Family, 9F, FontStyle.Bold);
        public static readonly Font Title = new Font(Family, 10.5F, FontStyle.Bold);
        public static readonly Font Hero = new Font(Family, 25F, FontStyle.Bold);
        public static readonly Font Section = new Font(Family, 14F, FontStyle.Bold);
        public static readonly Font Icon = new Font(IconFamily, 11F);
        public static readonly Font IconSmall = new Font(IconFamily, 9F);
        public static readonly Font IconLarge = new Font(IconFamily, 16F);
        public static readonly Font Mono = new Font(MonoFamily, 10F);
        public static readonly Font MonoSmall = new Font(MonoFamily, 8.5F);
    }

    public static class UiDraw
    {
        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            if (radius <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Rectangle r, int radius, Color color)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (GraphicsPath p = Round(r, radius)) using (SolidBrush b = new SolidBrush(color)) g.FillPath(b, p);
        }

        public static void StrokeRound(Graphics g, Rectangle r, int radius, Color color, float width = 1f)
        {
            if (r.Width <= 1 || r.Height <= 1) return;
            Rectangle rr = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            using (GraphicsPath p = Round(rr, radius)) using (Pen pen = new Pen(color, width)) g.DrawPath(pen, p);
        }

        public static void Text(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding)
        {
            if (string.IsNullOrEmpty(text) || r.Width <= 0 || r.Height <= 0) return;
            float sx = g.Transform.Elements[0];
            Rectangle rr = Math.Abs(sx - 1f) < 0.001f ? r : new Rectangle((int)Math.Round(r.X * sx), (int)Math.Round(r.Y * sx), (int)Math.Round(r.Width * sx), (int)Math.Round(r.Height * sx));
            System.Drawing.Drawing2D.GraphicsState state = g.Save();
            try
            {
                g.ResetTransform();
                TextRenderer.DrawText(g, text, font, rr, color, flags | TextFormatFlags.NoPrefix);
            }
            finally { g.Restore(state); }
        }

        public static Size TextSize(string text, Font font)
        {
            return MeasureText(text, font, new Size(10000, 10000), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        public static Size MeasureText(string text, Font font, Size proposedLogicalSize, TextFormatFlags flags)
        {
            if (font == null) font = UiFonts.Body;
            Size proposed = new Size(UiDpi.Px(proposedLogicalSize.Width), UiDpi.Px(proposedLogicalSize.Height));
            Size physical = TextRenderer.MeasureText(text ?? "", font, proposed, flags | TextFormatFlags.NoPrefix);
            return new Size(UiDpi.Lp(physical.Width), UiDpi.Lp(physical.Height));
        }

        public static Color Mix(Color a, Color b, float amount)
        {
            amount = Math.Max(0, Math.Min(1, amount));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * amount), (int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));
        }

        public static Color Alpha(Color c, int a) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }

        public static void Icon(Graphics g, string glyph, Font font, Color color, Rectangle r, bool center = true)
        {
            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
            if (center) flags |= TextFormatFlags.HorizontalCenter;
            else flags |= TextFormatFlags.Left;
            Text(g, glyph, font, color, r, flags & ~TextFormatFlags.NoPrefix);
        }

        /// <summary>Draw an Icon through a bitmap so GDI+ honours the paint transform.</summary>
        public static void IconImage(Graphics g, Icon icon, Rectangle logicalRect)
        {
            if (icon == null || g == null || logicalRect.Width <= 0 || logicalRect.Height <= 0) return;
            float sx = Math.Abs(g.Transform.Elements[0]);
            int pw = Math.Max(1, (int)Math.Round(logicalRect.Width * sx));
            int ph = Math.Max(1, (int)Math.Round(logicalRect.Height * sx));
            using (Bitmap bmp = new Bitmap(pw, ph))
            {
                using (Graphics ig = Graphics.FromImage(bmp)) ig.DrawIcon(icon, new Rectangle(0, 0, pw, ph));
                g.DrawImage(bmp, logicalRect);
            }
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KB";
            if (bytes < 1024L * 1024 * 1024) return (bytes / 1048576.0).ToString("0.##") + " MB";
            return (bytes / 1073741824.0).ToString("0.##") + " GB";
        }

        public static string ShortPath(string path, int maxChars)
        {
            if (string.IsNullOrEmpty(path)) return "";
            if (path.Length <= maxChars) return path;
            int half = (maxChars - 1) / 2;
            return path.Substring(0, half) + "…" + path.Substring(path.Length - half);
        }

        public static string TimeAgo(long atMs, long nowMs)
        {
            long diff = Math.Max(0, nowMs - atMs);
            if (diff < 60000) return "刚刚";
            if (diff < 3600000) return (diff / 60000) + " 分钟前";
            if (diff < 86400000L) return (diff / 3600000) + " 小时前";
            if (diff < 86400000L * 7) return (diff / 86400000L) + " 天前";
            DateTime local = DateTimeOffset.FromUnixTimeMilliseconds(atMs).LocalDateTime;
            return local.ToString("MM-dd HH:mm");
        }
    }
}
