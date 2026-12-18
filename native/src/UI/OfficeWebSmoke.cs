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
                IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
                uint dpi = 96;
                try { dpi = GetDpiForSystem(); } catch { }
                SetThreadDpiAwarenessContext(old);
                float scale = dpi / 96f; if (scale < 1f) scale = 1f;
                Rectangle logical = form.Bounds;
                int pw = Math.Max(1, (int)Math.Round(logical.Width * scale));
                int ph = Math.Max(1, (int)Math.Round(logical.Height * scale));
                using (Bitmap full = new Bitmap(pw, ph))
                {
                    using (Graphics g = Graphics.FromImage(full))
                        g.CopyFromScreen((int)Math.Round(logical.X * scale), (int)Math.Round(logical.Y * scale), 0, 0, new Size(pw, ph), CopyPixelOperation.SourceCopy);
                    using (Bitmap small = new Bitmap(logical.Width, logical.Height))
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

        public static int Run(string directory, string repoRoot)
        {
            Environment.SetEnvironmentVariable("FILEMEOW_OFFICE_AUTO", "1");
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

                // ---- Excel: original FileMeow rich preview in the native tab ----
                form.TestOpenFiles(new string[] { Path.Combine(samples, "经营报表.xlsx") });
                bool excelReady = WaitFor(delegate { OfficeWebDocumentView v = form.TestActiveOfficeWeb; return v != null && v.IsReady; }, 20000);
                OfficeWebDocumentView excel = form.TestActiveOfficeWeb;
                Check(excelReady && excel != null && excel.EngineKind == "sheets", "Excel opens in an in-tab WebView2 rich preview", excel == null ? "no web view" : (excel.IsReady ? "ready" : excel.ErrorText));
                if (excelReady && excel != null)
                {
                    string rows = EvalString(excel, "String(document.querySelectorAll('.grid-table tbody tr').length)");
                    string cell = EvalString(excel, "(document.querySelector('.grid-table tbody tr td:nth-child(4)')||{}).textContent||''");
                    string bar = EvalString(excel, "(document.querySelector('.grid-toolbar')||{}).innerText||''");
                    string tabs = EvalString(excel, "String(document.querySelectorAll('.sheet-tab').length)");
                    Check(rows == "8", "Excel preview renders all data rows", "rows=" + rows);
                    Check(cell.IndexOf("128.4", StringComparison.Ordinal) >= 0, "Excel preview shows real cell values", "cell=" + cell);
                    Check(tabs == "2", "Excel preview exposes both worksheets", "tabs=" + tabs);
                    Check(bar.IndexOf("null", StringComparison.OrdinalIgnoreCase) < 0, "Excel preview toolbar has no literal null labels", bar.Replace("\r", " ").Replace("\n", " "));
                    Shot("01-excel-webview");
                }

                // ---- PowerPoint: rich slide-card preview ----
                form.TestOpenFiles(new string[] { Path.Combine(samples, "产品演示.pptx") });
                bool pptReady = WaitFor(delegate { OfficeWebDocumentView v = form.TestActiveOfficeWeb; return v != null && v.IsReady; }, 20000);
                OfficeWebDocumentView ppt = form.TestActiveOfficeWeb;
                Check(pptReady && ppt != null && ppt.EngineKind == "slides", "PowerPoint opens in an in-tab WebView2 rich preview", ppt == null ? "no web view" : (ppt.IsReady ? "ready" : ppt.ErrorText));
                if (pptReady && ppt != null)
                {
                    string slides = EvalString(ppt, "String(document.querySelectorAll('.slide-card').length)");
                    string title = EvalString(ppt, "(document.querySelector('.slide-title')||{}).textContent||''");
                    string text = EvalString(ppt, "(document.querySelector('.slides')||{}).innerText||''");
                    Check(slides == "3", "PowerPoint preview renders every slide card", "slides=" + slides);
                    Check(title.IndexOf("FileMeow", StringComparison.Ordinal) >= 0, "PowerPoint preview renders slide titles", "title=" + title);
                    Check(text.IndexOf("覆盖的文件格式", StringComparison.Ordinal) >= 0, "PowerPoint preview renders slide body text", "");
                    Shot("02-powerpoint-webview");
                }

                // ---- Word: full GenOffice editor + bridge + save round-trip ----
                string work = Path.Combine(outDir, "work");
                Directory.CreateDirectory(work);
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
                    Shot("03-word-webview");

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
                    Shot("04-word-webview-dirty");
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
                    Shot("05-word-webview-saved");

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

                    // Native fallback choice and return to WebView.
                    form.TestSetMode("native"); Pump(500);
                    Check(form.TestActiveView is WordView, "native read-only Office view remains available as a fallback", form.TestActiveView == null ? "null" : form.TestActiveView.GetType().Name);
                    Shot("06-word-native-fallback");
                    form.TestSetMode("webview");
                    bool backReady = WaitFor(delegate { OfficeWebDocumentView v = form.TestActiveOfficeWeb; return v != null && v != word && v.IsReady; }, 30000);
                    OfficeWebDocumentView wordAgain = form.TestActiveOfficeWeb;
                    Check(backReady && wordAgain != null && wordAgain.EngineKind == "word", "Word returns to the WebView2 editor from the native fallback", wordAgain == null ? "no web view" : (wordAgain.IsReady ? "ready" : wordAgain.ErrorText));
                    if (backReady && wordAgain != null) Shot("07-word-webview-again");

                    // Theme propagation to the rich preview page.
                    form.TestSelectTab(1); Pump(450);
                    OfficeWebDocumentView pptAgain = form.TestActiveOfficeWeb;
                    form.TestApplySetting("theme", "light"); Pump(650);
                    string light = pptAgain == null ? null : EvalString(pptAgain, "document.documentElement.dataset.theme||''");
                    Check(light == "light", "native theme toggle drives the WebView Office page", "theme=" + light);
                    Shot("08-powerpoint-light-theme");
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
