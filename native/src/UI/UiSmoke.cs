using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    /// <summary>Internal test hooks and a self-driven UI smoke run (FileMeow.exe --ui-test dir repoRoot).</summary>
    public sealed partial class MainForm
    {
        internal int TestTabCount { get { return tabs.Count; } }
        internal string TestActiveTitle { get { return active == null ? "" : active.DisplayTitle; } }
        internal bool TestActiveDirty { get { return active != null && active.IsDirty; } }
        internal TextDocumentView TestActiveText { get { return active == null ? null : active.View as TextDocumentView; } }
        internal DocumentView TestActiveView { get { return active == null ? null : active.View; } }
        internal void TestOpenFiles(string[] paths) { OpenFiles(paths, true, true); }
        internal void TestSelectTab(int index) { if (index >= 0 && index < tabs.Count) SelectTab(tabs[index]); }
        internal void TestShowSidebar(SidebarMode mode) { ShowSidebar(mode); }
        internal void TestToggleSidebar(SidebarMode mode) { ToggleSidebar(mode); }
        internal void TestSetMode(string key) { OnModeClicked(key); }
        internal void TestOpenPalette(string mode) { OpenPalette(mode); }
        internal void TestHidePalette() { HidePalette(); }
        internal void TestApplySetting(string key, string value) { ApplySetting(key, value); }
        internal void TestPaletteChooseFirst() { if (paletteOpen && palette.Visible) { palette.TestChooseFirst(); } }
        internal string TestActiveMode { get { return active == null || active.View == null ? "" : active.View.ActiveMode; } }
        internal string TestSearchQuery { get { return searchQuery; } }
        internal string TestSearchInfo { get { return searchInfo; } }
        internal int TestSearchRows { get { return searchRows.Count; } }
        internal bool TestPaletteVisible { get { return paletteOpen && palette.Visible; } }
        internal void TestForceClose() { allowClose = true; Close(); }
        internal bool TestSaveActive() { return active != null && SaveTab(active); }
        internal void TestStartSearch(string q) { StartSearch(q); }
        internal void TestShortcut(Keys key, bool shift) { HandleShortcut(key, shift, false); }
        internal bool TestSidebarVisible { get { return sidebarVisible; } }
        internal string TestOfficeWebRoot { get { return OfficeWebHost.FindRoot(); } }
        internal bool TestActiveIsOfficeWeb { get { return active != null && active.View is OfficeWebDocumentView; } }
        internal OfficeWebDocumentView TestActiveOfficeWeb { get { return active == null ? null : active.View as OfficeWebDocumentView; } }
    }

    internal static class UiTestRunner
    {
        private static string logPath;
        private static string outDir;
        private static MainForm form;
        private static StringBuilder log;
        private static int passed, failed;

        private static void L(string s) { log.AppendLine(s); try { File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false)); } catch { } }
        private static void Ok(string name) { passed++; L("PASS " + name); }
        private static void Fail(string name, string detail) { failed++; L("FAIL " + name + " :: " + detail); }
        private static void Check(bool ok, string name, string detail) { if (ok) Ok(name); else Fail(name, detail ?? ""); }
        private static bool WaitFor(Func<bool> cond, int ms) { DateTime until = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < until) { Application.DoEvents(); if (cond()) return true; Thread.Sleep(40); } return cond(); }
        private static void Pump(int ms) { DateTime until = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < until) { Application.DoEvents(); Thread.Sleep(35); } }
        [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] private static extern uint GetDpiForSystem();

        private static void Shot(string name)
        {
            try
            {
                Application.DoEvents(); Thread.Sleep(120); Application.DoEvents();
                // The process is PerMonitorV2 DPI aware, so the window bounds are
                // already physical pixels. Keep the original physical capture as
                // a test artifact and downsample a copy for docs/preview.
                Rectangle physical = form.Bounds;
                int pw = Math.Max(1, physical.Width), ph = Math.Max(1, physical.Height);
                using (Bitmap full = new Bitmap(pw, ph))
                {
                    using (Graphics g = Graphics.FromImage(full)) g.CopyFromScreen(physical.X, physical.Y, 0, 0, new Size(pw, ph), CopyPixelOperation.SourceCopy);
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
                L("SHOT " + name + " bounds=" + physical + " scale=" + UiDpi.Scale);
            }
            catch (Exception ex) { L("SHOT FAILED " + name + " " + ex.Message); }
        }

        public static int Run(string directory, string repoRoot)
        {
            outDir = directory; Directory.CreateDirectory(outDir);
            logPath = Path.Combine(outDir, "ui-test.log"); log = new StringBuilder();
            passed = 0; failed = 0;
            L("FileMeow Native UI smoke; home=" + Environment.GetEnvironmentVariable("FILEMEOW_HOME") + "; root=" + repoRoot);
            try
            {
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                form = new MainForm(new string[0]);
                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                form.StartPosition = FormStartPosition.Manual; form.Location = new Point(area.X + 6, area.Y + 6); form.Size = new Size(area.Width - 12, area.Height - 12);
                form.Show(); Pump(800);
                form.TopMost = true; form.Activate(); Pump(250);
                L("bounds=" + form.Bounds + "; workingArea=" + Screen.PrimaryScreen.WorkingArea + "; screenBounds=" + Screen.PrimaryScreen.Bounds);
                Shot("01-welcome");
                Check(form.TestTabCount == 0, "first run shows welcome (no tabs restored)", "tabs=" + form.TestTabCount);
                Check(!string.IsNullOrEmpty(form.TestOfficeWebRoot), "in-tab WebView2 Office assets are packaged", form.TestOfficeWebRoot ?? "missing");

                string samples = Path.Combine(repoRoot, "samples");
                form.TestOpenFiles(new string[] { Path.Combine(samples, "欢迎使用.md") });
                WaitFor(delegate { return form.TestActiveText != null && form.TestActiveText.Preview != null && form.TestActiveText.Preview.IsRenderReady; }, 15000);
                Pump(450);
                Check(form.TestActiveTitle == "欢迎使用.md" && form.TestActiveMode == "preview", "markdown opens in native preview", form.TestActiveTitle + " / " + form.TestActiveMode);
                Shot("02-markdown-preview");
                Check(form.TestActiveText != null && form.TestActiveText.Preview.IsRenderReady && form.TestActiveText.Preview.LastTableCount >= 1,
                    "Markdown preview uses the original web renderer and lays out tables",
                    form.TestActiveText == null || form.TestActiveText.Preview == null ? "no preview" : "ready=" + form.TestActiveText.Preview.IsRenderReady + ";tables=" + form.TestActiveText.Preview.LastTableCount + ";error=" + form.TestActiveText.Preview.LastError);
                string printDir = Path.Combine(outDir, "print-pdf"); Directory.CreateDirectory(printDir);
                string oldPrintDir = Environment.GetEnvironmentVariable("FILEMEOW_PRINT_PDF_DIR");
                Environment.SetEnvironmentVariable("FILEMEOW_PRINT_PDF_DIR", printDir);
                form.TestPrintActive();
                WaitFor(delegate { return Directory.GetFiles(printDir, "print-html-*.pdf.ok").Length > 0; }, 15000);
                string[] printedMd = Directory.GetFiles(printDir, "print-html-*.pdf");
                bool printedMdOk = false;
                if (printedMd.Length > 0)
                {
                    try
                    {
                        byte[] head = File.ReadAllBytes(printedMd[0]);
                        printedMdOk = head.Length > 2000 && System.Text.Encoding.ASCII.GetString(head, 0, 5) == "%PDF-" && File.Exists(printedMd[0] + ".ok");
                    }
                    catch { }
                }
                Check(printedMdOk, "print preview renders the Markdown document to a real PDF", printedMd.Length == 0 ? "no print PDF" : printedMd[0] + " size=" + new FileInfo(printedMd[0]).Length);
                form.TestSetMode("source"); Pump(250);
                Check(form.TestActiveMode == "source", "source mode activates", form.TestActiveMode);
                WaitFor(delegate { return form.TestActiveText != null && form.TestActiveText.Preview.TestIsSuspended; }, 3000);
                Check(form.TestActiveText != null && form.TestActiveText.Preview.TestIsSuspended,
                    "hidden Markdown preview is suspended to release memory",
                    form.TestActiveText == null ? "no preview" : form.TestActiveText.Preview.TestSuspendTrace);
                Shot("03-markdown-source");
                form.TestSetMode("split"); Pump(250);
                WaitFor(delegate { return form.TestActiveText != null && form.TestActiveText.Preview.IsRenderReady && !form.TestActiveText.Preview.TestIsSuspended; }, 3000);
                Check(form.TestActiveText != null && form.TestActiveText.Preview.IsRenderReady && !form.TestActiveText.Preview.TestIsSuspended,
                    "visible Markdown preview resumes after suspension", "");
                Shot("04-markdown-split");

                form.TestShowSidebar(SidebarMode.Outline); Pump(300);
                Shot("05-outline");
                form.TestShowSidebar(SidebarMode.Settings); Pump(300);
                Shot("06-settings");
                form.TestShowSidebar(SidebarMode.Explorer); Pump(300);
                Shot("07-explorer");

                TextDocumentView hiddenMarkdown = form.TestActiveText;
                form.TestOpenFiles(new string[] { Path.Combine(samples, "统计.py") }); Pump(350);
                Check(form.TestActiveTitle == "统计.py" && form.TestActiveText != null, "python file opens in Scintilla editor", form.TestActiveTitle);
                WaitFor(delegate { return hiddenMarkdown != null && hiddenMarkdown.Preview.TestIsSuspended; }, 3000);
                Check(hiddenMarkdown != null && hiddenMarkdown.Preview.TestIsSuspended,
                    "switching away from a Markdown tab suspends its preview WebView2",
                    hiddenMarkdown == null ? "no preview" : hiddenMarkdown.Preview.TestSuspendTrace);
                Shot("08-python-editor");

                // JSON, CSV, PDF, ZIP, binary. Office files always use the
                // WebView2 bridge and are exercised end-to-end by --office-test.
                string[] more = new string[] { "数据样本.json", "销售数据.csv", "文档.pdf", "统计.py", "打包样本.zip", "说明.txt" };
                foreach (string n in more)
                {
                    string p = Path.Combine(samples, n); if (!File.Exists(p)) { Fail("sample exists", p); continue; }
                    form.TestOpenFiles(new string[] { p }); Pump(550);
                    Check(form.TestActiveTitle == n, "open " + n, form.TestActiveTitle);
                    Shot("file-" + n.Replace('.', '-'));
                    if (n == "文档.pdf")
                    {
                        form.TestPrintActive();
                        WaitFor(delegate { return Directory.GetFiles(printDir, "print-pdf-*.pdf.ok").Length > 0; }, 20000);
                        string[] printedPdf = Directory.GetFiles(printDir, "print-pdf-*.pdf");
                        bool printedPdfOk = false;
                        if (printedPdf.Length > 0) { try { byte[] head = File.ReadAllBytes(printedPdf[0]); printedPdfOk = head.Length > 2000 && System.Text.Encoding.ASCII.GetString(head, 0, 5) == "%PDF-"; } catch { } }
                        Check(printedPdfOk, "PDF print job renders pages through the original print.html pipeline", printedPdf.Length == 0 ? "no PDF print output" : printedPdf[0] + " size=" + new FileInfo(printedPdf[0]).Length);
                    }
                }
                if (oldPrintDir == null) Environment.SetEnvironmentVariable("FILEMEOW_PRINT_PDF_DIR", null); else Environment.SetEnvironmentVariable("FILEMEOW_PRINT_PDF_DIR", oldPrintDir);
                // recent, favorites, search, shortcut
                form.TestShowSidebar(SidebarMode.Recent); Pump(250); Shot("09-recent");
                form.TestShowSidebar(SidebarMode.Favorites); Pump(250); Shot("10-favorites");
                form.TestShowSidebar(SidebarMode.Search); form.TestStartSearch("FileMeow");
                WaitFor(delegate { return form.TestSearchInfo.Length > 0 && !form.TestSearchInfo.StartsWith("正在搜索"); }, 8000);
                Check(form.TestSearchRows > 0, "full-text search finds matches in the workspace", form.TestSearchInfo);
                Shot("09b-search");
                form.TestShowSidebar(SidebarMode.Explorer); Pump(120);
                form.TestShortcut(Keys.B, false); Pump(120);
                Check(!form.TestSidebarVisible, "Ctrl+B shortcut toggles the sidebar", "");

                // palette
                form.TestHidePalette();
                form.TestOpenPalette("commands"); Pump(250);
                Check(form.TestPaletteVisible, "command palette opens", "");
                Shot("11-command-palette");
                form.TestHidePalette(); Pump(100);
                form.TestOpenPalette("open"); Pump(250);
                Check(form.TestPaletteVisible, "quick-open palette opens", "");
                Shot("11b-quick-open");
                form.TestHidePalette(); Pump(100);

                // Theme switching
                form.TestApplySetting("theme", "light"); Pump(350);
                Shot("12-light-theme");
                form.TestApplySetting("theme", "dark"); Pump(350);

                // Settings semantics through the real settings handler
                string home = Environment.GetEnvironmentVariable("FILEMEOW_HOME");
                form.TestApplySetting("recentDays", "0"); Pump(250);
                string cfg = Path.Combine(home, "config.json");
                string cfgText = File.Exists(cfg) ? File.ReadAllText(cfg) : "";
                bool zeroSaved = cfgText.Contains("\"recentDays\": 0");
                Check(zeroSaved, "recentDays=0 persisted by settings handler", cfgText.Length > 500 ? "config read" : cfgText);
                Check(form.Store.Recents.Count == 0, "recentDays=0 clears stored history", "count=" + form.Store.Recents.Count);
                Shot("13-recent-off-settings");
                form.TestApplySetting("recentDays", "7");
                form.TestApplySetting("restoreDays", "0");
                cfgText = File.ReadAllText(cfg);
                Check(cfgText.Contains("\"restoreDays\": 0") && cfgText.Contains("\"recentDays\": 7"), "restoreDays=0 and recentDays=7 persisted", "");
                form.TestApplySetting("restoreDays", "30");
                form.TestApplySetting("wordWrap", "false"); Pump(100);
                form.TestApplySetting("wordWrap", "true");

                // Editing/saving in an isolated copy
                string work = Path.Combine(outDir, "work"); Directory.CreateDirectory(work);
                string editPath = Path.Combine(work, "edit-me.py");
                File.WriteAllText(editPath, "value = 1\r\nprint(value)\r\n", new UTF8Encoding(false));
                form.TestOpenFiles(new string[] { editPath }); Pump(400);
                Check(form.TestActiveText != null && form.TestActiveText.PlainText == "value = 1\r\nprint(value)\r\n", "text loaded with newlines intact", form.TestActiveText == null ? "no text view" : form.TestActiveText.PlainText.Replace("\r", "\\r").Replace("\n", "\\n"));
                form.TestActiveText.ReplaceAll("value = 1", "value = 42", false, false); Pump(200);
                Check(form.TestActiveDirty && form.TestActiveText.PlainText.Contains("value = 42"), "in-editor replace marks tab dirty", "dirty=" + form.TestActiveDirty);
                bool saved = form.TestSaveActive();
                string disk = File.ReadAllText(editPath, new UTF8Encoding(false));
                Check(saved && !form.TestActiveDirty && disk == "value = 42\r\nprint(value)\r\n", "Ctrl+S path atomically writes and clears dirty flag", "disk=" + disk.Replace("\r", "\\r").Replace("\n", "\\n"));
                Shot("14-edited-saved");
                form.TestActiveText.ReplaceAll("print(value)", "print('FileMeow native')", false, false); Pump(150);

                // unsaved guard + forced close for test (the real close prompt is exercised in normal use)
                form.TestForceClose();
                Pump(300);
                Check(form.IsDisposed, "form closes in test mode", "");

                // Restart against the same store: restore range = 30 days, session saved on close.
                form = new MainForm(new string[0]);
                form.StartPosition = FormStartPosition.Manual; form.Location = new Point(area.X + 6, area.Y + 6); form.Size = new Size(area.Width - 12, area.Height - 12);
                form.Show(); Pump(700); form.TopMost = true; form.Activate(); Pump(300);
                WaitFor(delegate { return form.TestTabCount >= 5; }, 5000); Pump(350);
                Check(form.TestTabCount >= 5, "saved tab session is restored on restart", "tabs=" + form.TestTabCount);
                Check(form.TestActiveTitle == "edit-me.py", "saved active tab is restored", form.TestActiveTitle);
                Shot("15-session-restored");
                form.TestForceClose(); Pump(250);
                Check(form.IsDisposed, "restored form closes in test mode", "");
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
