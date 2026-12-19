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
        public Color Bg, BgTop, BgPanel, BgElev, BgInput, BgHover, BgSell, BgActive, BgRaised, BgOverlay;
        public Color Border, BorderStrong, Text, TextMuted, TextDim, Accent, AccentSoft, AccentText, Danger;
        public Color Blue, Magenta, Violet, Orange, TextFaint, LineSoft;
        public Color EditorBg, EditorGutter, EditorLineHover, EditorCaret, EditorSel;
        public Color CodeComment, CodeKeyword, CodeString, CodeNumber, CodeType, CodeFunction, CodeOperator, CodeTag, CodeAttr, CodePreprocessor;
        public Color Card, Shadow, Green, Amber;
        public bool IsDark { get { return Bg.R < 100; } }
        public bool IsLight { get { return !IsDark; } }

        public static Palette Current = Dark();
        public static event EventHandler Changed;

        public static Palette Dark()
        {
            // These values mirror the original 1.1.2 CSS variables one-for-one.
            // Most translucent --hover/--active/--sel layers are precomposited
            // against --bg because WinForms child controls need opaque colours.
            Palette p = new Palette();
            p.Bg = Color.FromArgb(16, 19, 23);              // --bg #101317
            p.BgTop = Color.FromArgb(22, 26, 31);           // --surface #161a1f
            p.BgPanel = Color.FromArgb(22, 26, 31);         // --surface
            p.BgElev = Color.FromArgb(27, 32, 39);          // --surface-2 #1b2027
            p.BgRaised = Color.FromArgb(33, 39, 48);        // --raised #212730
            p.BgOverlay = Color.FromArgb(35, 42, 51);       // --overlay #232a33
            p.BgInput = Color.FromArgb(11, 13, 16);         // --bg-deep #0b0d10
            p.BgHover = Color.FromArgb(27, 30, 33);         // --hover on --bg
            p.BgSell = Color.FromArgb(22, 51, 50);          // --sel on --bg
            p.BgActive = Color.FromArgb(34, 37, 40);        // --active on --bg
            p.Border = Color.FromArgb(42, 49, 58);          // --line #2a313a
            p.BorderStrong = Color.FromArgb(57, 66, 78);    // --line-hard #39424e
            p.LineSoft = Color.FromArgb(34, 40, 49);        // --line-soft #222831
            p.Text = Color.FromArgb(232, 236, 242);         // --txt #e8ecf2
            p.TextMuted = Color.FromArgb(167, 177, 191);    // --txt-2 #a7b1bf
            p.TextDim = Color.FromArgb(109, 119, 132);      // --txt-3 #6d7784
            p.TextFaint = Color.FromArgb(77, 85, 97);       // --txt-4 #4d5561
            p.Accent = Color.FromArgb(56, 217, 192);        // --accent #38d9c0
            p.AccentSoft = Color.FromArgb(31, 141, 126);    // --accent-dim #1f8d7e
            p.AccentText = Color.FromArgb(6, 35, 31);       // --accent-ink #06231f
            p.Danger = Color.FromArgb(242, 104, 95);        // --red #f2685f
            p.Blue = Color.FromArgb(110, 168, 254);
            p.Amber = Color.FromArgb(240, 180, 41);
            p.Magenta = Color.FromArgb(232, 121, 166);
            p.Green = Color.FromArgb(87, 217, 138);
            p.Violet = Color.FromArgb(169, 139, 245);
            p.Orange = Color.FromArgb(242, 136, 75);
            p.EditorBg = p.Bg;
            p.EditorGutter = p.BgTop;
            p.EditorLineHover = Color.FromArgb(24, 28, 33);
            p.EditorCaret = p.Accent;
            p.EditorSel = Color.FromArgb(35, 49, 69);       // --sel on editor bg
            p.CodeComment = p.TextFaint;
            p.CodeKeyword = p.Magenta;
            p.CodeString = p.Green;
            p.CodeNumber = p.Orange;
            p.CodeType = p.Blue;
            p.CodeFunction = p.Blue;
            p.CodeOperator = p.Accent;
            p.CodeTag = p.Magenta;
            p.CodeAttr = p.Amber;
            p.CodePreprocessor = p.Violet;
            p.Card = p.BgTop;
            p.Shadow = Color.FromArgb(4, 7, 11);
            return p;
        }

        public static Palette Light()
        {
            // html[data-theme="light"] from the original app.css.
            Palette p = new Palette();
            p.Bg = Color.FromArgb(244, 246, 248);           // --bg #f4f6f8
            p.BgTop = Color.FromArgb(255, 255, 255);        // --surface #ffffff
            p.BgPanel = Color.FromArgb(255, 255, 255);
            p.BgElev = Color.FromArgb(247, 249, 251);       // --surface-2 #f7f9fb
            p.BgRaised = Color.FromArgb(238, 242, 246);     // --raised #eef2f6
            p.BgOverlay = Color.FromArgb(255, 255, 255);    // --overlay #ffffff
            p.BgInput = Color.FromArgb(232, 236, 241);      // --bg-deep #e8ecf1
            p.BgHover = Color.FromArgb(234, 236, 239);      // --hover on --bg
            p.BgSell = Color.FromArgb(214, 234, 233);       // --sel on --bg
            p.BgActive = Color.FromArgb(225, 228, 231);     // --active on --bg
            p.Border = Color.FromArgb(219, 226, 234);       // --line
            p.BorderStrong = Color.FromArgb(195, 204, 215); // --line-hard
            p.LineSoft = Color.FromArgb(230, 235, 241);     // --line-soft
            p.Text = Color.FromArgb(22, 32, 43);            // --txt
            p.TextMuted = Color.FromArgb(77, 91, 107);      // --txt-2
            p.TextDim = Color.FromArgb(123, 135, 148);      // --txt-3
            p.TextFaint = Color.FromArgb(164, 174, 185);    // --txt-4
            p.Accent = Color.FromArgb(14, 156, 136);        // --accent
            p.AccentSoft = Color.FromArgb(11, 122, 107);    // --accent-dim
            p.AccentText = Color.FromArgb(255, 255, 255);   // --accent-ink
            p.Danger = Color.FromArgb(214, 69, 69);         // --red
            p.Blue = Color.FromArgb(37, 99, 235);
            p.Amber = Color.FromArgb(180, 116, 10);
            p.Magenta = Color.FromArgb(194, 68, 122);
            p.Green = Color.FromArgb(31, 157, 85);
            p.Violet = Color.FromArgb(124, 92, 214);
            p.Orange = Color.FromArgb(209, 102, 42);
            p.EditorBg = p.Bg;
            p.EditorGutter = p.BgTop;
            p.EditorLineHover = Color.FromArgb(234, 237, 240);
            p.EditorCaret = p.Accent;
            p.EditorSel = Color.FromArgb(203, 217, 245);    // editor selection on light bg
            p.CodeComment = p.TextDim;
            p.CodeKeyword = p.Magenta;
            p.CodeString = p.Green;
            p.CodeNumber = p.Orange;
            p.CodeType = p.Blue;
            p.CodeFunction = p.Blue;
            p.CodeOperator = p.Accent;
            p.CodeTag = p.Magenta;
            p.CodeAttr = p.Amber;
            p.CodePreprocessor = p.Violet;
            p.Card = p.BgTop;
            p.Shadow = Color.FromArgb(200, 207, 217);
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
        public static readonly Font BodyItalic = new Font(Family, 9F, FontStyle.Italic);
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
