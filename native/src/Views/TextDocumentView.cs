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
        private readonly MarkdownPreview preview = new MarkdownPreview();
        private readonly Timer previewTimer = new Timer();
        private readonly Timer outlineTimer = new Timer();
        private readonly bool markdown;
        private string mode = "source";
        private TextEncodingInfo encoding;
        private long byteLength;
        private bool truncated;
        private bool loading;
        private AppSettings settings;
        private int[] previewTop = new int[1];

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
            if (preview.Visible) EnsurePreview(false);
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
            editor.Styles[Style.LineNumber].Size = Math.Max(8, fontSize - 2);
            editor.Styles[Style.LineNumber].ForeColor = p.TextDim;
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
            editor.Margins[0].Width = UiDpi.Px(Math.Max(42, (int)(32 + Math.Log10(Math.Max(10, editor.Lines.Count)) * 9)));
            editor.Margins[0].BackColor = p.EditorGutter;
            editor.Margins[0].Sensitive = false;
            editor.Margins[1].Width = 0;
            editor.WrapMode = settings.WordWrap ? WrapMode.Word : WrapMode.None;
            editor.UseTabs = false;
            editor.TabWidth = Math.Max(1, settings.TabSize);
            editor.IndentWidth = Math.Max(1, settings.TabSize);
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
                LayoutModes();
                return;
            }
            bool showEditor = mode == "source" || mode == "split";
            bool showPreview = mode == "preview" || mode == "split";
            editor.Visible = showEditor;
            preview.Visible = showPreview;
            LayoutModes();
            Invalidate();
        }

        private void LayoutModes()
        {
            if (markdown && mode == "split")
            {
                int half = Math.Max(80, Width / 2);
                editor.Bounds = UiDpi.P(new Rectangle(0, 0, half - 1, Height));
                preview.Bounds = new Rectangle(half + 1, 0, Math.Max(0, Width - half - 1), Height);
            }
            else if (markdown && mode == "preview")
            {
                editor.Bounds = UiDpi.P(new Rectangle(0, 0, Width, Height));
                preview.Bounds = new Rectangle(0, 0, Width, Height);
            }
            else
            {
                editor.Bounds = UiDpi.P(new Rectangle(0, 0, Width, Height));
                preview.Bounds = new Rectangle(0, 0, Width, Height);
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutModes();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (markdown && mode == "split")
            {
                int x = Width / 2;
                Graphics g = UiDpi.BeginPaint(e.Graphics);
                using (Pen pen = new Pen(Palette.Current.Border)) g.DrawLine(pen, x, 0, x, Height);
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
            if (mode != "source") EnsurePreview(false);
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
            if (markdown && pv.Visible) EnsurePreview(false);
            LayoutModes();
        }

        public override void ApplyTheme()
        {
            BackColor = Palette.Current.Bg;
            ApplyEditorTheme();
            if (markdown && preview.Visible) EnsurePreview(true);
            Invalidate(true);
        }

        public override void FocusContent()
        {
            if (markdown && mode == "preview") { preview.Focus(); } else { editor.Focus(); }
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
                string s = EncodingName + "  ·  " + UiDraw.FormatBytes(byteLength) + "  ·  " + editor.Lines.Count + " 行";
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

        public void ShowFind(bool replace)
        {
            if (markdown && mode == "preview") SetMode("split");
            if (Host != null) Host.ShowFindDialog(this, replace);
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
