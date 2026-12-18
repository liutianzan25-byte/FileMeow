using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    /// <summary>Native GDI+ Markdown reader built on RichTextBox. No HTML, no WebView, no browser process.</summary>
    public sealed class MarkdownPreview : DpiUserControl
    {
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private const int WM_SETREDRAW = 0x000B;
        private sealed class LinkRange
        {
            public int Start, Length; public string Url;
        }

        private readonly RichTextBox box = new RichTextBox();
        private readonly List<LinkRange> links = new List<LinkRange>();
        private readonly Dictionary<string, Font> fontCache = new Dictionary<string, Font>();
        private string markdown = "";
        private AppSettings settings = new AppSettings();
        public TabItem Tab;
        public MainForm Host;
        private int topCharBeforeRender;
        private bool hasTopChar;
        private bool rendering;
        private int lastRenderedWidth = -1;

        public MarkdownPreview()
        {
            BackColor = Palette.Current.Bg;
            box.Dock = DockStyle.Fill;
            box.BorderStyle = BorderStyle.None;
            box.ReadOnly = true;
            box.DetectUrls = false;
            box.WordWrap = true;
            box.ScrollBars = RichTextBoxScrollBars.Vertical;
            box.BackColor = Palette.Current.Bg;
            box.ForeColor = Palette.Current.Text;
            box.HideSelection = false;
            box.ShortcutsEnabled = true;
            box.Margin = new Padding(0);
            box.TabStop = true;
            box.MouseClick += BoxMouseClick;
            box.MouseMove += BoxMouseMove;
            box.VScroll += delegate { hasTopChar = false; };
            // RichEdit discards character fonts if its handle is created before the control is
            // parented/shown and then recreated. Re-render once the real handle exists.
            box.HandleCreated += delegate { if (!rendering && markdown.Length > 0 && settings != null) Render(markdown, settings, false); };
            Controls.Add(box);
            Padding = new Padding(34, 24, 26, 26);
            VisibleChanged += delegate
            {
                if (!Visible || markdown.Length == 0) return;
                // Do not rebuild the RichEdit document merely because its tab became
                // visible again. The old implementation re-rendered the entire file
                // on every tab switch (~800 ms on a 13 KB Markdown at 200% DPI) and
                // the append-caret could move the reading position. Only rebuild
                // when the available width actually changed; otherwise keep the
                // user's current scroll position.
                if (box.ClientSize.Width != lastRenderedWidth) Render(markdown, settings, false);
                else box.Invalidate();
            };
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e)
        {
            box.BackColor = Palette.Current.Bg;
            box.ForeColor = Palette.Current.Text;
            BackColor = Palette.Current.Bg;
            Render(markdown, settings, false);
        }

        public void SetContent(string md, AppSettings s, bool keepScroll)
        {
            markdown = md ?? "";
            settings = s;
            Render(markdown, s, keepScroll);
        }

        public void RefreshTheme()
        {
            box.BackColor = Palette.Current.Bg;
            box.ForeColor = Palette.Current.Text;
            BackColor = Palette.Current.Bg;
            Render(markdown, settings, false);
        }

        private Font GetFont(float px, bool bold, bool italic, bool mono)
        {
            string key = (mono ? "m" : "s") + (bold ? "b" : "") + (italic ? "i" : "") + px.ToString("0.##");
            Font f;
            if (fontCache.TryGetValue(key, out f)) return f;
            FontStyle style = FontStyle.Regular;
            if (bold) style |= FontStyle.Bold;
            if (italic) style |= FontStyle.Italic;
            f = new Font(mono ? UiFonts.MonoFamily : UiFonts.Family, Math.Max(8f, px * 0.75f), style);
            fontCache[key] = f;
            return f;
        }

        private void Render(string md, AppSettings s, bool keepScroll)
        {
            if (rendering) return;
            rendering = true;
            // RichEdit invalidates/re-lays out on every Style selection change. With
            // a 200% DPI font a whole document can issue thousands of native edits,
            // which made opening or switching to a Markdown tab visibly stall (and
            // let the interim append caret scroll the view toward the end). Keep the
            // control redraw-suppressed for the whole rebuild; rendering resumes once
            // at the final scroll position.
            IntPtr hwnd = box.Handle;
            SendMessage(hwnd, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try { RenderCore(md, s, keepScroll); }
            finally
            {
                rendering = false;
                SendMessage(hwnd, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
                if (!keepScroll)
                {
                    // Force the opening position to the first line after redraw is
                    // enabled as well; ScrollToCaret alone can leave the interim
                    // append position if the control was still being laid out.
                    try
                    {
                        box.Select(0, 0);
                        box.ScrollToCaret();
                        SendMessage(hwnd, 0x0115, new IntPtr(6), IntPtr.Zero); // WM_VSCROLL / SB_TOP
                    }
                    catch { }
                }
                box.Invalidate();
            }
        }

        private void RenderCore(string md, AppSettings s, bool keepScroll)
        {
            Palette p = Palette.Current;
            if (keepScroll && !hasTopChar)
            {
                try { topCharBeforeRender = box.GetCharIndexFromPosition(new Point(UiDpi.Px(8), UiDpi.Px(8))); hasTopChar = true; } catch { }
            }
            List<LinkRange> newLinks = new List<LinkRange>();
            box.SuspendLayout();
            IntPtr forced = box.Handle;
            box.ReadOnly = false;
            box.SelectAll();
            box.SelectionFont = GetFont(s.FontSize, false, false, false);
            box.SelectionColor = p.Text;
            box.SelectionBackColor = p.Bg;
            box.SelectionIndent = 0; box.SelectionRightIndent = 0; box.SelectionHangingIndent = 0;
            box.SelectionBullet = false;
            box.SelectedText = "";
            box.SelectionFont = GetFont(s.FontSize, false, false, false);
            box.SelectionColor = p.Text;
            box.SelectionBackColor = p.Bg;
            box.SelectionTabs = new int[] { UiDpi.Px(180), UiDpi.Px(360), UiDpi.Px(540), UiDpi.Px(720), UiDpi.Px(900), UiDpi.Px(1080), UiDpi.Px(1260), UiDpi.Px(1440) };
            float bodyPx = s.FontSize;

            List<MdBlock> blocks = MarkdownParser.Parse(md);
            if (blocks.Count == 0)
            {
                Append("这里还没有内容。切换到「源码」开始写 Markdown。", GetFont(bodyPx, false, true, false), p.TextMuted);
                box.SelectionStart = 0;
                box.SelectionLength = 0;
                box.ReadOnly = true;
                box.ResumeLayout();
                hasTopChar = false;
                lastRenderedWidth = box.ClientSize.Width;
                return;
            }
            for (int bi = 0; bi < blocks.Count; bi++)
            {
                MdBlock b = blocks[bi];
                if (b.Type == MdBlockType.Heading)
                {
                    float size = b.Level == 1 ? 24f : (b.Level == 2 ? 19f : (b.Level == 3 ? 16f : 13.5f));
                    if (bi > 0) Append("\n", GetFont(8, false, false, false), p.Text);
                    AppendInline(PreprocessHeadingText(b.Text), GetFont(size, true, false, false), b.Level <= 2 ? p.Text : p.Text, size, true, false, newLinks, b.Level <= 2 ? p.Accent : p.TextMuted, false);
                    Append("\n", GetFont(bodyPx, false, false, false), p.Text);
                    if (b.Level <= 2) AppendLine(p.Border, Math.Max(24, UiDpi.Lp(box.ClientSize.Width) - 120));
                }
                else if (b.Type == MdBlockType.Paragraph)
                {
                    AppendInline(b.Text, GetFont(bodyPx, false, false, false), p.Text, bodyPx, false, false, newLinks, p.TextMuted, false);
                    Append("\n\n", GetFont(6, false, false, false), p.Text);
                }
                else if (b.Type == MdBlockType.List)
                {
                    for (int k = 0; k < b.Lines.Count; k++)
                    {
                        string item = b.Lines[k];
                        string prefix = b.Ordered ? (b.ListStart + k) + ".  " : "•  ";
                        if (item.StartsWith("[ ] ")) { prefix = "☐  "; item = item.Substring(4); }
                        else if (item.StartsWith("[x] ") || item.StartsWith("[X] ")) { prefix = "☑  "; item = item.Substring(4); }
                        Append(prefix, GetFont(bodyPx, false, false, false), b.HasTask ? p.Accent : p.Accent);
                        AppendInline(item, GetFont(bodyPx, false, false, false), p.Text, bodyPx, false, false, newLinks, p.TextMuted, false);
                        Append("\n", GetFont(bodyPx, false, false, false), p.Text);
                    }
                    Append("\n", GetFont(6, false, false, false), p.Text);
                }
                else if (b.Type == MdBlockType.Code)
                {
                    Append("\n", GetFont(5, false, false, false), p.Text);
                    string lang = (b.Text ?? "").Trim();
                    if (lang.Length > 0)
                    {
                        Append("  " + lang + "\n", GetFont(8f, true, false, true), p.CodeKeyword);
                    }
                    for (int k = 0; k < b.Lines.Count; k++)
                    {
                        Append("│ ", GetFont(bodyPx, false, false, true), p.Accent);
                        Append(b.Lines[k], GetFont(Math.Max(11f, bodyPx - 1f), false, false, true), p.CodeString);
                        Append("\n", GetFont(bodyPx - 1f, false, false, true), p.Text);
                    }
                    Append("\n", GetFont(7, false, false, false), p.Text);
                }
                else if (b.Type == MdBlockType.Quote)
                {
                    for (int k = 0; k < b.Lines.Count; k++)
                    {
                        System.Text.RegularExpressions.Match callout = System.Text.RegularExpressions.Regex.Match(b.Lines[k], @"^\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        if (k == 0 && callout.Success)
                        {
                            string typ = callout.Groups[1].Value.ToUpperInvariant();
                            string label = typ == "WARNING" || typ == "CAUTION" ? "注意" : (typ == "IMPORTANT" ? "重要" : "提示");
                            Append(" " + label + " \n", GetFont(8.5f, true, false, false), p.Accent);
                            continue;
                        }
                        Append("▎ ", GetFont(bodyPx + 2, true, false, false), p.Accent);
                        AppendInline(b.Lines[k], GetFont(bodyPx, false, true, false), p.TextMuted, bodyPx, false, true, newLinks, p.TextMuted, false);
                        Append("\n", GetFont(bodyPx, false, false, false), p.Text);
                    }
                    Append("\n", GetFont(6, false, false, false), p.Text);
                }
                else if (b.Type == MdBlockType.Table)
                {
                    int cols = 0; foreach (List<string> r in b.Rows) if (r.Count > cols) cols = r.Count;
                    if (cols > 0)
                    {
                        for (int ri = 0; ri < b.Rows.Count; ri++)
                        {
                            List<string> row = b.Rows[ri];
                            for (int ci = 0; ci < cols; ci++)
                            {
                                AppendInline(ci < row.Count ? row[ci] : "", GetFont(bodyPx, ri == 0, false, false), ri == 0 ? p.Accent : p.Text, bodyPx, ri == 0, false, newLinks, p.TextMuted, false);
                                if (ci < cols - 1) Append("\t", GetFont(bodyPx, false, false, false), p.Text);
                            }
                            Append("\n", GetFont(bodyPx, false, false, false), p.Text);
                            if (ri == 0) AppendLine(p.AccentSoft, Math.Min(760, Math.Max(180, UiDpi.Lp(box.ClientSize.Width) - 120)));
                        }
                        Append("\n", GetFont(6, false, false, false), p.Text);
                    }
                }
                else if (b.Type == MdBlockType.Rule)
                {
                    AppendLine(p.BorderStrong, Math.Max(200, UiDpi.Lp(box.ClientSize.Width) - 120));
                    Append("\n", GetFont(8, false, false, false), p.Text);
                }
            }
            box.SelectionStart = 0;
            box.SelectionLength = 0;
            box.SelectionFont = GetFont(bodyPx, false, false, false);
            box.SelectionColor = p.Text;
            box.SelectionBackColor = p.Bg;
            box.ReadOnly = true;
            links.Clear(); links.AddRange(newLinks);
            if (keepScroll && hasTopChar)
            {
                try { topCharBeforeRender = Math.Min(topCharBeforeRender, Math.Max(0, box.TextLength - 1)); box.Select(topCharBeforeRender, 0); box.ScrollToCaret(); box.Select(0, 0); }
                catch { }
            }
            else { box.Select(0, 0); try { box.ScrollToCaret(); } catch { } }
            box.ResumeLayout();
            box.Invalidate();
            lastRenderedWidth = box.ClientSize.Width;
        }

        private static string PreprocessHeadingText(string text) { return text ?? ""; }

        private void AppendLine(Color color, int width)
        {
            // A faint horizontal rule built from box-drawing characters, sized to the reading column.
            int count = Math.Max(8, Math.Min(110, (int)(width / 9.2)));
            Append(new string('─', count), GetFont(6.5f, false, false, false), color);
            Append("\n", GetFont(4, false, false, false), color);
        }

        private void Append(string text, Font font, Color color)
        {
            AppendStyled(text, font, color, Palette.Current.Bg);
        }

        /// <summary>Append text, then style the inserted range. Styling after insertion is reliable
        /// across all RichEdit versions (insertion-point font changes can be dropped).</summary>
        private void AppendStyled(string text, Font font, Color color, Color backColor)
        {
            if (string.IsNullOrEmpty(text)) return;
            int start = box.TextLength;
            box.Select(start, 0);
            box.AppendText(text);
            int end = box.TextLength;
            if (end > start)
            {
                box.Select(start, end - start);
                box.SelectionBackColor = backColor;
                box.SelectionColor = color;
                box.SelectionFont = font;
            }
            box.Select(box.TextLength, 0);
        }

        private void AppendInline(string text, Font font, Color color, float bodyPx, bool bold, bool italic, List<LinkRange> outLinks, Color linkColor, bool inLink)
        {
            if (string.IsNullOrEmpty(text)) { return; }
            int i = 0; bool b = bold, it = italic, strike = false;
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < text.Length) { Append(text[i + 1].ToString(), CurrentInlineFont(bodyPx, b, it, strike, false), color); i += 2; continue; }
                if (c == '<')
                {
                    int gt = text.IndexOf('>', i + 1);
                    if (gt > i)
                    {
                        string tag = text.Substring(i + 1, gt - i - 1).Trim().ToLowerInvariant();
                        if (tag == "kbd")
                        {
                            int end = text.IndexOf("</kbd>", gt + 1, StringComparison.OrdinalIgnoreCase);
                            if (end > gt)
                            {
                                string key = text.Substring(gt + 1, end - gt - 1);
                                AppendStyled(key, GetFont(Math.Max(10f, bodyPx - 1f), false, false, true), Palette.Current.Text, UiMix(Palette.Current.Bg, Palette.Current.BgHover, 0.85f));
                                i = end + 6; continue;
                            }
                        }
                        else if (tag == "br") { Append("\n", CurrentInlineFont(bodyPx, b, it, strike, false), color); i = gt + 1; continue; }
                        else if (System.Text.RegularExpressions.Regex.IsMatch(tag, @"^/?[a-z][a-z0-9]*(?:\s+[^<>]*)?/?$"))
                        {
                            // Ignore harmless inline HTML tags; the native preview renders their text content.
                            i = gt + 1; continue;
                        }
                    }
                }
                if (c == '`')
                {
                    int end = text.IndexOf('`', i + 1);
                    if (end > i)
                    {
                        string code = text.Substring(i + 1, end - i - 1);
                        Font cf = CurrentInlineFont(bodyPx, false, false, false, true);
                        AppendStyled(code, cf, Palette.Current.CodeString, UiMix(Palette.Current.Bg, Palette.Current.BgHover, 0.7f));
                        i = end + 1; continue;
                    }
                }
                if (c == '!' && i + 1 < text.Length && text[i + 1] == '[')
                {
                    int close = text.IndexOf(']', i + 2);
                    if (close > 0 && close + 1 < text.Length && text[close + 1] == '(')
                    {
                        int pclose = text.IndexOf(')', close + 2);
                        if (pclose > 0)
                        {
                            string alt = text.Substring(i + 2, close - i - 2);
                            Append("[图片" + (alt.Length > 0 ? "：" + alt : "") + "]", CurrentInlineFont(bodyPx, false, true, false, false), linkColor);
                            i = pclose + 1; continue;
                        }
                    }
                }
                if (c == '[')
                {
                    int close = text.IndexOf(']', i + 1);
                    if (close > 0 && close + 1 < text.Length && text[close + 1] == '(')
                    {
                        int pclose = text.IndexOf(')', close + 2);
                        if (pclose > 0)
                        {
                            string label = text.Substring(i + 1, close - i - 1);
                            string url = text.Substring(close + 2, pclose - close - 2).Trim();
                            int start = box.TextLength;
                            AppendInline(label, CurrentInlineFont(bodyPx, b, it, strike, false), linkColor, bodyPx, b, it, outLinks, linkColor, true);
                            LinkRange lr = new LinkRange(); lr.Start = start; lr.Length = box.TextLength - start; lr.Url = url;
                            if (lr.Length > 0) outLinks.Add(lr);
                            i = pclose + 1; continue;
                        }
                    }
                }
                if (i + 1 < text.Length && ((c == '*' && text[i + 1] == '*') || (c == '_' && text[i + 1] == '_')))
                { b = !b; i += 2; continue; }
                if (i + 1 < text.Length && c == '~' && text[i + 1] == '~') { strike = !strike; i += 2; continue; }
                if (c == '*' || c == '_') { it = !it; i++; continue; }
                if (c == '\n') { Append("\n", CurrentInlineFont(bodyPx, b, it, strike, false), color); i++; continue; }
                // Emit a run until the next interesting character.
                int j = i + 1;
                while (j < text.Length)
                {
                    char x = text[j];
                    if (x == '\\' || x == '`' || x == '[' || x == '!' || x == '*' || x == '_' || x == '~' || x == '\n' || x == '<') break;
                    j++;
                }
                Append(text.Substring(i, j - i), CurrentInlineFont(bodyPx, b, it, strike, false), color);
                i = j;
            }
        }

        private Font CurrentInlineFont(float px, bool bold, bool italic, bool strike, bool mono)
        {
            Font f = GetFont(px, bold, italic, mono);
            if (!strike) return f;
            // Strikeout is uncommon; create a tiny derived font only for that run.
            return new Font(f, f.Style | FontStyle.Strikeout);
        }

        private static Color UiMix(Color a, Color b, float amount)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));
        }

        private LinkRange LinkAt(int index)
        {
            foreach (LinkRange l in links) if (index >= l.Start && index < l.Start + l.Length) return l;
            return null;
        }

        private void BoxMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int idx = box.GetCharIndexFromPosition(e.Location);
            LinkRange l = LinkAt(idx);
            if (l == null) return;
            if (Host != null) Host.OpenMarkdownLink(Tab, l.Url);
        }

        private void BoxMouseMove(object sender, MouseEventArgs e)
        {
            int idx = box.GetCharIndexFromPosition(e.Location);
            box.Cursor = LinkAt(idx) != null ? Cursors.Hand : Cursors.IBeam;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Palette.Changed -= PaletteChanged;
            base.Dispose(disposing);
        }
    }
}
