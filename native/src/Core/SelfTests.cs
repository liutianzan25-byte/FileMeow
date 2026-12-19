using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace FileMeow.Core
{
    /// <summary>Headless checks for the format, history and encoding rules (FileMeow.exe --self-test report.txt).</summary>
    public static class SelfTests
    {
        private static StringBuilder log;
        private static int passed, failed;

        private static void Check(bool ok, string name, string detail)
        {
            string suffix = detail == null || detail.Length == 0 ? "" : "  :: " + detail;
            if (ok) { passed++; log.AppendLine("PASS  " + name + suffix); }
            else { failed++; log.AppendLine("FAIL  " + name + suffix); }
        }

        private static void Section(string title) { log.AppendLine(); log.AppendLine("## " + title); }

        public static int Run(string reportPath, string repoRoot)
        {
            log = new StringBuilder();
            passed = 0; failed = 0;
            log.AppendLine("FileMeow Native " + AppInfo.Version + " self-test");
            log.AppendLine("root=" + repoRoot);
            try { TestCore(); } catch (Exception ex) { failed++; log.AppendLine("FAIL  TestCore crashed: " + ex.GetType().FullName + " " + ex.Message); log.AppendLine(ex.StackTrace); }
            try { TestMarkdownAndCsv(); } catch (Exception ex) { failed++; log.AppendLine("FAIL  TestMarkdownAndCsv crashed: " + ex.GetType().FullName + " " + ex.Message); log.AppendLine(ex.StackTrace); }
            try { TestSamples(repoRoot); } catch (Exception ex) { failed++; log.AppendLine("FAIL  TestSamples crashed: " + ex.GetType().FullName + " " + ex.Message); log.AppendLine(ex.StackTrace); }
            log.AppendLine();
            log.AppendLine("RESULT passed=" + passed + " failed=" + failed);
            try { File.WriteAllText(reportPath, log.ToString(), new UTF8Encoding(false)); } catch { }
            try { Console.WriteLine(log.ToString()); } catch { }
            return failed == 0 ? 0 : 1;
        }

        private static void TestCore()
        {
            Section("RangeSpec & settings");
            Check(RangeSpec.Normalize(null, 3) == 3, "missing range falls back to default", "");
            Check(RangeSpec.Normalize("", 3) == 3, "empty string range falls back", "");
            Check(RangeSpec.Normalize(99, 3) == 30, "range is capped at 30 days", "");
            Check(RangeSpec.Normalize(-5, 3) == 0, "negative range becomes 0", "");
            Check(RangeSpec.RecentLabel(0) == "从不保留" && RangeSpec.RecentLabel(3) == "3 天" && RangeSpec.RecentLabel(7) == "一周" && RangeSpec.RecentLabel(14) == "两周" && RangeSpec.RecentLabel(30) == "一个月", "recent labels match 1.1.x", "");
            Check(RangeSpec.RestoreLabel(0) == "从不打开" && RangeSpec.RestoreLabel(1) == "1 天" && RangeSpec.RestoreLabel(3) == "3 天" && RangeSpec.RestoreLabel(7) == "一周" && RangeSpec.RestoreLabel(30) == "一个月", "history and restore ranges use the same wording without 内", "");

            AppSettings defaults = new AppSettings();
            Check(defaults.RecentDays == 3 && defaults.RestoreDays == 30 && defaults.Theme == "dark" && defaults.WordWrap, "default settings (3 days / 30 days / dark / wrap)", "");
            AppSettings parsed = AppSettings.FromDictionary(JsonUtil.ParseObject("{\"theme\":\"light\",\"recentDays\":\"7\",\"restoreDays\":0,\"fontSize\":99,\"wordWrap\":false}"));
            Check(parsed.Theme == "light" && parsed.RecentDays == 7 && parsed.RestoreDays == 0 && parsed.FontSize == 26 && !parsed.WordWrap, "settings parsed, clamped and normalised", "");

            Section("Config, history & session");
            string home = Path.Combine(Environment.CurrentDirectory, ".filemeow-selftest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(home);
            try
            {
                long day = AppStore.DayMs, now = AppStore.NowMs();
                Dictionary<string, object> root = new Dictionary<string, object>();
                List<object> rawRecent = new List<object>();
                rawRecent.Add(RecentDict("C:\\x\\old.txt", now - 20 * day));
                rawRecent.Add(RecentDict("C:\\x\\four.txt", now - 4 * day));
                rawRecent.Add(RecentDict("C:\\x\\two.txt", now - 2 * day));
                rawRecent.Add(RecentDict("C:\\x\\month-old.txt", now - 40 * day));
                root["recent"] = rawRecent;
                root["bookmarks"] = new List<object> { RecentDict("C:\\x\\fav.md", now - 1000) };
                root["settings"] = new Dictionary<string, object> { { "recentDays", 3 }, { "restoreDays", 30 }, { "theme", "dark" }, { "wordWrap", true } };
                root["keepMe"] = "unknown key survives";
                Directory.CreateDirectory(home);
                File.WriteAllText(Path.Combine(home, "config.json"), JsonUtil.Stringify(root, true), Encoding.UTF8);
                AppStore store = new AppStore(home);
                Check(store.Recents.Count == 3, "history store keeps entries up to the 30-day maximum, drops old ones", "count=" + store.Recents.Count);
                Check(store.VisibleRecents(now).Count == 1 && store.VisibleRecents(now)[0].Name == "two.txt", "3-day view hides 4-day-old entry", "");
                AppSettings wide = store.Settings.Clone(); wide.RecentDays = 14; store.ApplySettings(wide);
                Check(store.VisibleRecents(now).Count == 2, "widening the view range brings back stored entries", "");
                AppSettings off = store.Settings.Clone(); off.RecentDays = 0; store.ApplySettings(off);
                Check(store.Recents.Count == 0 && store.VisibleRecents(now).Count == 0, "从不保留 clears stored history immediately", "");
                store.RecordRecent("C:\\x\\never.txt", now);
                Check(store.Recents.Count == 0, "history disabled: new files are not recorded", "");
                AppSettings on = store.Settings.Clone(); on.RecentDays = 1; store.ApplySettings(on);
                store.RecordRecent("C:\\x\\new.txt", now);
                store.RecordRecent("c:\\x\\new.txt", now + 10);
                Check(store.Recents.Count == 1 && store.Recents[0].Path == "c:\\x\\new.txt", "record dedupes case-insensitively", "");
                Check(store.IsBookmark("C:\\x\\fav.md"), "bookmark migrated from 1.x config", "");
                string saved = File.ReadAllText(Path.Combine(home, "config.json"));
                Check(saved.Contains("keepMe") && saved.Contains("unknown key survives"), "unknown config keys are preserved", "");
                Check(saved.Contains("\"recent\"") && saved.Contains("\"bookmarks\"") && saved.Contains("\"restoreDays\""), "written config keeps 1.x key names", "");

                // session range semantics
                store.Settings.RestoreDays = 30;
                store.SaveSession(new string[] { "C:\\x\\a.txt", "C:\\x\\b.txt" }, "C:\\x\\b.txt", now - 2 * day);
                string active;
                List<string> restored = store.LoadRestorableSession(now, out active);
                Check(restored.Count == 0, "missing files are skipped when restoring a session", "count=" + restored.Count);
                store.SaveSession(new string[] { Path.Combine(home, "config.json") }, "", now - 2 * day);
                restored = store.LoadRestorableSession(now, out active);
                Check(restored.Count == 1, "session inside the restore range is restored", "");
                store.SaveSession(new string[] { Path.Combine(home, "config.json") }, "", now - 31 * day);
                Check(store.LoadRestorableSession(now, out active).Count == 0, "session older than 30 days is not restored", "");
                store.Settings.RestoreDays = 0;
                Check(store.LoadRestorableSession(now, out active).Count == 0, "从不打开 disables session restore", "");
                store.Settings.RestoreDays = 7;
                File.WriteAllText(store.SessionPath, "{\"files\":[\"" + Path.Combine(home, "config.json").Replace("\\", "\\\\") + "\"]}");
                Check(store.LoadRestorableSession(now, out active).Count == 1, "legacy session without savedAt is restored once", "");
                File.WriteAllText(store.SessionPath, "{\"savedAt\":0,\"files\":[\"" + Path.Combine(home, "config.json").Replace("\\", "\\\\") + "\"]}");
                Check(store.LoadRestorableSession(now, out active).Count == 0, "invalid savedAt is rejected", "");
                File.WriteAllText(store.SessionPath, "{\"savedAt\":" + now + ",\"files\":[\"" + Path.Combine(home, "config.json").Replace("\\", "\\\\") + "\"]}");
                Check(store.LoadRestorableSession(now, out active).Count == 1, "just-saved session is restorable", "");
                store.SaveSession(new string[] { Path.Combine(home, "config.json") }, "", now, 333, 0.57);
                int savedSidebar; double savedSplit;
                store.LoadLayoutState(out savedSidebar, out savedSplit);
                Check(savedSidebar == 333 && Math.Abs(savedSplit - 0.57) < 0.0001, "custom sidebar width and split ratio persist in the session", "sidebar=" + savedSidebar + "; split=" + savedSplit);
                File.WriteAllText(store.SessionPath, "{not json");
                store.LoadLayoutState(out savedSidebar, out savedSplit);
                Check(savedSidebar == 280 && Math.Abs(savedSplit - 0.46) < 0.0001, "broken layout state falls back to default widths", "sidebar=" + savedSidebar + "; split=" + savedSplit);
            }
            finally { try { Directory.Delete(home, true); } catch { } }

            Section("Encoding detection & roundtrip");
            string sample = "你好，FileMeow 👋\r\nline 2";
            byte[] utf8 = new UTF8Encoding(false).GetBytes(sample);
            TextEncodingInfo ei = EncodingDetector.Detect(utf8);
            Check(ei.Name == "UTF-8" && EncodingDetector.Decode(utf8, ei) == sample, "UTF-8 without BOM detected and decoded", ei.Name);
            byte[] bom = new byte[] { 0xEF, 0xBB, 0xBF }; byte[] utf8b = bom.Concat(utf8).ToArray();
            ei = EncodingDetector.Detect(utf8b);
            Check(ei.Name == "UTF-8 BOM" && EncodingDetector.Decode(utf8b, ei) == sample && EncodingDetector.Encode(sample, ei).SequenceEqual(utf8b), "UTF-8 BOM preserved byte-for-byte", ei.Name);
            UnicodeEncoding u16enc = new UnicodeEncoding(false, true);
            byte[] u16 = u16enc.GetPreamble().Concat(u16enc.GetBytes(sample)).ToArray();
            ei = EncodingDetector.Detect(u16);
            Check(ei.Name == "UTF-16 LE" && EncodingDetector.Decode(u16, ei) == sample && EncodingDetector.Encode(sample, ei).SequenceEqual(u16), "UTF-16 LE roundtrip", ei.Name);
            UnicodeEncoding u16beEnc = new UnicodeEncoding(true, true);
            byte[] u16be = u16beEnc.GetPreamble().Concat(u16beEnc.GetBytes(sample)).ToArray();
            ei = EncodingDetector.Detect(u16be);
            Check(ei.Name == "UTF-16 BE" && EncodingDetector.Decode(u16be, ei) == sample && EncodingDetector.Encode(sample, ei).SequenceEqual(u16be), "UTF-16 BE roundtrip", ei.Name);
            Encoding gb = Encoding.GetEncoding(54936);
            byte[] gbb = gb.GetBytes("中文编码测试");
            ei = EncodingDetector.Detect(gbb);
            Check(ei.Name == "GB18030" && EncodingDetector.Decode(gbb, ei) == "中文编码测试", "legacy Chinese encoding falls back to GB18030", ei.Name);
            Check(EncodingDetector.DetectNewline("a\r\nb\r\n") == "\r\n" && EncodingDetector.DetectNewline("a\nb") == "\n", "newline style detection", "");

            Section("JSON utility");
            object parsedJson = JsonUtil.Parse("{\"a\":1,\"b\":[\"x\",true,null],\"c\":1.5}");
            string round = JsonUtil.Stringify(parsedJson, true);
            Dictionary<string, object> back = JsonUtil.ParseObject(round);
            Check(back != null && JsonUtil.Int(back, "a", 0) == 1 && round.Contains("\"x\"") && round.Contains("null"), "JSON parse/write roundtrip", "");

            Section("File classification");
            Check(FileClassifier.ClassifyByExtension("a.md") == FileKind.Markdown && FileClassifier.ClassifyByExtension("a.CSV") == FileKind.Csv, "markdown/csv classified", "");
            Check(FileClassifier.ClassifyByExtension("a.docx") == FileKind.Word && FileClassifier.ClassifyByExtension("a.xlsx") == FileKind.Excel && FileClassifier.ClassifyByExtension("a.pptx") == FileKind.PowerPoint, "office types classified", "");
            Check(FileClassifier.ClassifyByExtension("a.bat") == FileKind.Text && FileClassifier.ClassifyByExtension("a.ps1") == FileKind.Text, "Windows script formats open as source text", "");
            Check(FileClassifier.ClassifyByExtension("a.zip") == FileKind.Archive && FileClassifier.ClassifyByExtension("a.png") == FileKind.Image && FileClassifier.ClassifyByExtension("a.pdf") == FileKind.Pdf, "archive/image/pdf classified", "");
        }

        private static Dictionary<string, object> RecentDict(string path, long at)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["path"] = path; d["name"] = Path.GetFileName(path); d["ext"] = Path.GetExtension(path).TrimStart('.'); d["at"] = at;
            return d;
        }

        private static void TestMarkdownAndCsv()
        {
            Section("Markdown parser");
            string md = "# Title\n\nHello **world**\n\n- one\n- two\n\n```python\nprint(1)\n```\n\n| A | B |\n| --- | --- |\n| 1 | 2 |\n\n> quote\n";
            List<MdBlock> blocks = MarkdownParser.Parse(md);
            Check(blocks.Count == 6, "parses heading/paragraph/list/code/table/quote", "blocks=" + blocks.Count);
            Check(blocks[0].Type == MdBlockType.Heading && blocks[0].Level == 1 && blocks[0].Text == "Title", "ATX heading", "");
            Check(blocks.Any(delegate(MdBlock b) { return b.Type == MdBlockType.List && b.Lines.Count == 2; }), "unordered list has two items", "");
            Check(blocks.Any(delegate(MdBlock b) { return b.Type == MdBlockType.Code && b.Text == "python" && b.Lines.Count == 1; }), "fenced code block", "");
            Check(blocks.Any(delegate(MdBlock b) { return b.Type == MdBlockType.Table && b.Rows.Count == 2 && b.Rows[0].Count == 2; }), "GFM table rows", "");
            List<OutlineItem> outline = MarkdownParser.Outline("# A\n\n```\n# not a heading\n```\n## B\n");
            Check(outline.Count == 2 && outline[0].Text == "A" && outline[1].Level == 2 && outline[1].Line == 6, "outline skips headings inside code fences", "count=" + outline.Count);
            Check(MarkdownParser.StripInline("**bold** and [`code`](x)") == "bold and code", "inline markers stripped for outline", "");

            Section("CSV codec");
            string csv = "name,note\r\n\"Alice, A\",\"line 1\nline \"\"2\"\"\"\r\nBob,plain";
            List<List<string>> rows = CsvCodec.Parse(csv, ',');
            Check(rows.Count == 3 && rows[1].Count == 2 && rows[1][0] == "Alice, A" && rows[1][1] == "line 1\nline \"2\"", "quoted cells, embedded newline and doubled quotes", "");
            List<List<string>> round = CsvCodec.Parse(CsvCodec.Format(rows, ','), ',');
            Check(round.Count == rows.Count && round[1][1] == rows[1][1], "CSV format/parse roundtrip", "");
            Check(CsvCodec.DetectDelimiter("a\tb\tc\n1\t2\t3", "txt") == '\t' && CsvCodec.DetectDelimiter("a;b;c\n1;2;3", "csv") == ';', "delimiter detection", "");
        }

        private static void TestSamples(string root)
        {
            Section("Office extractors (real samples)");
            string samples = Path.Combine(root, "samples");
            if (!Directory.Exists(samples)) { Check(false, "samples directory present", samples); return; }

            string docx = Path.Combine(samples, "产品说明.docx");
            if (File.Exists(docx))
            {
                WordDocumentData doc = OfficeFormats.ReadDocx(docx);
                int headings = doc.Blocks.Count(delegate(WordBlock b) { return b.Type == WordBlockType.Heading; });
                int tables = doc.Blocks.Count(delegate(WordBlock b) { return b.Type == WordBlockType.Table; });
                Check(doc.Blocks.Count >= 3 && headings >= 1 && tables >= 1, "DOCX: headings, paragraphs and a table extracted", "blocks=" + doc.Blocks.Count + " headings=" + headings + " tables=" + tables);
            }
            else Check(false, "DOCX sample exists", docx);

            string xlsx = Path.Combine(samples, "经营报表.xlsx");
            if (File.Exists(xlsx))
            {
                List<SheetData> sheets = OfficeFormats.ReadWorkbook(xlsx);
                Check(sheets.Count >= 1 && sheets[0].Rows.Count >= 2 && sheets[0].ColumnCount >= 2, "XLSX: sheets, rows and columns extracted", "sheets=" + sheets.Count + " rows=" + (sheets.Count > 0 ? sheets[0].Rows.Count : 0));
            }
            else Check(false, "XLSX sample exists", xlsx);

            string pptx = Path.Combine(samples, "产品演示.pptx");
            if (File.Exists(pptx))
            {
                SlideDeckData deck = OfficeFormats.ReadPptx(pptx);
                Check(deck.Slides.Count >= 1 && deck.Slides.Any(delegate(SlideData s) { return s.Title.Length > 0 && (s.Lines.Count > 0 || s.Notes.Length > 0); }), "PPTX: slides, titles and body text extracted", "slides=" + deck.Slides.Count);
            }
            else Check(false, "PPTX sample exists", pptx);

            string zip = Path.Combine(samples, "打包样本.zip");
            if (File.Exists(zip))
            {
                ArchiveListing list = ArchiveFormats.ReadListing(zip);
                Check(list.Entries.Count >= 2, "ZIP listing returns entries", "entries=" + list.Entries.Count);
                ArchiveEntryInfo text = list.Entries.FirstOrDefault(delegate(ArchiveEntryInfo e) { return !e.IsDirectory && (e.Name.EndsWith(".txt") || e.Name.EndsWith(".md")); });
                if (text != null)
                {
                    bool trunc;
                    byte[] bytes = ArchiveFormats.ReadEntryBytes(zip, text, 65536, out trunc);
                    Check(bytes.Length > 0, "ZIP entry can be read for in-archive preview", "bytes=" + bytes.Length);
                }
                else Check(list.Entries.Any(delegate(ArchiveEntryInfo e) { return !e.IsDirectory; }), "ZIP has file entries", "");
            }
            else Check(false, "ZIP sample exists", zip);
        }
    }
}
