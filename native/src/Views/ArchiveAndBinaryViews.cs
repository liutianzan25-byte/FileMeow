using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    /// <summary>Archive browser (ZIP/JAR/TAR/TGZ/GZ): native list plus in-archive text preview.</summary>
    public sealed class ArchiveView : DocumentView
    {
        private readonly ArchiveListing listing;
        private readonly ListBox list = new ListBox();
        private readonly RichTextBox preview = new RichTextBox();
        private readonly SplitContainer split = new SplitContainer();
        private readonly List<ArchiveEntryInfo> entries;
        private bool loadingPreview;

        public override string StatusDetail
        {
            get { return listing.Entries.Count + " 个条目  ·  解压后 " + UiDraw.FormatBytes(listing.TotalSize) + "  ·  " + listing.KindLabel + (listing.Truncated ? "  ·  条目过多，仅显示前 5000 项" : ""); }
        }
        public override string CursorDetail { get { return "选择左侧条目即可在包内预览 · 文本条目最大 128 KB"; } }

        public ArchiveView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            BackColor = Palette.Current.Bg;
            listing = ArchiveFormats.ReadListing(tab.Path);
            entries = listing.Entries.OrderBy(delegate(ArchiveEntryInfo e) { return e.IsDirectory ? 0 : 1; }).ThenBy(delegate(ArchiveEntryInfo e) { return e.Name; }, StringComparer.OrdinalIgnoreCase).ToList();
            list.Dock = DockStyle.Fill; list.BorderStyle = BorderStyle.None; list.DrawMode = DrawMode.OwnerDrawFixed; list.ItemHeight = UiDpi.Px(32); list.IntegralHeight = false;
            list.HorizontalScrollbar = false; list.BackColor = Palette.Current.BgPanel; list.ForeColor = Palette.Current.Text;
            list.DrawItem += ListDrawItem; list.SelectedIndexChanged += ListSelectionChanged;
            preview.Dock = DockStyle.Fill; preview.BorderStyle = BorderStyle.None; preview.ReadOnly = true; preview.WordWrap = false; preview.Font = UiFonts.Mono; preview.ScrollBars = RichTextBoxScrollBars.Both;
            preview.BackColor = Palette.Current.EditorBg; preview.ForeColor = Palette.Current.Text; preview.DetectUrls = false;
            split.Dock = DockStyle.Fill; split.Orientation = Orientation.Vertical; split.SplitterWidth = UiDpi.Px(1); split.BackColor = Palette.Current.Border;
            split.Panel1.BackColor = Palette.Current.BgPanel; split.Panel2.BackColor = Palette.Current.Bg;
            split.Panel1.Controls.Add(list); split.Panel2.Controls.Add(preview);
            Controls.Add(split);
            loadingPreview = true;
            foreach (ArchiveEntryInfo e in entries) list.Items.Add(e);
            loadingPreview = false;
            list.SelectedIndex = entries.Count > 0 ? 0 : -1;
            Palette.Changed += PaletteChanged;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { split.SplitterDistance = UiDpi.Px(Math.Min(380, Math.Max(190, ClientSize.Width * 42 / 100))); } catch { }
        }

        private void PaletteChanged(object sender, EventArgs e) { ApplyTheme(); }

        public override void ApplyTheme()
        {
            Palette p = Palette.Current;
            BackColor = p.Bg;
            split.BackColor = p.Border;
            split.Panel1.BackColor = p.BgPanel; split.Panel2.BackColor = p.Bg;
            list.BackColor = p.BgPanel; list.ForeColor = p.Text;
            preview.BackColor = p.EditorBg; preview.ForeColor = p.Text;
            list.Invalidate(); preview.Invalidate(); Invalidate(true);
        }

        private void ListDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= entries.Count) return;
            Palette p = Palette.Current;
            ArchiveEntryInfo entry = entries[e.Index];
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Graphics g = UiDpi.BeginPaint(e.Graphics);
            Rectangle eb = UiDpi.Lp(e.Bounds);
            using (SolidBrush bg = new SolidBrush(sel ? p.BgSell : p.BgPanel)) g.FillRectangle(bg, eb);
            bool hover = (e.State & DrawItemState.HotLight) == DrawItemState.HotLight;
            if (sel && !list.Focused) { using (SolidBrush bg = new SolidBrush(p.BgPanel)) g.FillRectangle(bg, eb); }
            Rectangle icon = new Rectangle(eb.X + 10, eb.Y + 6, 34, 20);
            Color accent = entry.IsDirectory ? p.Amber : p.Accent;
            UiDraw.FillRound(g, icon, 5, UiDraw.Alpha(accent, 38));
            UiDraw.Text(g, entry.IsDirectory ? "DIR" : FileClassifier.Badge(FileClassifier.ClassifyByExtension(entry.Name), entry.Name), UiFonts.Tiny, accent, icon, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            string size = entry.IsDirectory ? "文件夹" : UiDraw.FormatBytes(entry.Size);
            Size ss = UiDraw.TextSize(size, UiFonts.Small);
            int sizeW = Math.Max(52, ss.Width + 8);
            Rectangle nameRect = new Rectangle(eb.X + 52, eb.Y, Math.Max(20, eb.Width - 62 - sizeW), eb.Height);
            UiDraw.Text(g, entry.Name, UiFonts.Body, p.Text, nameRect, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            UiDraw.Text(g, size, UiFonts.Small, p.TextDim, new Rectangle(eb.Right - sizeW - 6, eb.Y, sizeW, eb.Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            using (Pen line = new Pen(UiDraw.Mix(p.Border, p.BgPanel, 0.45f))) g.DrawLine(line, eb.X + 10, eb.Bottom - 1, eb.Right - 10, eb.Bottom - 1);
        }

        private void ListSelectionChanged(object sender, EventArgs e)
        {
            if (loadingPreview) return;
            loadingPreview = true;
            try
            {
                preview.Clear();
                if (list.SelectedIndex < 0) return;
                ArchiveEntryInfo entry = entries[list.SelectedIndex];
                if (entry.IsDirectory) { preview.ForeColor = Palette.Current.TextMuted; preview.Text = "文件夹：" + entry.Name + "\r\n\r\n选择左侧的文件条目可在压缩包内直接预览文本。"; return; }
                bool truncated;
                byte[] bytes = ArchiveFormats.ReadEntryBytes(Tab.Path, entry, 131072, out truncated);
                int sampleLen = Math.Min(bytes.Length, 4096); bool binary = false;
                for (int i = 0; i < sampleLen; i++) if (bytes[i] == 0) { binary = true; break; }
                if (binary)
                {
                    preview.ForeColor = Palette.Current.TextMuted;
                    preview.Text = "二进制条目：" + entry.Name + "\r\n大小：" + UiDraw.FormatBytes(entry.Size) + "\r\n\r\n原生版不会在包内解码二进制或媒体条目。";
                    return;
                }
                TextEncodingInfo enc = EncodingDetector.Detect(bytes);
                string text = EncodingDetector.Decode(bytes, enc);
                if (truncated) text += "\r\n\r\n… 仅预览前 128 KB，完整内容请解压后查看。";
                preview.ForeColor = Palette.Current.Text;
                preview.Text = text;
                preview.Select(0, 0);
            }
            catch (Exception ex)
            {
                preview.ForeColor = Palette.Current.Danger;
                preview.Text = "无法读取该条目：" + ex.Message;
            }
            finally { loadingPreview = false; }
        }

        public override void FocusContent() { list.Focus(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Palette.Changed -= PaletteChanged;
            base.Dispose(disposing);
        }
    }

    /// <summary>Hex viewer for binary files: first 64 KB, read-only.</summary>
    public sealed class BinaryView : DocumentView
    {
        private readonly RichTextBox box = new RichTextBox();
        private readonly long totalBytes;
        private readonly int shownBytes;

        public override string StatusDetail { get { return "十六进制  ·  " + UiDraw.FormatBytes(totalBytes) + (shownBytes < totalBytes ? "  ·  仅显示前 " + UiDraw.FormatBytes(shownBytes) : "") + "  ·  只读"; } }
        public override string CursorDetail { get { return "二进制内容 · 可点击上方「外部打开」交给系统应用"; } }

        public BinaryView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            BackColor = Palette.Current.Bg;
            totalBytes = new FileInfo(tab.Path).Length;
            int limit = (int)Math.Min(65536, totalBytes);
            byte[] data = new byte[limit];
            using (FileStream fs = new FileStream(tab.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { int off = 0; while (off < limit) { int n = fs.Read(data, off, limit - off); if (n <= 0) break; off += n; } shownBytes = off; }
            box.Dock = DockStyle.Fill; box.BorderStyle = BorderStyle.None; box.ReadOnly = true; box.WordWrap = false;
            box.BackColor = Palette.Current.EditorBg; box.ForeColor = Palette.Current.Text; box.Font = UiFonts.Mono; box.DetectUrls = false;
            box.ScrollBars = RichTextBoxScrollBars.Both;
            Controls.Add(box);
            Render(data);
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e) { ApplyTheme(); }

        private void Render(byte[] data)
        {
            box.BackColor = Palette.Current.EditorBg; box.ForeColor = Palette.Current.Text;
            StringBuilder sb = new StringBuilder(data.Length * 4 + 128);
            if (data.Length == 0) sb.AppendLine("（空文件）");
            else
            {
                for (int off = 0; off < data.Length; off += 16)
                {
                    sb.Append(off.ToString("X8")).Append("  ");
                    for (int i = 0; i < 16; i++)
                    {
                        if (off + i < data.Length) sb.Append(data[off + i].ToString("X2")).Append(' ');
                        else sb.Append("   ");
                        if (i == 7) sb.Append(' ');
                    }
                    sb.Append(" |");
                    for (int i = 0; i < 16 && off + i < data.Length; i++)
                    {
                        byte b = data[off + i];
                        sb.Append(b >= 32 && b < 127 ? (char)b : '.');
                    }
                    sb.AppendLine("|");
                }
            }
            box.Text = sb.ToString();
            box.Select(0, 0);
        }

        public override void ApplyTheme()
        {
            Palette p = Palette.Current;
            box.BackColor = p.EditorBg; box.ForeColor = p.Text; Invalidate(true);
        }

        public override void FocusContent() { box.Focus(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Palette.Changed -= PaletteChanged;
            base.Dispose(disposing);
        }
    }

    /// <summary>For media files handled by the system codecs. Shows a clean native card and points to the toolbar's external-open action.</summary>
    public sealed class MediaView : DocumentView
    {
        private readonly string message;
        public MediaView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host; BackColor = Palette.Current.Bg;
            message = "这是一个媒体文件（." + FileClassifier.ExtOf(tab.Path) + "）。\\n\\nFileMeow 原生版不再内置 Chromium 的音频/视频解码器，以保持进程轻量。请点击上方「外部打开」使用系统默认播放器，或按 Ctrl+O 继续浏览其他文件。";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = UiDpi.BeginPaint(e.Graphics); Palette p = Palette.Current; g.Clear(p.Bg);
            Rectangle card = new Rectangle(36, 36, Math.Max(240, Math.Min(640, Width - 72)), 200);
            UiDraw.FillRound(g, card, 14, p.Card); UiDraw.StrokeRound(g, card, 14, p.Border);
            UiDraw.Text(g, "媒体播放已交给系统", UiFonts.Title, p.Text, new Rectangle(card.X + 26, card.Y + 24, card.Width - 52, 28), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            UiDraw.Text(g, message.Replace("\\n", "\n"), UiFonts.Body, p.TextMuted, new Rectangle(card.X + 26, card.Y + 64, card.Width - 52, card.Height - 88), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
        public override string StatusDetail { get { return "媒体文件  ·  使用系统默认播放器  ·  不占用常驻解码内存"; } }
    }
}
