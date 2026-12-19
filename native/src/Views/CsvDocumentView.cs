using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    public sealed class BufferedGrid : DataGridView
    {
        public BufferedGrid() { DoubleBuffered = true; }
    }

    /// <summary>Editable native CSV/TSV grid. Cell edits write back through the standard Ctrl+S save path.</summary>
    public sealed class CsvDocumentView : DocumentView
    {
        private readonly BufferedGrid grid = new BufferedGrid();
        private readonly char delimiter;
        private readonly bool truncated;
        private TextEncodingInfo encoding;
        private long byteLength;
        private bool loading;
        private int columnCount;
        private const int MaxRows = 5000;
        private const int MaxCols = 100;

        public override bool CanSave { get { return !truncated; } }
        public override bool IsTruncated { get { return truncated; } }
        public override string StatusDetail
        {
            get
            {
                return "分隔符 " + (delimiter == '\t' ? "Tab" : delimiter.ToString()) + "  ·  " + grid.Rows.Count + " 行  ·  " + columnCount + " 列  ·  " + (encoding == null ? "UTF-8" : encoding.Name) + (truncated ? "  ·  过大，只读截断" : "");
            }
        }
        public override string CursorDetail
        {
            get { return grid.CurrentCell == null ? "" : "行 " + (grid.CurrentCell.RowIndex + 1) + "，列 " + (grid.CurrentCell.ColumnIndex + 1); }
        }

        public CsvDocumentView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            BackColor = Palette.Current.Bg;
            TextLoadResult data = TextFile.Load(tab.Path);
            delimiter = CsvCodec.DetectDelimiter(data.Text, FileClassifier.ExtOf(tab.Path));
            encoding = data.Encoding; byteLength = data.ByteLength;
            List<List<string>> rows = CsvCodec.Parse(data.Text, delimiter);
            columnCount = 0; foreach (List<string> r in rows) if (r.Count > columnCount) columnCount = r.Count;
            truncated = data.Truncated || rows.Count > MaxRows + 1 || columnCount > MaxCols;
            if (truncated) { if (rows.Count > MaxRows + 1) rows.RemoveRange(MaxRows + 1, rows.Count - MaxRows - 1); if (columnCount > MaxCols) columnCount = MaxCols; }
            grid.Dock = DockStyle.Fill;
            grid.BorderStyle = BorderStyle.None;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.ShowCellErrors = false;
            grid.ShowEditingIcon = false;
            grid.MultiSelect = true;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = UiDpi.Px(32);
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.ScrollBars = ScrollBars.Both;
            grid.VirtualMode = false;
            grid.ReadOnly = truncated;
            Controls.Add(grid);
            loading = true;
            BuildGrid(rows);
            loading = false;
            grid.CellValueChanged += delegate { if (!loading) SetDirty(true); };
            grid.CurrentCellDirtyStateChanged += delegate
            {
                if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            grid.CellDoubleClick += delegate { if (!truncated && grid.CurrentCell != null && !grid.IsCurrentCellInEditMode) grid.BeginEdit(true); };
            ApplyTheme();
            Palette.Changed += PaletteChanged;
        }

        private void PaletteChanged(object sender, EventArgs e) { ApplyTheme(); }

        private void BuildGrid(List<List<string>> rows)
        {
            grid.Columns.Clear(); grid.Rows.Clear();
            int cols = Math.Max(1, columnCount);
            for (int c = 0; c < cols; c++)
            {
                string header = rows.Count > 0 && c < rows[0].Count ? rows[0][c] : "";
                if (string.IsNullOrEmpty(header)) header = "列 " + (c + 1);
                DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn();
                col.HeaderText = header;
                col.Name = "c" + c;
                col.Width = UiDpi.Px(Math.Max(96, Math.Min(260, UiDraw.TextSize(header, UiFonts.Bold).Width + 42)));
                col.MinimumWidth = UiDpi.Px(64);
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                grid.Columns.Add(col);
            }
            for (int r = 1; r < rows.Count; r++)
            {
                List<string> row = rows[r];
                object[] vals = new object[cols];
                for (int c = 0; c < cols; c++) vals[c] = c < row.Count ? row[c] : "";
                grid.Rows.Add(vals);
            }
            if (grid.Rows.Count == 0 && rows.Count == 0)
            {
                // A brand new/empty CSV still gets one editable row after the header row.
            }
        }

        public override void ApplyTheme()
        {
            Palette p = Palette.Current;
            BackColor = p.Bg;
            grid.BackgroundColor = p.Bg;
            grid.GridColor = p.Border;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = p.BgElev;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = p.TextMuted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.BgElev;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = p.Text;
            grid.ColumnHeadersDefaultCellStyle.Font = UiFonts.Bold;
            grid.ColumnHeadersDefaultCellStyle.Padding = UiDpi.P(new Padding(6, 0, 6, 0));
            grid.DefaultCellStyle.BackColor = p.Bg;
            grid.DefaultCellStyle.ForeColor = p.Text;
            grid.DefaultCellStyle.SelectionBackColor = p.BgSell;
            grid.DefaultCellStyle.SelectionForeColor = p.Text;
            grid.DefaultCellStyle.Font = UiFonts.Body;
            grid.DefaultCellStyle.Padding = UiDpi.P(new Padding(6, 0, 6, 0));
            grid.AlternatingRowsDefaultCellStyle.BackColor = UiDraw.Mix(p.Bg, p.BgElev, 0.35f);
            grid.AlternatingRowsDefaultCellStyle.ForeColor = p.Text;
            grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = p.BgSell;
            grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = p.Text;
            Invalidate(true);
        }

        private void SetDirty(bool dirty)
        {
            if (IsDirty == dirty) return;
            IsDirty = dirty;
            NotifyStateChanged();
        }

        private List<List<string>> Collect()
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> header = new List<string>();
            for (int c = 0; c < grid.Columns.Count; c++) header.Add(Convert.ToString(grid.Columns[c].HeaderText) ?? "");
            rows.Add(header);
            for (int r = 0; r < grid.Rows.Count; r++)
            {
                List<string> row = new List<string>();
                for (int c = 0; c < grid.Columns.Count; c++) row.Add(Convert.ToString(grid.Rows[r].Cells[c].Value) ?? "");
                rows.Add(row);
            }
            return rows;
        }

        internal string BuildPrintHtml()
        {
            List<List<string>> rows = Collect();
            StringBuilder sb = new StringBuilder("<div class=\"print-table\"><table class=\"grid-table\">");
            if (rows.Count > 0)
            {
                sb.Append("<thead><tr>");
                foreach (string cell in rows[0]) sb.Append("<th>").Append(System.Net.WebUtility.HtmlEncode(cell ?? "")).Append("</th>");
                sb.Append("</tr></thead>");
                sb.Append("<tbody>");
                for (int r = 1; r < rows.Count; r++)
                {
                    sb.Append("<tr>");
                    foreach (string cell in rows[r]) sb.Append("<td>").Append(System.Net.WebUtility.HtmlEncode(cell ?? "").Replace("\r\n", "<br>").Replace("\n", "<br>")).Append("</td>");
                    sb.Append("</tr>");
                }
                sb.Append("</tbody>");
            }
            sb.Append("</table></div>");
            return sb.ToString();
        }

        public override void SaveTo(string path)
        {
            if (truncated) throw new InvalidOperationException("该表格超过原生网格的预览上限，只读打开以免保存时丢失数据。");
            string text = CsvCodec.Format(Collect(), delimiter);
            TextFile.Save(path, text, encoding);
            byteLength = new FileInfo(path).Length;
            SetDirty(false);
            NotifyStateChanged();
        }

        public override void ReloadFromDisk()
        {
            if (IsDirty || Tab == null || Tab.Path == null) return;
            TextLoadResult data = TextFile.Load(Tab.Path);
            encoding = data.Encoding; byteLength = data.ByteLength;
            List<List<string>> rows = CsvCodec.Parse(data.Text, delimiter);
            loading = true;
            BuildGrid(rows);
            loading = false;
        }

        public override void FocusContent() { grid.Focus(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Palette.Changed -= PaletteChanged;
            base.Dispose(disposing);
        }
    }
}
