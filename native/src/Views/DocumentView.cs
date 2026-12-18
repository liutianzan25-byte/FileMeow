using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    public sealed class TabItem
    {
        public string Path;
        public string Title = "未命名";
        public FileKind Kind = FileKind.Text;
        public DocumentView View;
        public string ArchivePath;
        public ArchiveEntryInfo ArchiveEntry;
        public string Key;
        public bool IsVirtual;
        // Set when the user explicitly chooses the native read-only Office view
        // (or after a WebView2 failure). Reopening the tab keeps that choice.
        public bool PreferNativeOffice;

        public string DisplayTitle
        {
            get
            {
                if (IsVirtual) return Title;
                if (string.IsNullOrEmpty(Path)) return Title;
                return System.IO.Path.GetFileName(Path);
            }
        }

        public bool IsDirty { get { return View != null && View.IsDirty; } }
    }

    public sealed class ModeOption
    {
        public string Key;
        public string Label;
        public ModeOption(string key, string label) { Key = key; Label = label; }
    }

    public abstract class DocumentView : DpiUserControl
    {
        public TabItem Tab;
        public MainForm Host;
        public bool IsDirty { get; protected set; }
        public virtual bool CanSave { get { return false; } }
        public virtual bool SupportsFind { get { return false; } }
        public virtual bool IsTruncated { get { return false; } }
        public virtual string StatusDetail { get { return ""; } }
        public virtual string CursorDetail { get { return ""; } }
        public event EventHandler ContentStateChanged;
        public event EventHandler OutlineChanged;

        protected void NotifyStateChanged()
        {
            if (ContentStateChanged != null) ContentStateChanged(this, EventArgs.Empty);
        }

        protected void NotifyOutlineChanged()
        {
            if (OutlineChanged != null) OutlineChanged(this, EventArgs.Empty);
        }

        public virtual List<ModeOption> GetModes() { return null; }
        public virtual string ActiveMode { get { return ""; } }
        public virtual void SetMode(string key) { }
        public virtual void SaveTo(string path) { throw new NotSupportedException("此格式为只读预览。"); }
        public virtual void ReloadFromDisk() { }
        public virtual void ApplySettings() { }
        public virtual void ApplyTheme() { Invalidate(true); }
        public virtual void FocusContent() { }
        public virtual string GetOutlineText() { return ""; }
        public virtual List<OutlineItem> GetOutline() { return new List<OutlineItem>(); }
        public virtual void GoToLine(int line) { }
        public virtual bool FindNext(string pattern, bool matchCase, bool wholeWord) { return false; }
        public virtual int ReplaceAll(string pattern, string replacement, bool matchCase, bool wholeWord) { return 0; }
        public virtual bool SupportsFindReplace { get { return false; } }
        public virtual bool IsEditorFocused { get { return false; } }
        public virtual string MemoryProfile { get { return ""; } }
    }

    /// <summary>Friendly fallback for a file that cannot be decoded or rendered.</summary>
    public sealed class ErrorView : DocumentView
    {
        private readonly string message;
        public ErrorView(string message) { this.message = message; BackColor = Palette.Current.Bg; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = UiDpi.BeginPaint(e.Graphics);
            g.Clear(Palette.Current.Bg);
            Rectangle r = new Rectangle(36, 36, Math.Max(200, Width - 72), Math.Max(100, Height - 72));
            UiDraw.FillRound(g, r, 12, Palette.Current.Card);
            UiDraw.StrokeRound(g, r, 12, Palette.Current.Border);
            UiDraw.Text(g, "无法打开这个文件", UiFonts.Section, Palette.Current.Text, new Rectangle(r.X + 26, r.Y + 26, r.Width - 52, 36), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            UiDraw.Text(g, message ?? "未知错误", UiFonts.Body, Palette.Current.TextMuted, new Rectangle(r.X + 26, r.Y + 76, r.Width - 52, Math.Max(40, r.Height - 110)), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }
}
