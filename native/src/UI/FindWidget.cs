using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ScintillaNET;

namespace FileMeow.Native
{
    /// <summary>
    /// Scintilla counterpart of the original CodeMirror find/replace widget:
    /// a 402px floating panel at the source pane's top-right, match count,
    /// Aa/ab/.* toggles, arrow navigation, replace row and amber match marks.
    /// </summary>
    public sealed class FindWidget : DpiUserControl
    {
        private sealed class MatchRange { public int Start, End; }
        private readonly TextDocumentView owner;
        private readonly TextBox findInput = new TextBox();
        private readonly TextBox replaceInput = new TextBox();
        private readonly Timer debounce = new Timer();
        private readonly List<MatchRange> matches = new List<MatchRange>();
        private readonly List<KeyValuePair<string, Rectangle>> hits = new List<KeyValuePair<string, Rectangle>>();
        private Rectangle findRect, replaceRect, countRect, replaceOneRect, replaceAllRect;
        private int index;
        private string query = "", replacement = "", lastQuery = "";
        private bool caseSensitive, wholeWord, useRegex, invalid, suppress, replaceMode, updating, openState;
        private string hover = "";

        public bool IsFindOpen { get { return openState; } }
        public bool IsReplaceMode { get { return replaceMode; } }
        internal string Query { get { return query; } }
        internal int MatchCount { get { return matches.Count; } }
        internal int CurrentMatch { get { return matches.Count == 0 ? 0 : index + 1; } }
        internal bool HasInvalidRegex { get { return invalid; } }
        internal bool IsReplaceVisible { get { return replaceInput.Visible; } }

        public FindWidget(TextDocumentView textOwner)
        {
            owner = textOwner;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Current.BgTop;
            Visible = false;
            ConfigureInput(findInput, "查找");
            ConfigureInput(replaceInput, "替换");
            replaceInput.Visible = false;
            findInput.TextChanged += delegate
            {
                if (suppress) return;
                query = findInput.Text ?? "";
                RestartDebounce();
            };
            replaceInput.TextChanged += delegate { if (!suppress) replacement = replaceInput.Text ?? ""; };
            findInput.KeyDown += FindInputKeyDown;
            replaceInput.KeyDown += ReplaceInputKeyDown;
            debounce.Interval = 140;
            debounce.Tick += delegate { debounce.Stop(); CollectMatches(false); };
            Palette.Changed += OnPaletteChanged;
            ApplyPalette();
        }

        private void ConfigureInput(TextBox box, string placeholder)
        {
            box.BorderStyle = BorderStyle.None;
            box.AutoSize = false;
            box.Font = UiFonts.Body;
            box.Margin = new Padding(0);
            box.ShortcutsEnabled = true;
            box.TextChanged += delegate { };
            box.HandleCreated += delegate { try { NativeMethods.SendMessage(box.Handle, 0x1501, (IntPtr)1, placeholder); } catch { } };
            Controls.Add(box);
        }

        private void OnPaletteChanged(object sender, EventArgs e) { ApplyPalette(); Invalidate(); }
        private void ApplyPalette()
        {
            Palette p = Palette.Current;
            BackColor = p.BgTop;
            findInput.BackColor = p.BgInput; findInput.ForeColor = p.Text;
            replaceInput.BackColor = p.BgInput; replaceInput.ForeColor = p.Text;
            Scintilla editor = owner.Editor;
            if (editor != null)
            {
                try
                {
                    Indicator ind = editor.Indicators[0];
                    ind.Style = IndicatorStyle.FullBox;
                    ind.ForeColor = p.Amber;
                    ind.Alpha = 56;
                    ind.OutlineAlpha = 0;
                }
                catch { }
            }
        }

        private void RestartDebounce()
        {
            debounce.Stop();
            debounce.Start();
            // Immediate count feedback is clearer while the debounce coalesces
            // multi-key typing into the normal original-style 140 ms refresh.
            if (query.Length == 0) { debounce.Stop(); CollectMatches(false); }
        }

        public void Open(bool replace)
        {
            Scintilla editor = owner.Editor;
            bool wasOpen = Visible;
            if (!wasOpen && editor != null)
            {
                query = "";
                if (editor.SelectionEnd > editor.SelectionStart)
                {
                    string selected = editor.GetTextRange(editor.SelectionStart, Math.Min(240, editor.SelectionEnd - editor.SelectionStart));
                    if (selected.Length > 0 && selected.IndexOf('\n') < 0 && selected.IndexOf('\r') < 0) query = selected;
                }
                if (query.Length == 0) query = lastQuery ?? "";
            }
            replaceMode = replace;
            suppress = true;
            if (findInput.Text != query) findInput.Text = query;
            if (replaceInput.Text != replacement) replaceInput.Text = replacement;
            suppress = false;
            replaceInput.Visible = replaceMode;
            openState = true;
            Visible = true;
            AdjustHeight();
            owner.LayoutFindWidget();
            BringToFront();
            findInput.Focus();
            findInput.SelectAll();
            if (query.Length > 0) CollectMatches(false);
            else { matches.Clear(); index = 0; ClearMarks(); UpdateUi(); }
            Invalidate();
        }

        public void Close()
        {
            if (!openState) return;
            lastQuery = query ?? "";
            debounce.Stop();
            openState = false;
            Visible = false;
            replaceInput.Visible = false;
            ClearMarks();
            owner.OnFindClosed();
        }

        public void SetAreaVisible(bool areaVisible)
        {
            if (openState && areaVisible) Visible = true;
            else if (!areaVisible) Visible = false;
        }

        private void AdjustHeight()
        {
            int wanted = replaceMode ? 70 : 40;
            if (Height != wanted) Height = wanted;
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
            int rowW = w - 16, x = 8, y = 8;
            int countW = 58, togglesW = 73, btnW = 66;
            int inputW = Math.Max(24, rowW - countW - togglesW - btnW - 20);
            findRect = new Rectangle(x, y, inputW, 24);
            findInput.Bounds = UiDpi.P(new Rectangle(findRect.X + 8, findRect.Y + 3, Math.Max(8, findRect.Width - 16), 18));
            x += inputW + 4;
            countRect = new Rectangle(x, y, countW, 24);
            x += countW + 4;
            string[] toggleKeys = new string[] { "case", "word", "regex" };
            for (int i = 0; i < 3; i++)
            {
                Rectangle r = new Rectangle(x, y + 1, 23, 22);
                hits.Add(new KeyValuePair<string, Rectangle>("toggle:" + toggleKeys[i], r));
                x += 25;
            }
            x -= 2; // gap inside toggles is 2px, after group the row gap is 4px
            x += 4;
            string[] buttonKeys = new string[] { "prev", "next", "close" };
            for (int i = 0; i < 3; i++)
            {
                Rectangle r = new Rectangle(x, y + 1, 22, 22);
                hits.Add(new KeyValuePair<string, Rectangle>(buttonKeys[i], r));
                x += 26;
            }
            int ry = y + 24 + 5;
            int btn1 = Math.Max(44, UiDraw.TextSize("替换", UiFonts.Small).Width + 20);
            int btn2 = Math.Max(60, UiDraw.TextSize("全部替换", UiFonts.Small).Width + 20);
            int rx = w - 8;
            replaceAllRect = new Rectangle(rx - btn2, ry, btn2, 24); rx -= btn2 + 4;
            replaceOneRect = new Rectangle(rx - btn1, ry, btn1, 24); rx -= btn1 + 4;
            replaceRect = new Rectangle(8, ry, Math.Max(24, rx - 8), 24);
            replaceInput.Bounds = UiDpi.P(new Rectangle(replaceRect.X + 8, replaceRect.Y + 3, Math.Max(8, replaceRect.Width - 16), 18));
            hits.Add(new KeyValuePair<string, Rectangle>("replace", replaceOneRect));
            hits.Add(new KeyValuePair<string, Rectangle>("replaceAll", replaceAllRect));
        }

        private bool ToggleOn(string key)
        {
            return key == "case" ? caseSensitive : key == "word" ? wholeWord : useRegex;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = Palette.Current;
            Graphics g = UiDpi.BeginPaint(e.Graphics);
            g.Clear(p.BgTop);
            UiDraw.StrokeRound(g, new Rectangle(0, 0, Width, Height), 8, p.BorderStrong);
            DrawInputBox(g, p, findRect, findInput.Focused);
            if (replaceMode) DrawInputBox(g, p, replaceRect, replaceInput.Focused);
            string countText = invalid ? "无效表达式" : (query.Length == 0 ? "" : (matches.Count == 0 ? "无结果" : (index + 1) + " / " + matches.Count));
            UiDraw.Text(g, countText, UiFonts.Small, invalid ? p.Danger : p.TextDim, countRect, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            foreach (KeyValuePair<string, Rectangle> h in hits)
            {
                string key = h.Key; Rectangle r = h.Value; bool hovered = hover == key;
                if (key.StartsWith("toggle:"))
                {
                    string tk = key.Substring(7); bool on = ToggleOn(tk);
                    if (on) UiDraw.FillRound(g, r, 4, p.BgSell);
                    else if (hovered) UiDraw.FillRound(g, r, 4, p.BgHover);
                    string label = tk == "case" ? "Aa" : (tk == "word" ? "ab" : ".*");
                    UiDraw.Text(g, label, UiFonts.Tiny, on ? p.Accent : (hovered ? p.Text : p.TextDim), r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                else if (key == "prev" || key == "next" || key == "close")
                {
                    if (hovered) UiDraw.FillRound(g, r, 4, p.BgHover);
                    string icon = key == "prev" ? "arrow-up" : key == "next" ? "arrow-down" : "close";
                    FileIcons.Draw(g, icon, hovered ? p.Text : p.TextDim, new Rectangle(r.X + 4, r.Y + 4, 14, 14));
                }
                else if (key == "replace" || key == "replaceAll")
                {
                    bool enabled = CanReplace;
                    Color bg = enabled && hovered ? p.BgOverlay : p.BgRaised;
                    UiDraw.FillRound(g, r, 5, bg);
                    UiDraw.StrokeRound(g, r, 5, enabled && hovered ? p.BorderStrong : p.Border);
                    UiDraw.Text(g, key == "replace" ? "替换" : "全部替换", UiFonts.Small, enabled ? (hovered ? p.Text : p.TextMuted) : p.TextFaint, r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
        }

        private void DrawInputBox(Graphics g, Palette p, Rectangle r, bool focused)
        {
            if (focused)
            {
                UiDraw.StrokeRound(g, Rectangle.Inflate(r, 2, 2), 7, p.BgSell);
            }
            UiDraw.FillRound(g, r, 5, p.BgInput);
            UiDraw.StrokeRound(g, r, 5, focused ? p.AccentSoft : p.Border);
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
            if (h != hover) { hover = h; Cursor = h == "" ? Cursors.IBeam : Cursors.Hand; Invalidate(); }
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
                else useRegex = !useRegex;
                CollectMatches(false);
            }
            else if (key == "prev") Step(-1);
            else if (key == "next") Step(1);
            else if (key == "close") Close();
            else if (key == "replace") ReplaceOne();
            else if (key == "replaceAll") ReplaceAllMatches();
        }

        private void FindInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Enter) { Step(e.Shift ? -1 : 1); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Tab && replaceMode) { replaceInput.Focus(); replaceInput.SelectAll(); e.Handled = true; e.SuppressKeyPress = true; }
        }
        private void ReplaceInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Enter)
            {
                if ((Control.ModifierKeys & (Keys.Control | Keys.Alt)) != Keys.None) ReplaceAllMatches();
                else ReplaceOne();
                e.Handled = true; e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Tab) { findInput.Focus(); findInput.SelectAll(); e.Handled = true; e.SuppressKeyPress = true; }
        }

        private bool CanReplace { get { return !invalid && query.Length > 0 && matches.Count > 0; } }

        internal void CollectMatches(bool keepIndex)
        {
            Scintilla editor = owner.Editor;
            if (editor == null) return;
            updating = true;
            ClearMarks();
            invalid = false;
            matches.Clear();
            if (query.Length == 0) { index = 0; UpdateUi(); updating = false; return; }
            string pattern = query;
            Regex dotnet = null;
            SearchFlags flags = SearchFlags.None;
            if (caseSensitive) flags |= SearchFlags.MatchCase;
            if (useRegex)
            {
                flags |= SearchFlags.Regex;
                if (wholeWord) pattern = "\\b(?:" + query + ")\\b";
                try { dotnet = new Regex(pattern, caseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase); }
                catch { invalid = true; index = 0; UpdateUi(); updating = false; return; }
            }
            else if (wholeWord) flags |= SearchFlags.WholeWord;
            int currentStart = editor.SelectionStart;
            try
            {
                editor.SearchFlags = flags;
                int from = 0;
                while (from <= editor.TextLength && matches.Count < 20000)
                {
                    editor.TargetStart = from;
                    editor.TargetEnd = editor.TextLength;
                    int pos = editor.SearchInTarget(pattern);
                    if (pos < 0) break;
                    int end = editor.TargetEnd;
                    if (end <= pos) { from = pos + 1; continue; }
                    MatchRange m = new MatchRange(); m.Start = pos; m.End = end; matches.Add(m);
                    from = end;
                }
            }
            catch { invalid = true; matches.Clear(); }
            if (invalid)
            {
                index = 0; UpdateUi(); updating = false; return;
            }
            if (matches.Count == 0) { index = 0; UpdateUi(); updating = false; return; }
            if (keepIndex) index = Math.Min(Math.Max(0, index), matches.Count - 1);
            else
            {
                index = 0;
                for (int i = 0; i < matches.Count; i++) if (matches[i].Start >= currentStart) { index = i; break; }
            }
            MarkMatches(editor);
            SelectCurrent(false);
            UpdateUi();
            updating = false;
        }

        private void MarkMatches(Scintilla editor)
        {
            try
            {
                editor.IndicatorCurrent = 0;
                editor.IndicatorClearRange(0, editor.TextLength);
                int limit = Math.Min(matches.Count, 3000);
                for (int i = 0; i < limit; i++) editor.IndicatorFillRange(matches[i].Start, matches[i].End - matches[i].Start);
            }
            catch { }
        }

        private void ClearMarks()
        {
            Scintilla editor = owner.Editor;
            if (editor == null) return;
            try { editor.IndicatorCurrent = 0; editor.IndicatorClearRange(0, editor.TextLength); } catch { }
        }

        private void SelectCurrent(bool scroll)
        {
            Scintilla editor = owner.Editor;
            if (editor == null || matches.Count == 0) return;
            MatchRange m = matches[Math.Max(0, Math.Min(index, matches.Count - 1))];
            editor.SetSelection(m.Start, m.End);
            if (scroll) editor.ScrollCaret();
        }

        private void Step(int dir)
        {
            if (!Visible) return;
            if (matches.Count == 0 && query.Length > 0) CollectMatches(false);
            if (matches.Count == 0) return;
            index = (index + dir + matches.Count) % matches.Count;
            SelectCurrent(true);
            UpdateUi();
        }

        private void UpdateUi()
        {
            Invalidate();
        }

        private string ReplacementFor(MatchRange match)
        {
            Scintilla editor = owner.Editor;
            string raw = editor.GetTextRange(match.Start, match.End - match.Start);
            if (!useRegex) return replacement ?? "";
            string pattern = wholeWord ? "\\b(?:" + query + ")\\b" : query;
            try
            {
                Regex re = new Regex(pattern, caseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase);
                Match mm = re.Match(raw);
                string repl = replacement ?? "";
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                for (int i = 0; i < repl.Length; i++)
                {
                    char c = repl[i];
                    if (c == '$' && i + 1 < repl.Length)
                    {
                        char n = repl[i + 1];
                        if (n == '$') { sb.Append('$'); i++; continue; }
                        if (n == '&') { sb.Append(raw); i++; continue; }
                        if (n >= '0' && n <= '9')
                        {
                            int idx = n - '0';
                            if (mm.Success && idx < mm.Groups.Count) sb.Append(mm.Groups[idx].Value);
                            i++; continue;
                        }
                    }
                    sb.Append(c);
                }
                return sb.ToString();
            }
            catch { return replacement ?? ""; }
        }

        private void ReplaceOne()
        {
            if (!CanReplace) return;
            Scintilla editor = owner.Editor;
            MatchRange m = matches[Math.Max(0, Math.Min(index, matches.Count - 1))];
            string repl = ReplacementFor(m);
            try
            {
                updating = true;
                editor.TargetStart = m.Start; editor.TargetEnd = m.End;
                editor.ReplaceTarget(repl);
            }
            catch { return; }
            finally { updating = false; }
            CollectMatches(true);
            if (matches.Count > 0) SelectCurrent(true);
            findInput.Focus();
            UpdateUi();
        }

        internal void ReplaceAllMatches()
        {
            if (!CanReplace) return;
            Scintilla editor = owner.Editor;
            List<MatchRange> copy = new List<MatchRange>(matches);
            try
            {
                updating = true;
                for (int i = copy.Count - 1; i >= 0; i--)
                {
                    MatchRange m = copy[i];
                    string repl = ReplacementFor(m);
                    try
                    {
                        editor.TargetStart = m.Start; editor.TargetEnd = m.End;
                        editor.ReplaceTarget(repl);
                    }
                    catch { break; }
                }
            }
            finally { updating = false; }
            CollectMatches(false);
            findInput.Focus();
            UpdateUi();
        }

        internal void RefreshAfterEditorChange()
        {
            if (!Visible || updating) return;
            // Match the original CodeMirror widget: coalesce rapid edits and
            // replace operations through the same 140 ms debounce as typing.
            if (query.Length > 0) RestartDebounce();
        }

        internal void TestSetQuery(string text)
        {
            query = text ?? "";
            suppress = true;
            findInput.Text = query;
            suppress = false;
            debounce.Stop();
            CollectMatches(false);
            findInput.Focus();
            findInput.Select(query.Length, 0);
            Invalidate();
        }

        internal void TestSetReplacement(string text)
        {
            replacement = text ?? "";
            suppress = true;
            replaceInput.Text = replacement;
            suppress = false;
        }

        internal void TestStep(int delta) { Step(delta); }
        internal void TestReplaceOne() { ReplaceOne(); }
        internal void TestReplaceAll() { ReplaceAllMatches(); }
        internal string TestSelectedText
        {
            get
            {
                Scintilla editor = owner.Editor;
                return editor == null ? "" : editor.GetTextRange(editor.SelectionStart, Math.Abs(editor.SelectionEnd - editor.SelectionStart));
            }
        }

        internal void ToggleReplace(bool replace)
        {
            if (!openState) { Open(replace); return; }
            replaceMode = replace;
            replaceInput.Visible = replaceMode;
            AdjustHeight();
            owner.LayoutFindWidget();
            if (replace) { replaceInput.Focus(); replaceInput.SelectAll(); }
            else { findInput.Focus(); findInput.SelectAll(); }
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Palette.Changed -= OnPaletteChanged;
                debounce.Stop(); debounce.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
