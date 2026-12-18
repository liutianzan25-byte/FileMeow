using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FileMeow.Core
{
    public enum WordBlockType { Paragraph, Heading, ListItem, Table }
    public sealed class WordBlock
    {
        public WordBlockType Type;
        public int Level;
        public string Text = "";
        public List<List<string>> Rows = new List<List<string>>();
        public int ListLevel;
    }
    public sealed class WordDocumentData
    {
        public List<WordBlock> Blocks = new List<WordBlock>();
        public int HeadingCount;
    }

    public sealed class SheetData
    {
        public string Name = "";
        public List<List<string>> Rows = new List<List<string>>();
        public bool Truncated;
        public int ColumnCount;
    }

    public sealed class SlideData
    {
        public string Title = "";
        public List<string> Lines = new List<string>();
        public string Notes = "";
    }
    public sealed class SlideDeckData
    {
        public List<SlideData> Slides = new List<SlideData>();
        public int SlideCount { get { return Slides.Count; } }
    }

    /// <summary>Read-only OOXML / ODF extractors. No Office installation, JavaScript engine or browser.</summary>
    public static class OfficeFormats
    {
        private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        private static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
        private static readonly XNamespace RelPkg = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly XNamespace OTable = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
        private static readonly XNamespace OOffice = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
        private static readonly XNamespace OText = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";

        public const int MaxSheetRows = 5000;
        public const int MaxSheetCols = 128;

        private static ZipArchive OpenZip(string path)
        {
            FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return new ZipArchive(fs, ZipArchiveMode.Read, false);
        }

        private static ZipArchiveEntry Find(ZipArchive zip, string name)
        {
            ZipArchiveEntry e = zip.GetEntry(name);
            if (e != null) return e;
            foreach (ZipArchiveEntry candidate in zip.Entries)
                if (string.Equals(candidate.FullName, name, StringComparison.OrdinalIgnoreCase)) return candidate;
            return null;
        }

        private static XDocument LoadXml(ZipArchive zip, string name)
        {
            ZipArchiveEntry e = Find(zip, name);
            if (e == null) return null;
            try
            {
                using (Stream s = e.Open())
                using (StreamReader r = new StreamReader(s, Encoding.UTF8, true))
                    return XDocument.Parse(r.ReadToEnd());
            }
            catch { return null; }
        }

        private static string EntryText(ZipArchive zip, string name)
        {
            ZipArchiveEntry e = Find(zip, name);
            if (e == null) return "";
            try { using (Stream s = e.Open()) using (StreamReader r = new StreamReader(s, Encoding.UTF8, true)) return r.ReadToEnd(); }
            catch { return ""; }
        }

        private static Dictionary<string, string> ReadRels(ZipArchive zip, string relsPath, string baseDir)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            XDocument doc = LoadXml(zip, relsPath);
            if (doc == null) return map;
            foreach (XElement rel in doc.Root.Elements(RelPkg + "Relationship"))
            {
                string id = (string)rel.Attribute("Id") ?? "";
                string target = (string)rel.Attribute("Target") ?? "";
                if (id.Length == 0 || target.Length == 0) continue;
                map[id] = ResolveTarget(baseDir, target);
            }
            return map;
        }

        private static string ResolveTarget(string baseDir, string target)
        {
            target = target.Replace('\\', '/');
            if (target.StartsWith("/")) return target.TrimStart('/');
            try
            {
                Uri b = new Uri("http://local/" + baseDir.Trim('/') + "/");
                string abs = new Uri(b, target).AbsolutePath.TrimStart('/');
                return Uri.UnescapeDataString(abs);
            }
            catch { return target; }
        }

        /* ------------------------------------------------------------ DOCX */

        private static string WordParagraphText(XElement p)
        {
            StringBuilder sb = new StringBuilder();
            foreach (XElement n in p.Descendants())
            {
                if (n.Name == W + "t") sb.Append(n.Value);
                else if (n.Name == W + "tab") sb.Append('\t');
                else if (n.Name == W + "br" || n.Name == W + "cr") sb.Append('\n');
                else if (n.Name == W + "noBreakHyphen") sb.Append('-');
            }
            return sb.ToString();
        }

        private static int HeadingLevel(string styleId)
        {
            if (string.IsNullOrEmpty(styleId)) return 0;
            string id = styleId.Replace(" ", "").Replace("-", "").ToLowerInvariant();
            if (id == "title" || id == "标题") return 1;
            if (id == "subtitle" || id == "副标题") return 2;
            Match m = Regex.Match(styleId, @"(?:Heading|heading|标题)\s*(\d)");
            if (m.Success) return Math.Max(1, Math.Min(6, int.Parse(m.Groups[1].Value)));
            if (id.StartsWith("heading")) return 1;
            return 0;
        }

        public static WordDocumentData ReadDocx(string path)
        {
            WordDocumentData result = new WordDocumentData();
            using (ZipArchive zip = OpenZip(path))
            {
                XDocument doc = LoadXml(zip, "word/document.xml");
                if (doc == null) throw new InvalidDataException("未找到 word/document.xml，可能不是有效的 DOCX 文件。");
                XElement body = doc.Root.Element(W + "body");
                if (body != null) WalkWordBlocks(body, result);
            }
            return result;
        }

        private static void WalkWordBlocks(XElement container, WordDocumentData result)
        {
            foreach (XElement el in container.Elements())
            {
                if (el.Name == W + "p")
                {
                    XElement pPr = el.Element(W + "pPr");
                    string style = pPr == null ? "" : Val(pPr.Element(W + "pStyle"));
                    string text = WordParagraphText(el).TrimEnd();
                    if (text.Trim().Length == 0) continue;
                    XElement numPr = pPr == null ? null : pPr.Element(W + "numPr");
                    int heading = HeadingLevel(style);
                    WordBlock b = new WordBlock(); b.Text = text;
                    if (heading > 0) { b.Type = WordBlockType.Heading; b.Level = heading; result.HeadingCount++; }
                    else if (numPr != null || style.IndexOf("List", StringComparison.OrdinalIgnoreCase) >= 0 || style.IndexOf("列表", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        b.Type = WordBlockType.ListItem;
                        int lv = 0;
                        XElement ilvl = numPr == null ? null : numPr.Element(W + "ilvl");
                        if (ilvl != null) int.TryParse((string)ilvl.Attribute(W + "val") ?? "0", out lv);
                        b.ListLevel = lv;
                    }
                    else b.Type = WordBlockType.Paragraph;
                    result.Blocks.Add(b);
                }
                else if (el.Name == W + "tbl")
                {
                    WordBlock b = new WordBlock(); b.Type = WordBlockType.Table;
                    foreach (XElement tr in el.Elements(W + "tr"))
                    {
                        List<string> row = new List<string>();
                        foreach (XElement tc in tr.Elements(W + "tc"))
                        {
                            List<string> paras = new List<string>();
                            foreach (XElement p in tc.Descendants(W + "p")) paras.Add(WordParagraphText(p).Trim());
                            row.Add(string.Join("\n", paras.Where(delegate(string s) { return s.Length > 0; }).ToArray()));
                        }
                        if (row.Count > 0 && row.Any(delegate(string s) { return s.Length > 0; })) b.Rows.Add(row);
                    }
                    if (b.Rows.Count > 0) result.Blocks.Add(b);
                }
                else if (el.Name == W + "sdt")
                {
                    XElement content = el.Element(W + "sdtContent");
                    if (content != null) WalkWordBlocks(content, result);
                }
            }
        }

        private static string Val(XElement e) { return e == null ? "" : (string)e.Attribute(W + "val") ?? ""; }

        /* ------------------------------------------------------------ XLSX */

        private static List<string> ReadSharedStrings(ZipArchive zip)
        {
            List<string> result = new List<string>();
            XDocument doc = LoadXml(zip, "xl/sharedStrings.xml");
            if (doc == null) return result;
            foreach (XElement si in doc.Root.Elements(S + "si"))
            {
                StringBuilder sb = new StringBuilder();
                foreach (XElement t in si.Descendants(S + "t")) sb.Append(t.Value);
                result.Add(sb.ToString());
            }
            return result;
        }

        private static HashSet<int> ReadDateStyles(ZipArchive zip)
        {
            HashSet<int> result = new HashSet<int>();
            XDocument doc = LoadXml(zip, "xl/styles.xml");
            if (doc == null) return result;
            Dictionary<int, string> formats = new Dictionary<int, string>();
            XElement numFmts = doc.Root.Element(S + "numFmts");
            if (numFmts != null)
            {
                foreach (XElement nf in numFmts.Elements(S + "numFmt"))
                {
                    int id; if (int.TryParse((string)nf.Attribute("numFmtId") ?? "", out id)) formats[id] = (string)nf.Attribute("formatCode") ?? "";
                }
            }
            XElement cellXfs = doc.Root.Element(S + "cellXfs");
            if (cellXfs == null) return result;
            int index = 0;
            foreach (XElement xf in cellXfs.Elements(S + "xf"))
            {
                int id; int.TryParse((string)xf.Attribute("numFmtId") ?? "", out id);
                bool isDate = (id >= 14 && id <= 22) || (id >= 45 && id <= 47);
                string code;
                if (!isDate && formats.TryGetValue(id, out code))
                {
                    string clean = Regex.Replace(code, "\"[^\"]*\"|\\[[^\\]]*\\]", "");
                    if (Regex.IsMatch(clean, "[ymdhs]", RegexOptions.IgnoreCase) && !Regex.IsMatch(clean, "^[#0.,%]+$")) isDate = true;
                }
                if (isDate) result.Add(index);
                index++;
            }
            return result;
        }

        private static int ColumnIndex(string cellRef)
        {
            if (string.IsNullOrEmpty(cellRef)) return -1;
            int col = 0;
            foreach (char c in cellRef)
            {
                if (c >= 'A' && c <= 'Z') col = col * 26 + (c - 'A' + 1);
                else if (c >= 'a' && c <= 'z') col = col * 26 + (c - 'a' + 1);
                else break;
            }
            return col - 1;
        }

        private static string ExcelCellValue(XElement c, List<string> shared, HashSet<int> dateStyles)
        {
            string type = (string)c.Attribute("t") ?? "n";
            string raw = "";
            if (type == "inlineStr") raw = string.Concat(c.Descendants(S + "t").Select(delegate(XElement t) { return t.Value; }));
            else
            {
                XElement v = c.Element(S + "v");
                raw = v == null ? "" : v.Value;
            }
            if (type == "s")
            {
                int idx; if (int.TryParse(raw, out idx) && idx >= 0 && idx < shared.Count) return shared[idx];
                return "";
            }
            if (type == "b") return raw == "1" ? "TRUE" : "FALSE";
            if (type == "str" || type == "e" || type == "inlineStr") return raw;
            double d;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
            {
                int style; int.TryParse((string)c.Attribute("s") ?? "", out style);
                if (dateStyles.Contains(style) && d > 0 && d < 2958466)
                {
                    try
                    {
                        DateTime dt = DateTime.FromOADate(d);
                        return d == Math.Floor(d) ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : dt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                    }
                    catch { }
                }
            }
            return raw;
        }

        public static List<SheetData> ReadWorkbook(string path)
        {
            string ext = FileClassifier.ExtOf(path);
            if (ext == "ods") return ReadOds(path);
            List<SheetData> sheets = new List<SheetData>();
            using (ZipArchive zip = OpenZip(path))
            {
                XDocument wb = LoadXml(zip, "xl/workbook.xml");
                if (wb == null) throw new InvalidDataException("未找到 xl/workbook.xml，可能不是有效的 Excel 工作簿。");
                Dictionary<string, string> rels = ReadRels(zip, "xl/_rels/workbook.xml.rels", "xl");
                List<string> shared = ReadSharedStrings(zip);
                HashSet<int> dateStyles = ReadDateStyles(zip);
                XElement sheetsEl = wb.Root.Element(S + "sheets");
                if (sheetsEl == null) return sheets;
                foreach (XElement sh in sheetsEl.Elements(S + "sheet"))
                {
                    string name = (string)sh.Attribute("name") ?? "Sheet";
                    string rid = (string)sh.Attribute(R + "id") ?? "";
                    string target;
                    if (!rels.TryGetValue(rid, out target)) continue;
                    XDocument sdoc = LoadXml(zip, target);
                    if (sdoc == null) continue;
                    SheetData sheet = new SheetData(); sheet.Name = name;
                    XElement sheetData = sdoc.Root.Element(S + "sheetData");
                    if (sheetData != null)
                    {
                        foreach (XElement row in sheetData.Elements(S + "row"))
                        {
                            if (sheet.Rows.Count >= MaxSheetRows) { sheet.Truncated = true; break; }
                            List<string> values = new List<string>();
                            int nextCol = 0;
                            foreach (XElement c in row.Elements(S + "c"))
                            {
                                string cellRef = (string)c.Attribute("r") ?? "";
                                int col = ColumnIndex(cellRef);
                                if (col < 0) col = nextCol;
                                nextCol = col + 1;
                                if (col >= MaxSheetCols) { sheet.Truncated = true; continue; }
                                while (values.Count <= col) values.Add("");
                                values[col] = ExcelCellValue(c, shared, dateStyles);
                            }
                            if (values.Count == 0) continue;
                            sheet.Rows.Add(values);
                            if (values.Count > sheet.ColumnCount) sheet.ColumnCount = values.Count;
                        }
                    }
                    for (int r = 0; r < sheet.Rows.Count; r++)
                    {
                        List<string> row = sheet.Rows[r];
                        while (row.Count < sheet.ColumnCount) row.Add("");
                    }
                    sheets.Add(sheet);
                }
            }
            return sheets;
        }

        private static string OdsCellText(XElement cell)
        {
            List<string> ps = new List<string>();
            foreach (XElement p in cell.Descendants(OText + "p"))
            {
                StringBuilder sb = new StringBuilder();
                foreach (XNode node in p.Nodes())
                {
                    if (node is XText) sb.Append(((XText)node).Value);
                    else if (node is XElement)
                    {
                        XElement e = (XElement)node;
                        if (e.Name == OText + "s") { int n; int.TryParse((string)e.Attribute(OText + "c") ?? "1", out n); sb.Append(' ', Math.Max(1, Math.Min(n, 64))); }
                        else sb.Append(e.Value);
                    }
                }
                ps.Add(sb.ToString());
            }
            if (ps.Count > 0) return string.Join("\n", ps.ToArray());
            string value = (string)cell.Attribute(OOffice + "value");
            if (!string.IsNullOrEmpty(value)) return value;
            value = (string)cell.Attribute(OOffice + "date-value");
            if (!string.IsNullOrEmpty(value)) return value;
            value = (string)cell.Attribute(OOffice + "boolean-value");
            if (!string.IsNullOrEmpty(value)) return value == "true" ? "TRUE" : "FALSE";
            return "";
        }

        private static List<SheetData> ReadOds(string path)
        {
            List<SheetData> sheets = new List<SheetData>();
            using (ZipArchive zip = OpenZip(path))
            {
                XDocument doc = LoadXml(zip, "content.xml");
                if (doc == null) throw new InvalidDataException("未找到 content.xml，可能不是有效的 ODS 文件。");
                XElement spreadsheet = doc.Descendants(OOffice + "spreadsheet").FirstOrDefault();
                if (spreadsheet == null) return sheets;
                foreach (XElement table in spreadsheet.Elements(OTable + "table"))
                {
                    SheetData sheet = new SheetData(); sheet.Name = (string)table.Attribute(OTable + "name") ?? "Sheet";
                    foreach (XElement rowEl in table.Elements(OTable + "table-row"))
                    {
                        int rowRepeat = ParseRepeat((string)rowEl.Attribute(OTable + "number-rows-repeated"));
                        List<string> row = new List<string>();
                        foreach (XElement cell in rowEl.Elements())
                        {
                            if (cell.Name != OTable + "table-cell" && cell.Name != OTable + "covered-table-cell") continue;
                            int colRepeat = ParseRepeat((string)cell.Attribute(OTable + "number-columns-repeated"));
                            string val = OdsCellText(cell);
                            for (int k = 0; k < colRepeat && row.Count < MaxSheetCols; k++) row.Add(val);
                            if (row.Count >= MaxSheetCols) { sheet.Truncated = true; break; }
                        }
                        int lastNonEmpty = row.Count - 1; while (lastNonEmpty >= 0 && row[lastNonEmpty].Length == 0) lastNonEmpty--;
                        if (lastNonEmpty < 0) { if (rowRepeat > 0 && sheet.Rows.Count > 0) { /* skip empty spacer rows, they add no data */ } continue; }
                        if (lastNonEmpty + 1 < row.Count) row.RemoveRange(lastNonEmpty + 1, row.Count - lastNonEmpty - 1);
                        for (int k = 0; k < Math.Min(rowRepeat, 100); k++)
                        {
                            if (sheet.Rows.Count >= MaxSheetRows) { sheet.Truncated = true; break; }
                            sheet.Rows.Add(new List<string>(row));
                        }
                        if (sheet.Rows.Count >= MaxSheetRows) break;
                    }
                    if (sheet.Rows.Count > 0) sheet.ColumnCount = sheet.Rows.Max(delegate(List<string> r) { return r.Count; });
                    for (int r = 0; r < sheet.Rows.Count; r++) while (sheet.Rows[r].Count < sheet.ColumnCount) sheet.Rows[r].Add("");
                    sheets.Add(sheet);
                }
            }
            return sheets;
        }

        private static int ParseRepeat(string raw)
        {
            int n; if (int.TryParse(raw ?? "", out n) && n > 0) return Math.Min(n, 1000);
            return 1;
        }

        /* ------------------------------------------------------------ PPTX */

        private static string DrawingParagraphs(XElement container)
        {
            List<string> lines = new List<string>();
            foreach (XElement p in container.Descendants(A + "p"))
            {
                StringBuilder sb = new StringBuilder();
                foreach (XElement node in p.Descendants())
                {
                    if (node.Name == A + "t") sb.Append(node.Value);
                    else if (node.Name == A + "br") sb.Append('\n');
                }
                if (sb.Length > 0) lines.Add(sb.ToString());
            }
            return string.Join("\n", lines.ToArray());
        }

        public static SlideDeckData ReadPptx(string path)
        {
            SlideDeckData deck = new SlideDeckData();
            using (ZipArchive zip = OpenZip(path))
            {
                XDocument pres = LoadXml(zip, "ppt/presentation.xml");
                if (pres == null) throw new InvalidDataException("未找到 ppt/presentation.xml，可能不是有效的 PPTX 文件。");
                Dictionary<string, string> rels = ReadRels(zip, "ppt/_rels/presentation.xml.rels", "ppt");
                XElement list = pres.Root.Element(P + "sldIdLst");
                if (list == null) return deck;
                int number = 1;
                foreach (XElement sldId in list.Elements(P + "sldId"))
                {
                    string rid = (string)sldId.Attribute(R + "id") ?? "";
                    string target;
                    if (!rels.TryGetValue(rid, out target)) { number++; continue; }
                    XDocument slideXml = LoadXml(zip, target);
                    SlideData slide = new SlideData();
                    if (slideXml != null)
                    {
                        string firstText = "";
                        foreach (XElement sp in slideXml.Descendants(P + "sp"))
                        {
                            XElement txBody = sp.Element(P + "txBody");
                            if (txBody == null) continue;
                            string text = DrawingParagraphs(txBody).Trim();
                            if (text.Length == 0) continue;
                            XElement ph = sp.Descendants(P + "ph").FirstOrDefault();
                            string phType = ph == null ? "" : (string)ph.Attribute("type") ?? "";
                            if (phType == "title" || phType == "ctrTitle")
                            {
                                if (slide.Title.Length == 0) slide.Title = text;
                            }
                            else
                            {
                                slide.Lines.Add(text);
                                if (firstText.Length == 0) firstText = text;
                            }
                        }
                        if (slide.Title.Length == 0) slide.Title = firstText.Length > 0 ? firstText : "幻灯片 " + number;
                        if (slide.Title == firstText && slide.Lines.Count > 0 && slide.Lines[0] == firstText) slide.Lines.RemoveAt(0);
                        // Notes slide (optional).
                        string slideDir = target.Contains("/") ? target.Substring(0, target.LastIndexOf('/') + 1) : "";
                        string file = target.Contains("/") ? target.Substring(target.LastIndexOf('/') + 1) : target;
                        string slideRels = slideDir + "_rels/" + file + ".rels";
                        Dictionary<string, string> srels = ReadSlideRels(zip, slideRels, slideDir.TrimEnd('/'));
                        XDocument notesDoc = LoadXml(zip, FindNotesTarget(zip, srels));
                        if (notesDoc != null) slide.Notes = DrawingParagraphs(notesDoc.Root).Trim();
                    }
                    else slide.Title = "幻灯片 " + number;
                    if (slide.Title.Length == 0) slide.Title = "幻灯片 " + number;
                    deck.Slides.Add(slide);
                    number++;
                }
            }
            return deck;
        }

        private static Dictionary<string, string> ReadSlideRels(ZipArchive zip, string relsPath, string baseDir)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            XDocument doc = LoadXml(zip, relsPath);
            if (doc == null) return map;
            foreach (XElement rel in doc.Root.Elements(RelPkg + "Relationship"))
            {
                string type = (string)rel.Attribute("Type") ?? "";
                if (!type.EndsWith("/notesSlide", StringComparison.OrdinalIgnoreCase)) continue;
                map["notes"] = ResolveTarget(baseDir, (string)rel.Attribute("Target") ?? "");
            }
            return map;
        }

        private static string FindNotesTarget(ZipArchive zip, Dictionary<string, string> rels)
        {
            string target;
            return rels.TryGetValue("notes", out target) ? target : "";
        }
    }
}
