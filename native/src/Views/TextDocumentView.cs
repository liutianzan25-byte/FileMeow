using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using FileMeow.Core;
using ScintillaNET;

namespace FileMeow.Native
{
    /// <summary>Text / source editor built on the native Scintilla Win32 control, with a native Markdown preview.</summary>
    public sealed class TextDocumentView : DocumentView
    {
        private readonly Scintilla editor = new Scintilla();
        private readonly MarkdownPreview preview;
        private readonly FindWidget findWidget;
        private readonly PaneGrip splitGrip = new PaneGrip();
        private readonly Timer previewTimer = new Timer();
        private readonly Timer outlineTimer = new Timer();
        private readonly bool markdown;
        private string mode = "source";
        private double splitRatio = 0.46;
        private TextEncodingInfo encoding;
        private long byteLength;
        private bool truncated;
        private bool loading;
        private AppSettings settings;
        internal Scintilla Editor { get { return editor; } }
        internal MarkdownPreview Preview { get { return preview; } }
        internal FindWidget FindWindow { get { return findWidget; } }

        public string EncodingName { get { return encoding == null ? "UTF-8" : encoding.Name; } }
        public long ByteLength { get { return byteLength; } }
        public override bool IsTruncated { get { return truncated; } }
        public override bool CanSave { get { return !truncated; } }
        public override bool SupportsFind { get { return true; } }
        public override bool SupportsFindReplace { get { return true; } }
        public override bool IsEditorFocused { get { return editor.Focused; } }
        public override string ActiveMode { get { return markdown ? mode : "source"; } }
        public string PlainText { get { return editor.GetTextRange(0, editor.TextLength); } }
        public int TextLength { get { return editor.TextLength; } }
        public int LineCount { get { return editor.Lines.Count; } }
        public int SelectionLength { get { return Math.Abs(editor.SelectionEnd - editor.SelectionStart); } }
        public string SelectedText { get { return editor.GetTextRange(editor.SelectionStart, Math.Min(SelectionLength, 240)); } }

        public TextDocumentView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            preview = new MarkdownPreview(this);
            findWidget = new FindWidget(this);
            markdown = tab.Kind == FileKind.Markdown;
            settings = host.Store.Settings.Clone();
            BackColor = Palette.Current.Bg;
            editor.Dock = DockStyle.None;
            editor.BorderStyle = BorderStyle.None;
            editor.MultipleSelection = false;
            editor.TabIndex = 0;
            preview.TabIndex = 1;
            preview.Tab = tab; preview.Host = host;
            preview.Visible = false;
            Controls.Add(preview);
            Controls.Add(editor);
            findWidget.Visible = false;
            Controls.Add(findWidget);
            if (Host != null) splitRatio = Host.SplitRatio;
            splitGrip.Visible = false;
            splitGrip.PanelTone = false;
            splitGrip.Moved += SplitGripMoved;
            splitGrip.DragCompleted += delegate { if (Host != null) Host.SavePaneLayout(); };
            splitGrip.ResetRequested += delegate
            {
                splitRatio = 0.46;
                if (Host != null) Host.SplitRatio = splitRatio;
                LayoutModes();
                if (Host != null) Host.SavePaneLayout();
            };
            Controls.Add(splitGrip);
            // Force handle creation so native editor settings can be applied before the first paint.
            IntPtr forced = editor.Handle;
            ConfigureEditor();
            TextLoadResult data;
            if (tab.Path != null)
            {
                data = TextFile.Load(tab.Path);
            }
            else
            {
                data = new TextLoadResult(); data.Text = ""; data.Encoding = EncodingDetector.Detect(new byte[0]); data.ByteLength = 0; data.Truncated = false;
            }
            encoding = data.Encoding; byteLength = data.ByteLength; truncated = data.Truncated;
            LoadIntoEditor(data);
            mode = markdown ? "preview" : "source";
            if (markdown) { ApplyModesVisibility(); EnsurePreview(false); }
            else ApplyModesVisibility();

            previewTimer.Interval = 240;
            previewTimer.Tick += delegate { previewTimer.Stop(); EnsurePreview(true); };
            outlineTimer.Interval = 300;
            outlineTimer.Tick += delegate { outlineTimer.Stop(); NotifyOutlineChanged(); };
            editor.TextChanged += EditorTextChanged;
            editor.SavePointLeft += delegate { if (!loading) SetDirty(true); };
            editor.SavePointReached += delegate { if (!loading) SetDirty(false); };
            editor.UpdateUI += delegate { if (Host != null) Host.OnEditorActivity(); };
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e)
        {
            BackColor = Palette.Current.Bg;
            ApplyEditorTheme();
            if (preview.Visible) preview.RefreshTheme();
        }

        private void ConfigureEditor()
        {
            editor.UseTabs = false;
            editor.TabWidth = Math.Max(1, settings.TabSize);
            editor.IndentWidth = Math.Max(1, settings.TabSize);
            editor.SetSavePoint();
            editor.EmptyUndoBuffer();
            LanguageSpec lang = FileClassifier.Language(FileClassifier.ExtOf(Tab.Path ?? ""));
            Lexer lexer = Lexer.Null;
            try { lexer = (Lexer)Enum.Parse(typeof(Lexer), lang.Lexer ?? "Null", true); }
            catch { lexer = Lexer.Null; }
            editor.Lexer = lexer;
            if (!string.IsNullOrEmpty(lang.Keywords)) editor.SetKeywords(0, lang.Keywords);
            ApplyEditorTheme();
        }

        private void ApplyEditorTheme()
        {
            Palette p = Palette.Current;
            int fontPx = settings == null ? 13 : settings.EditorFontSize;
            int fontSize = Math.Max(8, (int)Math.Round(fontPx * 0.77f));
            // Plain text is mostly prose: use the UI face so Chinese glyphs keep
            // the same ClearType rendering as the rest of the app. Source code
            // keeps the monospaced editor face.
            bool plainText = editor.Lexer == Lexer.Null;
            string editorFont = plainText ? UiFonts.Family : UiFonts.MonoFamily;
            editor.StyleResetDefault();
            editor.Styles[Style.Default].Font = editorFont;
            editor.Styles[Style.Default].Size = fontSize;
            editor.Styles[Style.Default].ForeColor = p.Text;
            editor.Styles[Style.Default].BackColor = p.EditorBg;
            editor.StyleClearAll();
            editor.Styles[Style.Default].Font = editorFont;
            editor.Styles[Style.Default].Size = fontSize;
            editor.Styles[Style.Default].ForeColor = p.Text;
            editor.Styles[Style.Default].BackColor = p.EditorBg;
            editor.Styles[Style.LineNumber].Font = UiFonts.MonoFamily;
            // CodeMirror renders gutter numbers at the same 13px editor font
            // with --txt-4, right-aligned inside the surface-coloured gutter.
            editor.Styles[Style.LineNumber].Size = fontSize;
            editor.Styles[Style.LineNumber].ForeColor = p.TextFaint;
            editor.Styles[Style.LineNumber].BackColor = p.EditorGutter;
            editor.Styles[Style.BraceLight].ForeColor = p.Accent;
            editor.Styles[Style.BraceLight].BackColor = p.BgHover;
            editor.Styles[Style.BraceBad].ForeColor = p.Danger;
            editor.Styles[Style.IndentGuide].ForeColor = p.Border;
            editor.Styles[Style.IndentGuide].BackColor = p.EditorBg;

            Lexer lexer = editor.Lexer;
            if (lexer == Lexer.Cpp) ApplyCppStyles(p);
            else if (lexer == Lexer.Python) ApplyPythonStyles(p);
            else if (lexer == Lexer.Html) ApplyHtmlStyles(p);
            else if (lexer == Lexer.Xml) ApplyXmlStyles(p);
            else if (lexer == Lexer.Css) ApplyCssStyles(p);
            else if (lexer == Lexer.Json) ApplyJsonStyles(p);
            else if (lexer == Lexer.Sql) ApplySqlStyles(p);
            else if (lexer == Lexer.Markdown) ApplyMarkdownStyles(p);
            else if (lexer == Lexer.PowerShell) ApplyPowerShellStyles(p);
            else if (lexer == Lexer.Batch) ApplyBatchStyles(p);
            else if (lexer == Lexer.Properties) ApplyPropertiesStyles(p);
            else if (lexer == Lexer.Ruby) ApplyRubyStyles(p);
            else if (lexer == Lexer.Perl) ApplyPerlStyles(p);
            else if (lexer == Lexer.Lua) ApplyLuaStyles(p);

            editor.CaretForeColor = p.EditorCaret;
            editor.CaretLineVisible = true;
            editor.CaretLineBackColor = p.EditorLineHover;
            editor.CaretLineBackColorAlpha = 80;
            editor.CaretWidth = UiDpi.Px(1);
            try { editor.SetSelectionBackColor(true, p.EditorSel); editor.SetSelectionForeColor(false, p.Text); } catch { }
            editor.Margins[0].Type = MarginType.Number;
            editor.Margins[0].BackColor = p.EditorGutter;
            editor.Margins[0].Sensitive = false;
            UpdateLineNumberMargins();
            // CodeMirror's 13px / 1.65 line box is ~21.5 logical pixels; the
            // native Scintilla face is 13.3px, so add the remaining leading
            // symmetrically. This also aligns gutter baselines with code lines.
            editor.ExtraAscent = UiDpi.Px(5);
            editor.ExtraDescent = -UiDpi.Px(1);
            editor.WrapMode = settings.WordWrap ? WrapMode.Word : WrapMode.None;
            editor.UseTabs = false;
            editor.TabWidth = Math.Max(1, settings.TabSize);
            editor.IndentWidth = Math.Max(1, settings.TabSize);
        }

        private void UpdateLineNumberMargins()
        {
            Palette p = Palette.Current;
            int digits = Math.Max(1, editor.Lines.Count.ToString().Length);
            // Reference 93-line document: original CodeMirror gutter is 39px of
            // surface + a 1px --line-soft border. Scintilla reserves ~2px inside
            // the numeric margin, so 32px + 7px filler + 1px border matches the
            // original number right edge and the text left edge.
            int numberWidth = Math.Max(25, 32 + (digits - 2) * 7);
            int w0 = UiDpi.Px(numberWidth);
            if (editor.Margins[0].Width != w0) editor.Margins[0].Width = w0;
            editor.Margins[1].Type = MarginType.Color;
            editor.Margins[1].Width = UiDpi.Px(7);
            editor.Margins[1].BackColor = p.EditorGutter;
            editor.Margins[2].Type = MarginType.Color;
            editor.Margins[2].Width = UiDpi.Px(1);
            editor.Margins[2].BackColor = p.LineSoft;
            editor.Margins[3].Width = 0;
            editor.Margins[4].Width = 0;
        }

        private void St(int style, Color foreground, Color background, bool bold, bool italic)
        {
            editor.Styles[style].ForeColor = foreground;
            editor.Styles[style].BackColor = background;
            editor.Styles[style].Bold = bold;
            editor.Styles[style].Italic = italic;
        }

        private void ApplyCppStyles(Palette p)
        {
            St(Style.Cpp.Comment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Cpp.CommentLine, p.CodeComment, p.EditorBg, false, true);
            St(Style.Cpp.CommentDoc, p.CodeComment, p.EditorBg, false, true);
            St(Style.Cpp.CommentLineDoc, p.CodeComment, p.EditorBg, false, true);
            St(Style.Cpp.CommentDocKeyword, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Cpp.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Cpp.Word, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Cpp.Word2, p.CodeType, p.EditorBg, false, false);
            St(Style.Cpp.String, p.CodeString, p.EditorBg, false, false);
            St(Style.Cpp.Character, p.CodeString, p.EditorBg, false, false);
            St(Style.Cpp.StringEol, p.CodeString, p.EditorBg, false, false);
            St(Style.Cpp.Uuid, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Cpp.Preprocessor, p.CodePreprocessor, p.EditorBg, false, false);
            St(Style.Cpp.Operator, p.CodeOperator, p.EditorBg, false, false);
            St(Style.Cpp.Identifier, p.Text, p.EditorBg, false, false);
            St(Style.Cpp.GlobalClass, p.CodeType, p.EditorBg, false, false);
            St(Style.Cpp.Verbatim, p.CodeString, p.EditorBg, false, false);
            St(Style.Cpp.Regex, p.CodeString, p.EditorBg, false, false);
            St(Style.Cpp.CommentDocKeywordError, p.Danger, p.EditorBg, false, false);
        }

        private void ApplyPythonStyles(Palette p)
        {
            St(Style.Python.Default, p.Text, p.EditorBg, false, false);
            St(Style.Python.CommentLine, p.CodeComment, p.EditorBg, false, true);
            St(Style.Python.CommentBlock, p.CodeComment, p.EditorBg, false, false);
            St(Style.Python.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Python.String, p.CodeString, p.EditorBg, false, false);
            St(Style.Python.Character, p.CodeString, p.EditorBg, false, false);
            St(Style.Python.Word, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Python.Word2, p.CodeType, p.EditorBg, false, false);
            St(Style.Python.Triple, p.CodeString, p.EditorBg, false, false);
            St(Style.Python.TripleDouble, p.CodeString, p.EditorBg, false, false);
            St(Style.Python.ClassName, p.CodeType, p.EditorBg, false, false);
            St(Style.Python.DefName, p.CodeFunction, p.EditorBg, false, false);
            St(Style.Python.Operator, p.CodeOperator, p.EditorBg, false, false);
            St(Style.Python.Decorator, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Python.StringEol, p.CodeString, p.EditorBg, false, false);
        }

        private void ApplyHtmlStyles(Palette p)
        {
            St(Style.Html.Tag, p.CodeTag, p.EditorBg, false, false);
            St(Style.Html.TagUnknown, p.CodeTag, p.EditorBg, false, false);
            St(Style.Html.Attribute, p.CodeAttr, p.EditorBg, false, false);
            St(Style.Html.AttributeUnknown, p.CodeAttr, p.EditorBg, false, false);
            St(Style.Html.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Html.DoubleString, p.CodeString, p.EditorBg, false, false);
            St(Style.Html.SingleString, p.CodeString, p.EditorBg, false, false);
            St(Style.Html.Other, p.Text, p.EditorBg, false, false);
            St(Style.Html.Comment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Html.Entity, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Html.TagEnd, p.CodeTag, p.EditorBg, false, false);
            St(Style.Html.XmlStart, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Html.XmlEnd, p.CodeTag, p.EditorBg, false, false);
            St(Style.Html.Script, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Html.Asp, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Html.AspAt, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Html.CData, p.CodeString, p.EditorBg, false, false);
            St(Style.Html.Question, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Html.Value, p.CodeString, p.EditorBg, false, false);
        }

        private void ApplyXmlStyles(Palette p)
        {
            St(Style.Xml.Tag, p.CodeTag, p.EditorBg, false, false);
            St(Style.Xml.TagUnknown, p.CodeTag, p.EditorBg, false, false);
            St(Style.Xml.Attribute, p.CodeAttr, p.EditorBg, false, false);
            St(Style.Xml.AttributeUnknown, p.CodeAttr, p.EditorBg, false, false);
            St(Style.Xml.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Xml.DoubleString, p.CodeString, p.EditorBg, false, false);
            St(Style.Xml.SingleString, p.CodeString, p.EditorBg, false, false);
            St(Style.Xml.Comment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Xml.Entity, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Xml.TagEnd, p.CodeTag, p.EditorBg, false, false);
            St(Style.Xml.XmlStart, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Xml.XmlEnd, p.CodeTag, p.EditorBg, false, false);
            St(Style.Xml.CData, p.CodeString, p.EditorBg, false, false);
            St(Style.Xml.Question, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Xml.Value, p.CodeString, p.EditorBg, false, false);
        }

        private void ApplyCssStyles(Palette p)
        {
            St(Style.Css.Tag, p.CodeTag, p.EditorBg, false, false);
            St(Style.Css.Class, p.CodeAttr, p.EditorBg, false, false);
            St(Style.Css.PseudoClass, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Css.Operator, p.CodeOperator, p.EditorBg, false, false);
            St(Style.Css.Value, p.CodeString, p.EditorBg, false, false);
            St(Style.Css.Comment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Css.Id, p.CodeAttr, p.EditorBg, false, false);
            St(Style.Css.Important, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Css.Directive, p.CodePreprocessor, p.EditorBg, false, false);
            St(Style.Css.DoubleString, p.CodeString, p.EditorBg, false, false);
            St(Style.Css.SingleString, p.CodeString, p.EditorBg, false, false);
            St(Style.Css.Attribute, p.CodeAttr, p.EditorBg, false, false);
            St(Style.Css.Variable, p.CodeType, p.EditorBg, false, false);
        }

        private void ApplyJsonStyles(Palette p)
        {
            St(Style.Json.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Json.String, p.CodeString, p.EditorBg, false, false);
            St(Style.Json.StringEol, p.CodeString, p.EditorBg, false, false);
            St(Style.Json.PropertyName, p.CodeAttr, p.EditorBg, false, false);
            St(Style.Json.EscapeSequence, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Json.LineComment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Json.BlockComment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Json.Operator, p.CodeOperator, p.EditorBg, false, false);
            St(Style.Json.Keyword, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Json.Error, p.Danger, p.EditorBg, false, false);
        }

        private void ApplySqlStyles(Palette p)
        {
            St(Style.Sql.Comment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Sql.CommentLine, p.CodeComment, p.EditorBg, false, true);
            St(Style.Sql.CommentDoc, p.CodeComment, p.EditorBg, false, true);
            St(Style.Sql.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Sql.Word, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Sql.Word2, p.CodeType, p.EditorBg, false, false);
            St(Style.Sql.String, p.CodeString, p.EditorBg, false, false);
            St(Style.Sql.Character, p.CodeString, p.EditorBg, false, false);
            St(Style.Sql.Operator, p.CodeOperator, p.EditorBg, false, false);
            St(Style.Sql.QuotedIdentifier, p.CodeAttr, p.EditorBg, false, false);
        }

        private void ApplyMarkdownStyles(Palette p)
        {
            St(Style.Markdown.Default, p.Text, p.EditorBg, false, false);
            St(Style.Markdown.Header1, p.Accent, p.EditorBg, true, false);
            St(Style.Markdown.Header2, p.Accent, p.EditorBg, true, false);
            St(Style.Markdown.Header3, p.CodeType, p.EditorBg, true, false);
            St(Style.Markdown.Header4, p.CodeType, p.EditorBg, true, false);
            St(Style.Markdown.Header5, p.CodeType, p.EditorBg, false, false);
            St(Style.Markdown.Header6, p.CodeType, p.EditorBg, false, false);
            St(Style.Markdown.Strong1, p.Text, p.EditorBg, true, false);
            St(Style.Markdown.Strong2, p.Text, p.EditorBg, true, false);
            St(Style.Markdown.Em1, p.Text, p.EditorBg, false, true);
            St(Style.Markdown.Em2, p.Text, p.EditorBg, false, true);
            St(Style.Markdown.Code, p.CodeString, p.EditorBg, false, false);
            St(Style.Markdown.Code2, p.CodeString, p.EditorBg, false, false);
            St(Style.Markdown.CodeBk, p.CodeString, p.EditorBg, false, false);
            St(Style.Markdown.Link, p.CodeType, p.EditorBg, false, false);
            St(Style.Markdown.BlockQuote, p.CodeComment, p.EditorBg, false, true);
            St(Style.Markdown.UListItem, p.Accent, p.EditorBg, false, false);
            St(Style.Markdown.OListItem, p.Accent, p.EditorBg, false, false);
            St(Style.Markdown.HRule, p.BorderStrong, p.EditorBg, false, false);
            St(Style.Markdown.Strikeout, p.CodeComment, p.EditorBg, false, true);
        }

        private void ApplyPowerShellStyles(Palette p)
        {
            St(Style.PowerShell.Comment, p.CodeComment, p.EditorBg, false, true);
            St(Style.PowerShell.String, p.CodeString, p.EditorBg, false, false);
            St(Style.PowerShell.Character, p.CodeString, p.EditorBg, false, false);
            St(Style.PowerShell.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.PowerShell.Variable, p.CodeType, p.EditorBg, false, false);
            St(Style.PowerShell.Operator, p.CodeOperator, p.EditorBg, false, false);
            St(Style.PowerShell.Keyword, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.PowerShell.Cmdlet, p.CodeFunction, p.EditorBg, false, false);
            St(Style.PowerShell.Alias, p.CodeFunction, p.EditorBg, false, false);
            St(Style.PowerShell.Function, p.CodeFunction, p.EditorBg, false, false);
        }

        private void ApplyBatchStyles(Palette p)
        {
            St(Style.Batch.Comment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Batch.Word, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Batch.Label, p.CodeType, p.EditorBg, false, false);
            St(Style.Batch.Command, p.CodeFunction, p.EditorBg, false, false);
            St(Style.Batch.Identifier, p.Text, p.EditorBg, false, false);
            St(Style.Batch.Operator, p.CodeOperator, p.EditorBg, false, false);
        }

        private void ApplyPropertiesStyles(Palette p)
        {
            St(Style.Properties.Comment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Properties.Section, p.CodeType, p.EditorBg, true, false);
            St(Style.Properties.Assignment, p.CodeOperator, p.EditorBg, false, false);
            St(Style.Properties.DefVal, p.CodeString, p.EditorBg, false, false);
            St(Style.Properties.Key, p.CodeAttr, p.EditorBg, false, false);
        }

        private void ApplyRubyStyles(Palette p)
        {
            St(Style.Ruby.CommentLine, p.CodeComment, p.EditorBg, false, true);
            St(Style.Ruby.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Ruby.Word, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Ruby.String, p.CodeString, p.EditorBg, false, false);
            St(Style.Ruby.Character, p.CodeString, p.EditorBg, false, false);
            St(Style.Ruby.ClassName, p.CodeType, p.EditorBg, false, false);
            St(Style.Ruby.DefName, p.CodeFunction, p.EditorBg, false, false);
            St(Style.Ruby.Operator, p.CodeOperator, p.EditorBg, false, false);
            St(Style.Ruby.Symbol, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Ruby.ModuleName, p.CodeType, p.EditorBg, false, false);
        }

        private void ApplyPerlStyles(Palette p)
        {
            St(Style.Perl.CommentLine, p.CodeComment, p.EditorBg, false, true);
            St(Style.Perl.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Perl.Word, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Perl.String, p.CodeString, p.EditorBg, false, false);
            St(Style.Perl.Character, p.CodeString, p.EditorBg, false, false);
            St(Style.Perl.Operator, p.CodeOperator, p.EditorBg, false, false);
            St(Style.Perl.Scalar, p.CodeType, p.EditorBg, false, false);
            St(Style.Perl.Array, p.CodeType, p.EditorBg, false, false);
            St(Style.Perl.Hash, p.CodeType, p.EditorBg, false, false);
        }

        private void ApplyLuaStyles(Palette p)
        {
            St(Style.Lua.Comment, p.CodeComment, p.EditorBg, false, true);
            St(Style.Lua.CommentLine, p.CodeComment, p.EditorBg, false, true);
            St(Style.Lua.Number, p.CodeNumber, p.EditorBg, false, false);
            St(Style.Lua.Word, p.CodeKeyword, p.EditorBg, false, false);
            St(Style.Lua.String, p.CodeString, p.EditorBg, false, false);
            St(Style.Lua.Character, p.CodeString, p.EditorBg, false, false);
            St(Style.Lua.Operator, p.CodeOperator, p.EditorBg, false, false);
            St(Style.Lua.Label, p.CodeType, p.EditorBg, false, false);
            St(Style.Lua.LiteralString, p.CodeString, p.EditorBg, false, false);
        }

        private void LoadIntoEditor(TextLoadResult data)
        {
            loading = true;
            editor.ReadOnly = false;
            string nl = EncodingDetector.DetectNewline(data.Text ?? "");
            if (nl == "\r\n") editor.EolMode = Eol.CrLf;
            else if (nl == "\n") editor.EolMode = Eol.Lf;
            else editor.EolMode = Eol.Cr;
            editor.Text = data.Text ?? "";
            editor.ReadOnly = data.Truncated;
            editor.EmptyUndoBuffer();
            editor.SetSavePoint();
            editor.SetSelection(0, 0);
            editor.GotoPosition(0);
            loading = false;
            UpdateLineNumberMargins();
            SetDirty(false);
        }

        private void SetDirty(bool dirty)
        {
            if (IsDirty == dirty) return;
            IsDirty = dirty;
            NotifyStateChanged();
        }

        private void EditorTextChanged(object sender, EventArgs e)
        {
            if (loading) return;
            UpdateLineNumberMargins();
            findWidget.RefreshAfterEditorChange();
            if (markdown)
            {
                if (mode == "split") { previewTimer.Stop(); previewTimer.Start(); }
                outlineTimer.Stop(); outlineTimer.Start();
            }
        }

        private void EnsurePreview(bool keepScroll)
        {
            if (!markdown) return;
            preview.SetContent(editor.GetTextRange(0, editor.TextLength), settings, keepScroll);
        }

        private void ApplyModesVisibility()
        {
            if (!markdown)
            {
                editor.Visible = true; preview.Visible = false;
                findWidget.SetAreaVisible(true);
                LayoutModes();
                return;
            }
            bool showEditor = mode == "source" || mode == "split";
            bool showPreview = mode == "preview" || mode == "split";
            editor.Visible = showEditor;
            preview.Visible = showPreview;
            findWidget.SetAreaVisible(showEditor);
            LayoutModes();
            Invalidate();
        }

        private void LayoutModes()
        {
            if (markdown && mode == "split")
            {
                // Original 1.1.2 lays out split mode as preview-left (54%) and
                // source-right (46%, --split-w: 46%).
                int previewW = SplitBoundaryX();
                preview.Bounds = new Rectangle(0, 0, previewW, Height);
                editor.Bounds = UiDpi.P(new Rectangle(previewW, 0, Math.Max(0, Width - previewW), Height));
                splitGrip.Visible = true;
                // Keep the handle on the editor side of the boundary so the
                // preview's WebView2 surface does not cover part of it.
                splitGrip.Bounds = new Rectangle(previewW, 0, 5, Height);
                splitGrip.BringToFront();
            }
            else if (markdown && mode == "preview")
            {
                splitGrip.Visible = false;
                editor.Bounds = UiDpi.P(new Rectangle(0, 0, Width, Height));
                preview.Bounds = new Rectangle(0, 0, Width, Height);
            }
            else
            {
                splitGrip.Visible = false;
                editor.Bounds = UiDpi.P(new Rectangle(0, 0, Width, Height));
                preview.Bounds = new Rectangle(0, 0, Width, Height);
            }
            LayoutFindWidget();
        }

        private int SplitBoundaryX()
        {
            return Math.Max(80, (int)Math.Round(Width * (1.0 - splitRatio)));
        }

        private void SplitGripMoved(int delta)
        {
            if (Width <= 0) return;
            // splitRatio is the source pane's share; dragging the divider to
            // the right gives more room to the preview on the left.
            splitRatio = Math.Max(0.2, Math.Min(0.8, splitRatio - delta / (double)Width));
            if (Host != null) Host.SplitRatio = splitRatio;
            LayoutModes();
        }
        internal bool TestSplitGripVisible { get { return splitGrip.Visible; } }
        internal void TestNudgeSplit(int delta) { SplitGripMoved(delta); }
        internal void TestResetSplit()
        {
            splitRatio = 0.46;
            if (Host != null) Host.SplitRatio = splitRatio;
            LayoutModes();
        }

        internal void LayoutFindWidget()
        {
            if (findWidget == null) return;
            // In both source-only and split modes the source pane ends at the
            // right edge of the workspace, so the widget stays 18px inset there.
            int w = Math.Min(402, Math.Max(180, Width - 36));
            int h = findWidget.IsReplaceMode ? 70 : 40;
            findWidget.Bounds = new Rectangle(Math.Max(0, Width - w - 18), 8, w, h);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutModes();
            LayoutFindWidget();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (markdown && mode == "split")
            {
                int x = SplitBoundaryX();
                Graphics g = UiDpi.BeginPaint(e.Graphics);
                using (Pen pen = new Pen(Palette.Current.LineSoft)) g.DrawLine(pen, x, 0, x, Height);
            }
        }

        public override List<ModeOption> GetModes()
        {
            if (!markdown) return null;
            List<ModeOption> modes = new List<ModeOption>();
            modes.Add(new ModeOption("preview", "预览"));
            modes.Add(new ModeOption("source", "源码"));
            modes.Add(new ModeOption("split", "分屏"));
            return modes;
        }

        public override void SetMode(string key)
        {
            if (!markdown) return;
            if (key != "preview" && key != "source" && key != "split") return;
            if (mode == key) return;
            mode = key;
            // The preview WebView keeps its own scroll position; a re-render on
            // returning from source/split preserves the reader's place while
            // picking up any edits made in the meantime.
            if (mode != "source") EnsurePreview(true);
            ApplyModesVisibility();
            if (mode != "preview") editor.Focus();
        }

        public override void SaveTo(string path)
        {
            if (truncated) throw new InvalidOperationException("该文件超过 12 MB，仅以只读截断方式打开，不能保存以免破坏原文件。");
            if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("缺少保存路径。");
            string text = editor.GetTextRange(0, editor.TextLength);
            if (encoding == null) encoding = EncodingDetector.Detect(new byte[0]);
            TextFile.Save(path, text, encoding);
            byteLength = new FileInfo(path).Length;
            truncated = false;
            editor.ReadOnly = false;
            loading = true; editor.SetSavePoint(); loading = false;
            SetDirty(false);
            NotifyStateChanged();
        }

        public override void ReloadFromDisk()
        {
            if (Tab == null || string.IsNullOrEmpty(Tab.Path) || IsDirty) return;
            TextLoadResult data = TextFile.Load(Tab.Path);
            encoding = data.Encoding; byteLength = data.ByteLength; truncated = data.Truncated;
            LoadIntoEditor(data);
            if (markdown && mode != "source") EnsurePreview(false);
            NotifyStateChanged();
            NotifyOutlineChanged();
        }

        public override void ApplySettings()
        {
            settings = Host.Store.Settings.Clone();
            ApplyEditorTheme();
            MarkdownPreview pv = preview;
            if (markdown && pv.Visible) EnsurePreview(true);
            LayoutModes();
        }

        public override void ApplyTheme()
        {
            BackColor = Palette.Current.Bg;
            ApplyEditorTheme();
            if (markdown && preview.Visible) preview.RefreshTheme();
            Invalidate(true);
        }

        public override void FocusContent()
        {
            if (markdown && mode == "preview") { preview.FocusContent(); } else { editor.Focus(); }
        }

        public override string GetOutlineText() { return markdown ? editor.GetTextRange(0, editor.TextLength) : ""; }
        public override List<OutlineItem> GetOutline() { return markdown ? MarkdownParser.Outline(editor.GetTextRange(0, editor.TextLength)) : new List<OutlineItem>(); }

        public override void GoToLine(int line)
        {
            if (line < 1) line = 1;
            if (line > editor.Lines.Count) line = editor.Lines.Count;
            int pos = editor.Lines[line - 1].Position;
            editor.SetSelection(pos, pos);
            editor.GotoPosition(pos);
            editor.ScrollCaret();
            editor.Focus();
        }

        public override string StatusDetail
        {
            get
            {
                string s = EncodingName + "  ·  " + editor.Lines.Count + " 行";
                if (truncated) s += "  ·  已截断（只读）";
                return s;
            }
        }

        public override string CursorDetail
        {
            get
            {
                int line = editor.CurrentLine + 1;
                int col = editor.GetColumn(editor.CurrentPosition) + 1;
                int sel = Math.Abs(editor.SelectionEnd - editor.SelectionStart);
                return "行 " + line + "，列 " + col + (sel > 0 ? "  ·  选中 " + sel : "");
            }
        }

        public override bool FindNext(string pattern, bool matchCase, bool wholeWord)
        {
            return FindNext(pattern, matchCase, wholeWord, false);
        }

        public bool FindNext(string pattern, bool matchCase, bool wholeWord, bool backward)
        {
            if (string.IsNullOrEmpty(pattern)) return false;
            SearchFlags flags = SearchFlags.None;
            if (matchCase) flags |= SearchFlags.MatchCase;
            if (wholeWord) flags |= SearchFlags.WholeWord;
            editor.SearchFlags = flags;
            int selStart = editor.SelectionStart, selEnd = editor.SelectionEnd;
            int start = backward ? selStart : selEnd;
            int pos;
            if (!backward)
            {
                editor.TargetStart = start; editor.TargetEnd = editor.TextLength;
                pos = editor.SearchInTarget(pattern);
                if (pos < 0 && start > 0) { editor.TargetStart = 0; editor.TargetEnd = Math.Min(start + pattern.Length, editor.TextLength); pos = editor.SearchInTarget(pattern); }
            }
            else
            {
                editor.TargetStart = Math.Max(0, start - 1); editor.TargetEnd = 0;
                pos = editor.SearchInTarget(pattern);
                if (pos < 0) { editor.TargetStart = editor.TextLength; editor.TargetEnd = Math.Min(editor.TextLength, selEnd + pattern.Length); pos = editor.SearchInTarget(pattern); }
            }
            if (pos < 0) return false;
            editor.SetSelection(pos, Math.Min(editor.TextLength, pos + pattern.Length));
            editor.ScrollCaret();
            return true;
        }

        public override int ReplaceAll(string pattern, string replacement, bool matchCase, bool wholeWord)
        {
            if (string.IsNullOrEmpty(pattern)) return 0;
            SearchFlags flags = SearchFlags.None;
            if (matchCase) flags |= SearchFlags.MatchCase;
            if (wholeWord) flags |= SearchFlags.WholeWord;
            editor.SearchFlags = flags;
            int count = 0;
            editor.TargetStart = 0; editor.TargetEnd = editor.TextLength;
            while (true)
            {
                int pos = editor.SearchInTarget(pattern);
                if (pos < 0) break;
                editor.ReplaceTarget(replacement ?? "");
                count++;
                editor.TargetStart = Math.Min(editor.TextLength, pos + (replacement ?? "").Length);
                editor.TargetEnd = editor.TextLength;
                if (editor.TargetStart >= editor.TargetEnd) break;
                if (count > 100000) break;
            }
            return count;
        }

        public override void ShowFind(bool replace)
        {
            // Original 1.1.2: Ctrl+F / Ctrl+H from preview switches to the
            // source mode first, then opens the in-editor floating widget.
            if (markdown && mode == "preview") SetMode("source");
            findWidget.Open(replace);
        }

        internal void OnFindClosed()
        {
            if (markdown && mode == "preview") { preview.FocusContent(); return; }
            try { editor.Focus(); } catch { }
        }

        internal void ApplyMarkdownFromPreview(string next)
        {
            if (!markdown || next == null) return;
            loading = true;
            bool wasReadOnly = editor.ReadOnly;
            editor.ReadOnly = false;
            editor.Text = next;
            editor.ReadOnly = wasReadOnly;
            loading = false;
            SetDirty(true);
            NotifyOutlineChanged();
        }

        public bool FormatJson(out string error)
        {
            error = null;
            try
            {
                object obj = JsonUtil.Parse(editor.GetTextRange(0, editor.TextLength));
                if (obj == null) { error = "内容为空。"; return false; }
                string formatted = JsonUtil.Stringify(obj, true);
                editor.Text = formatted;
                editor.EmptyUndoBuffer();
                editor.SetSavePoint();
                SetDirty(false);
                if (markdown && preview.Visible) EnsurePreview(false);
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (preview == null) return;
            if (!Visible) preview.SuspendForBackground();
            else if (preview.Visible) preview.ResumeForVisible();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Palette.Changed -= PaletteChanged;
                previewTimer.Stop(); outlineTimer.Stop();
                previewTimer.Dispose(); outlineTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
