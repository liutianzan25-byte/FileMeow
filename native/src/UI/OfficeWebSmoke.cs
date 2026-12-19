using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    /// <summary>
    /// End-to-end check of the in-tab WebView2 Office integration:
    /// FileMeow.exe --office-test &lt;outDir&gt; &lt;repoRoot&gt;
    /// It is only compiled into the app and runs on explicit request, like UI smoke.
    /// </summary>
    internal static class OfficeWebTestRunner
    {
        private static string outDir;
        private static StringBuilder log;
        private static MainForm form;
        private static int passed, failed;
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] private static extern uint GetDpiForSystem();

        private static void L(string s)
        {
            log.AppendLine(s);
            try { File.WriteAllText(Path.Combine(outDir, "office-web-test.log"), log.ToString(), new UTF8Encoding(false)); } catch { }
        }

        private static void Check(bool ok, string name, string detail)
        {
            if (ok) { passed++; L("PASS " + name + (detail == null || detail.Length == 0 ? "" : " :: " + detail)); }
            else { failed++; L("FAIL " + name + " :: " + (detail ?? "")); }
        }

        private static void Pump(int ms)
        {
            DateTime until = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < until) { Application.DoEvents(); Thread.Sleep(35); }
        }

        private static bool WaitFor(Func<bool> condition, int ms)
        {
            DateTime until = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < until)
            {
                Application.DoEvents();
                if (condition()) return true;
                Thread.Sleep(45);
            }
            Application.DoEvents();
            return condition();
        }

        private static string RawEval(OfficeWebDocumentView view, string script)
        {
            if (view == null) return null;
            return view.TestExecute(script, 4000);
        }

        private static string EvalString(OfficeWebDocumentView view, string script)
        {
            string raw = RawEval(view, script);
            if (raw == null || raw == "null" || raw == "undefined") return null;
            try { return Json.Deserialize<string>(raw); }
            catch { return raw; }
        }

        private static void Shot(string name)
        {
            try
            {
                Application.DoEvents(); Thread.Sleep(180); Application.DoEvents();
                Rectangle physical = form.Bounds;
                int pw = Math.Max(1, physical.Width);
                int ph = Math.Max(1, physical.Height);
                using (Bitmap full = new Bitmap(pw, ph))
                {
                    using (Graphics g = Graphics.FromImage(full))
                        g.CopyFromScreen(physical.X, physical.Y, 0, 0, new Size(pw, ph), CopyPixelOperation.SourceCopy);
                    try { full.Save(Path.Combine(outDir, name + "-full.png"), ImageFormat.Png); } catch { }
                    using (Bitmap small = new Bitmap(UiDpi.Lp(pw), UiDpi.Lp(ph)))
                    {
                        using (Graphics g = Graphics.FromImage(small))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                            g.DrawImage(full, new Rectangle(0, 0, small.Width, small.Height));
                        }
                        small.Save(Path.Combine(outDir, name + ".png"), ImageFormat.Png);
                    }
                }
                L("SHOT " + name);
            }
            catch (Exception ex) { L("SHOT FAILED " + name + " " + ex.Message); }
        }

        private static object GetField(object obj, string name)
        {
            if (obj == null) return null;
            System.Reflection.FieldInfo f = obj.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            return f == null ? null : f.GetValue(obj);
        }

        private static int CountZipEntries(string path, string regex)
        {
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(path))
                {
                    int n = 0;
                    System.Text.RegularExpressions.Regex re = new System.Text.RegularExpressions.Regex(regex, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    foreach (ZipArchiveEntry entry in zip.Entries) if (re.IsMatch(entry.FullName)) n++;
                    return n;
                }
            }
            catch { return -1; }
        }

        private static bool ZipContainsText(string path, string phrase)
        {
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(path))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (!entry.FullName.StartsWith("xl/", StringComparison.OrdinalIgnoreCase) && !entry.FullName.StartsWith("ppt/", StringComparison.OrdinalIgnoreCase)) continue;
                        if (entry.Length > 40 * 1024 * 1024) continue;
                        using (Stream s = entry.Open())
                        using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                        {
                            string text = r.ReadToEnd();
                            if (text.IndexOf(phrase, StringComparison.Ordinal) >= 0) return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        public static int Run(string directory, string repoRoot)
        {
            outDir = Path.GetFullPath(directory);
            Directory.CreateDirectory(outDir);
            log = new StringBuilder();
            passed = 0; failed = 0;
            L("FileMeow in-tab WebView2 Office test; home=" + Environment.GetEnvironmentVariable("FILEMEOW_HOME") + "; root=" + repoRoot);
            L("WebView2 runtime=" + OfficeWebHost.RuntimeVersion() + "; assets=" + (OfficeWebHost.FindRoot() ?? "missing"));
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                form = new MainForm(new string[0]);
                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(area.X + 6, area.Y + 6);
                form.Size = new Size(area.Width - 12, area.Height - 12);
                form.Show(); Pump(800);
                form.TopMost = true; form.Activate(); Pump(300);

                string samples = Path.Combine(repoRoot, "samples");
                string work = Path.Combine(outDir, "work");
                Directory.CreateDirectory(work);

                // ---- Excel: full Univer editor hosted by the Node sidecar ----
                string excelPath = Path.Combine(work, "edit-me.xlsx");
                File.Copy(Path.Combine(samples, "经营报表.xlsx"), excelPath, true);
                form.TestOpenFiles(new string[] { excelPath });
                bool excelReady = WaitFor(delegate { OfficeWebDocumentView v = form.TestActiveOfficeWeb; return v != null && v.IsReady && v.IsEditableEngine; }, 30000);
                OfficeWebDocumentView excel = form.TestActiveOfficeWeb;
                Check(excelReady && excel != null && excel.EngineKind == "sheets", "Excel opens in the full in-tab WebView2 Univer editor", excel == null ? "no web view" : (excel.IsReady ? "ready" : excel.ErrorText));
                if (excelReady && excel != null)
                {
                    string probe = EvalString(excel,
                        "(function(){try{var api=window.__fpUniverApi&&window.__fpUniverApi();var wb=api&&api.getActiveWorkbook();var ws=wb&&wb.getActiveSheet();"
                        + "return (window.__fpLite||'')+'|'+(wb?wb.getSheets().length:0)+'|'+(ws?ws.getSheetName():'')+'|'+(ws?String(ws.getRange('C2').getValue()):'');}catch(e){return 'ERR '+e.message;}})()");
                    Check(probe != null && probe.StartsWith("sheets|2|", StringComparison.Ordinal) && probe.IndexOf("128.4", StringComparison.Ordinal) >= 0,
                        "Excel editor loads the real workbook, compact toolbar and Univer API", probe);
                    Check((EvalString(excel, "(document.querySelector('#fp-office-bar')?.innerText||'')") ?? "").IndexOf("null", StringComparison.OrdinalIgnoreCase) < 0,
                        "Excel editor toolbar has no literal null labels", "");
                    Shot("01-excel-editor");

                    long excelBefore = File.GetLastWriteTimeUtc(excelPath).Ticks;
                    string editStart = EvalString(excel,
                        "(function(){try{var api=window.__fpUniverApi();var wb=api.getActiveWorkbook();var ws=wb.getActiveSheet();"
                        + "window.__smokeExcelEdit='pending';ws.getRange('B2').setValue('FileMeow Excel 编辑验证').then(function(){window.__smokeExcelEdit='done';},function(e){window.__smokeExcelEdit='ERR '+e.message;});"
                        + "return 'started';}catch(e){return 'ERR '+e.message;}})()");
                    bool excelDirty = WaitFor(delegate { excel.SyncDirtyFromPage(); return form.TestActiveDirty; }, 5000);
                    WaitFor(delegate { return EvalString(excel, "String(window.__smokeExcelEdit||'')") == "done"; }, 5000);
                    string editedValue = EvalString(excel, "String(window.__fpUniverApi().getActiveWorkbook().getActiveSheet().getRange('B2').getValue())");
                    Check(editedValue == "FileMeow Excel 编辑验证" && excelDirty, "editing an Excel cell marks the native tab dirty", "start=" + editStart + "; value=" + editedValue + "; dirty=" + form.TestActiveDirty);
                    Shot("02-excel-editor-dirty");
                    bool excelSaved = form.TestSaveActive();
                    Pump(600);
                    Check(excelSaved && File.GetLastWriteTimeUtc(excelPath).Ticks > excelBefore && new FileInfo(excelPath).Length != new FileInfo(Path.Combine(samples, "经营报表.xlsx")).Length,
                        "native Save writes the edited Excel workbook to disk", "saved=" + excelSaved + "; mtime=" + (File.GetLastWriteTimeUtc(excelPath).Ticks > excelBefore));
                    Check(!form.TestActiveDirty && ZipContainsText(excelPath, "FileMeow Excel 编辑验证"),
                        "saved XLSX is a valid archive containing the edited cell", "dirty=" + form.TestActiveDirty);
                    Pump(1400);
                    Check(ReferenceEquals(form.TestActiveOfficeWeb, excel) && excel.IsReady && !excel.HasFailed,
                        "Excel save does not trigger a false external-change reload", form.TestActiveOfficeWeb == null ? "view replaced" : "same view");
                    Shot("03-excel-editor-saved");
                }

                // ---- PowerPoint: full slides editor with canvas / media / save ----
                string pptPath = Path.Combine(work, "edit-me.pptx");
                File.Copy(Path.Combine(samples, "产品演示.pptx"), pptPath, true);
                form.TestOpenFiles(new string[] { pptPath });
                bool pptReady = WaitFor(delegate { OfficeWebDocumentView v = form.TestActiveOfficeWeb; return v != null && v.IsReady && v.IsEditableEngine; }, 30000);
                OfficeWebDocumentView ppt = form.TestActiveOfficeWeb;
                Check(pptReady && ppt != null && ppt.EngineKind == "slides", "PowerPoint opens in the full in-tab WebView2 slides editor", ppt == null ? "no web view" : (ppt.IsReady ? "ready" : ppt.ErrorText));
                if (pptReady && ppt != null)
                {
                    string probe = EvalString(ppt,
                        "(function(){return (window.__fpLite||'')+'|'+(typeof window.slidesApi)+'|'+(typeof (window.slidesApi&&window.slidesApi.addBlankSlide))+'|'+(typeof (window.slidesApi&&window.slidesApi.save));})()");
                    Check(probe == "slides|object|function|function", "PowerPoint editor loads the compact toolbar and editing API", probe);
                    EvalString(ppt, "(function(){window.__smokeSlides='pending';window.slidesApi.getRenderSlides().then(function(a){window.__smokeSlides=String(a?a.length:-1);},function(e){window.__smokeSlides='ERR '+e.message;});return 'started';})()");
                    string slideCount = null;
                    WaitFor(delegate { slideCount = EvalString(ppt, "String(window.__smokeSlides||'')"); return slideCount != "pending" && !string.IsNullOrEmpty(slideCount); }, 5000);
                    Check(slideCount == "3", "PowerPoint editor loads all three slides", "slides=" + slideCount);
                    string mediaLoaded = EvalString(ppt, "String(performance.getEntriesByType('resource').some(function(e){return e.name.indexOf('/api/office/media')>=0&&e.responseStatus===200;}))");
                    Check(mediaLoaded == "true", "PowerPoint embedded picture media loads through the edit host", "media=" + mediaLoaded);
                    Shot("04-powerpoint-editor");

                    long pptBefore = File.GetLastWriteTimeUtc(pptPath).Ticks;
                    EvalString(ppt,
                        "(function(){try{window.__smokeEditText='pending';window.slidesApi.editText({slideIndex:0,sourceId:'sp_0',paragraphs:[{runs:[{text:'FileMeow 演示文稿示例（已编辑）',srcRun:0}],srcPara:0}]}).then(function(r){"
                        + "var n=r&&r.nodes.filter(function(x){return x.type==='text'&&x.sourceId==='sp_0'})[0];window.__smokeEditText=n?n.text.lines.map(function(l){return l.runs.map(function(q){return q.text}).join('')}).join('|'):'null';},function(e){window.__smokeEditText='ERR '+e.message;});return 'started';}catch(e){window.__smokeEditText='ERR '+e.message;return 'ERR '+e.message;}})()");
                    string newTitle = null;
                    WaitFor(delegate { newTitle = EvalString(ppt, "String(window.__smokeEditText||'')"); return newTitle != "pending" && !string.IsNullOrEmpty(newTitle); }, 6000);
                    Check(newTitle != null && newTitle.IndexOf("已编辑", StringComparison.Ordinal) >= 0, "editing PowerPoint text updates the live slide", "title=" + newTitle);
                    EvalString(ppt,
                        "(function(){try{window.__smokeAddSlide='pending';window.slidesApi.addBlankSlide({sourceIndex:0,fitWidthPx:1280,before:false}).then(function(r){window.__smokeAddSlide=r?('index:'+r.index):'null';},function(e){window.__smokeAddSlide='ERR '+e.message;});return 'started';}catch(e){window.__smokeAddSlide='ERR '+e.message;return 'ERR '+e.message;}})()");
                    string added = null;
                    WaitFor(delegate { added = EvalString(ppt, "String(window.__smokeAddSlide||'')"); return added != "pending" && !string.IsNullOrEmpty(added); }, 6000);
                    bool pptDirty = WaitFor(delegate { ppt.SyncDirtyFromPage(); return form.TestActiveDirty; }, 5000);
                    Check(added == "index:1" && pptDirty, "adding a PowerPoint slide marks the native tab dirty", "result=" + added + "; dirty=" + form.TestActiveDirty);
                    Shot("05-powerpoint-editor-dirty");
                    bool pptSaved = form.TestSaveActive();
                    Pump(700);
                    Check(pptSaved && File.GetLastWriteTimeUtc(pptPath).Ticks > pptBefore && CountZipEntries(pptPath, "^ppt/slides/slide[0-9]+\\.xml$") == 4,
                        "native Save writes the new slide into the PPTX archive", "saved=" + pptSaved + "; slides=" + CountZipEntries(pptPath, "^ppt/slides/slide[0-9]+\\.xml$"));
                    Check(ZipContainsText(pptPath, "已编辑"), "saved PPTX contains the edited slide title text", "");
                    Check(!form.TestActiveDirty, "PowerPoint dirty indicator clears after save", "dirty=" + form.TestActiveDirty);
                    Pump(1400);
                    Check(ReferenceEquals(form.TestActiveOfficeWeb, ppt) && ppt.IsReady && !ppt.HasFailed,
                        "PowerPoint save does not trigger a false external-change reload", form.TestActiveOfficeWeb == null ? "view replaced" : "same view");
                    Shot("06-powerpoint-editor-saved");
                }

                // ---- Word: full GenOffice editor + bridge + save round-trip ----
                string wordPath = Path.Combine(work, "edit-me.docx");
                File.Copy(Path.Combine(samples, "产品说明.docx"), wordPath, true);
                long originalLength = new FileInfo(wordPath).Length;
                form.TestOpenFiles(new string[] { wordPath });
                bool wordReady = WaitFor(delegate { OfficeWebDocumentView v = form.TestActiveOfficeWeb; return v != null && v.IsReady; }, 30000);
                OfficeWebDocumentView word = form.TestActiveOfficeWeb;
                Check(wordReady && word != null && word.IsEditableEngine, "Word opens in the in-tab WebView2 GenOffice editor", word == null ? "no web view" : (word.IsReady ? "ready" : word.ErrorText));
                if (wordReady && word != null)
                {
                    string lite = EvalString(word, "(window.__fpLite||'')+'|'+(typeof window.__fpSave)+'|'+(typeof window.__fpDocHash)");
                    Check(lite != null && lite.StartsWith("word|function|function", StringComparison.Ordinal), "Word bridge, compact toolbar and dirty signature are live", lite);
                    string editorProbe = EvalString(word, "(function(){try{var e=window.__aidocs&&window.__aidocs.editor;return e?('commands:'+(!!(e.commands&&e.commands.insertContent))+'|chain:'+(!!e.chain)):'no-editor';}catch(x){return 'err:'+x.message;}})()");
                    L("INFO editor probe: " + (editorProbe ?? "(null)"));
                    Shot("07-word-webview");
                    string officePrintDir = Path.Combine(outDir, "print-pdf"); Directory.CreateDirectory(officePrintDir);
                    string oldOfficePrintDir = Environment.GetEnvironmentVariable("FILEMEOW_PRINT_PDF_DIR");
                    Environment.SetEnvironmentVariable("FILEMEOW_PRINT_PDF_DIR", officePrintDir);
                    form.TestPrintActive();
                    WaitFor(delegate { return Directory.GetFiles(officePrintDir, "print-office-word-*.pdf.ok").Length > 0; }, 20000);
                    string[] officePrinted = Directory.GetFiles(officePrintDir, "print-office-word-*.pdf");
                    bool officePrintedOk = false;
                    if (officePrinted.Length > 0) { try { byte[] ph = File.ReadAllBytes(officePrinted[0]); officePrintedOk = ph.Length > 2000 && Encoding.ASCII.GetString(ph, 0, 5) == "%PDF-" && File.Exists(officePrinted[0] + ".ok"); } catch { } }
                    Check(officePrintedOk, "print button renders the live WebView2 Office page through WebView2 print settings", officePrinted.Length == 0 ? "no Office print PDF" : officePrinted[0] + " size=" + new FileInfo(officePrinted[0]).Length);
                    Environment.SetEnvironmentVariable("FILEMEOW_PRINT_PDF_DIR", oldOfficePrintDir);

                    long beforeMtime = File.GetLastWriteTimeUtc(wordPath).Ticks;
                    // Insert real text through the editor's Tiptap command API (not by
                    // patching the document file behind the engine's back).
                    string editResult = EvalString(word,
                        "(function(){try{var e=window.__aidocs&&window.__aidocs.editor;if(!e)return 'no-editor';"
                        + "if(!e.commands||!e.commands.insertContent)return 'no-command';"
                        + "e.chain().focus('end').insertContent('FileMeow WebView 编辑验证').run();"
                        + "return 'edited|'+window.__fpDocHash();}catch(x){return 'err:'+x.message;}})()");
                    L("INFO edit result: " + (editResult ?? "(null)"));
                    Pump(1500);
                    word.SyncDirtyFromPage();
                    Pump(400);
                    Check(form.TestActiveDirty, "typing in the Word WebView marks the native tab dirty", "dirty=" + form.TestActiveDirty + "; result=" + editResult);
                    Shot("08-word-webview-dirty");
                    bool saved = form.TestSaveActive();
                    Pump(400);
                    bool diskChanged = File.GetLastWriteTimeUtc(wordPath).Ticks > beforeMtime && new FileInfo(wordPath).Length != originalLength;
                    string savedText = "";
                    try
                    {
                        WordDocumentData savedDoc = OfficeFormats.ReadDocx(wordPath);
                        foreach (WordBlock b in savedDoc.Blocks) { if (b.Text != null) savedText += b.Text + "\n"; if (b.Rows != null) foreach (List<string> row in b.Rows) savedText += string.Join(" ", row.ToArray()) + "\n"; }
                    }
                    catch (Exception ex) { savedText = "READ ERROR: " + ex.Message; }
                    Check(saved && diskChanged, "Ctrl+S path saves the edited Word document back to disk", "saved=" + saved + "; changed=" + diskChanged + "; text=" + savedText.Replace("\r", " ").Replace("\n", " ")
                    );
                    Check(savedText.IndexOf("FileMeow WebView 编辑验证", StringComparison.Ordinal) >= 0, "saved DOCX is valid and contains the inserted text", savedText.Replace("\r", " ").Replace("\n", " ").Substring(0, Math.Min(300, savedText.Length)));
                    Check(!form.TestActiveDirty, "dirty indicator clears after successful save", "dirty=" + form.TestActiveDirty);
                    Shot("09-word-webview-saved");

                    string hook = EvalString(word, "String(!!window.__filemeowNativeSaveHook)");
                    Check(hook == "true", "in-page Word save is hooked for native dirty tracking", "hook=" + hook);
                    long beforeToolbarSave = File.GetLastWriteTimeUtc(wordPath).Ticks;
                    string edit2 = EvalString(word,
                        "(function(){try{var e=window.__aidocs&&window.__aidocs.editor;if(!e)return 'no-editor';"
                        + "e.chain().focus('end').insertContent(' 页内保存验证').run();return 'edited2';}catch(x){return 'err:'+x.message;}})()");
                    Pump(1500); word.SyncDirtyFromPage(); Pump(400);
                    Check(form.TestActiveDirty, "second edit marks the native tab dirty", edit2 + "; dirty=" + form.TestActiveDirty);
                    string clickResult = EvalString(word, "(function(){var b=document.querySelector('#fp-office-bar [data-fp=\"save\"]');if(!b)return 'no-button';b.click();return 'clicked';})()");
                    bool inPageSaved = WaitFor(delegate
                    {
                        word.SyncDirtyFromPage();
                        return !form.TestActiveDirty && File.GetLastWriteTimeUtc(wordPath).Ticks > beforeToolbarSave;
                    }, 8000);
                    Check(inPageSaved && clickResult == "clicked", "in-page Word toolbar save clears native dirty state", "click=" + clickResult + "; saved=" + inPageSaved + "; dirty=" + form.TestActiveDirty);
                    string savedAgain = "";
                    try { WordDocumentData d2 = OfficeFormats.ReadDocx(wordPath); foreach (WordBlock b in d2.Blocks) if (b.Text != null) savedAgain += b.Text; }
                    catch { }
                    Check(savedAgain.IndexOf("页内保存验证", StringComparison.Ordinal) >= 0, "in-page toolbar save writes the document to disk", "");

                    // Keep the live editor alive while switching away and back.
                    form.TestSelectTab(0); Pump(500); // Excel
                    form.TestSelectTab(2); Pump(500); // Word stays alive
                    Check(form.TestActiveTitle == "edit-me.docx" && form.TestActiveOfficeWeb == word && word.IsReady, "switching tabs keeps the live Word WebView alive", form.TestActiveTitle);

                    // The Office trio uses only the in-tab WebView2 bridge now:
                    // there is neither a native renderer nor a native fallback.
                    Check(form.TestActiveView.GetModes() == null, "Office tabs no longer expose a native/WebView renderer switch", form.TestActiveView.GetModes() == null ? "none" : form.TestActiveView.GetModes().Count + " legacy modes");
                    form.TestSetMode("native"); Pump(250);
                    Check(ReferenceEquals(form.TestActiveOfficeWeb, word) && word.IsReady, "Office documents stay in the live WebView2 bridge even if native mode is requested", form.TestActiveOfficeWeb == null ? "no web view" : "same=" + ReferenceEquals(form.TestActiveOfficeWeb, word));
                    Shot("10-word-webview-remains");

                    // Theme propagation to the rich preview page.
                    form.TestSelectTab(1); Pump(450);
                    OfficeWebDocumentView pptAgain = form.TestActiveOfficeWeb;
                    form.TestApplySetting("theme", "light"); Pump(650);
                    string light = pptAgain == null ? null : EvalString(pptAgain, "document.documentElement.dataset.theme||''");
                    Check(light == "light", "native theme toggle drives the PowerPoint editor page", "theme=" + light);
                    Shot("12-powerpoint-light-theme");
                    form.TestApplySetting("theme", "dark"); Pump(450);
                }

                form.TestForceClose();
                Pump(300);
                Check(form.IsDisposed, "Office WebView test form closes cleanly", "");
            }
            catch (Exception ex)
            {
                failed++; L("EXCEPTION " + ex.GetType().FullName + ": " + ex.Message); L(ex.StackTrace ?? "");
                try { if (form != null && !form.IsDisposed) Shot("99-failure"); } catch { }
            }
            L("RESULT passed=" + passed + " failed=" + failed);
            try { File.WriteAllText(Path.Combine(outDir, "result.txt"), (failed == 0 ? "PASS" : "FAIL") + " passed=" + passed + " failed=" + failed + "\r\n", new UTF8Encoding(false)); } catch { }
            return failed == 0 ? 0 : 1;
        }
    }
}
