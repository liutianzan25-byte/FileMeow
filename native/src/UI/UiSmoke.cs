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
        internal PdfDocumentView TestActivePdf { get { return active == null ? null : active.View as PdfDocumentView; } }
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
        internal bool TestPdfHeaderActive { get { return tabStrip.HasPdfControls; } }
        internal string TestPdfPageLabel { get { return tabStrip.PdfPageLabel; } }
        internal bool TestPdfPageEditorVisible { get { return tabStrip.PdfPageEditorVisible; } }
        internal void TestPdfBeginPageEdit() { tabStrip.TestBeginPdfPageEdit(); }
        internal void TestPdfSetPageText(string text) { tabStrip.TestSetPdfPageText(text); }
        internal void TestPdfCommitPage() { tabStrip.TestCommitPdfPage(); }
        internal string TestStatusDetail { get { return statusBar.DetailText; } }
        internal string TestStatusRight { get { return statusBar.RightText; } }
        internal bool TestSidebarGripVisible { get { return sidebarGrip != null && sidebarGrip.Visible; } }
        internal int TestSidebarControlWidth { get { return sidebar.Width; } }
        internal void TestSetSplitRatio(double value) { splitRatio = Math.Max(0.2, Math.Min(0.8, value)); }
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

        private static int HitTestWindowAt(Point screenPoint, out IntPtr target)
        {
            // Ask the same OS routing that chooses the mouse target: the outermost
            // visible HWND at the point must be the form itself, then its real
            // WM_NCHITTEST must return the native resize code.
            target = NativeMethods.WindowFromPoint(screenPoint);
            long lp = ((long)(ushort)(short)screenPoint.Y << 16) | (ushort)(short)screenPoint.X;
            return NativeMethods.SendMessage(target, 0x84, IntPtr.Zero, new IntPtr(unchecked((int)lp))).ToInt32();
        }

        private static string DescribeHit(Point screenPoint)
        {
            IntPtr target; int hit = HitTestWindowAt(screenPoint, out target);
            return screenPoint + " -> hwnd=" + target + " hit=" + hit + (target == form.Handle ? " (form)" : " (child)");
        }

        private static bool IsResizeHitOnForm(Point screenPoint, int expectedHit)
        {
            IntPtr target; int hit = HitTestWindowAt(screenPoint, out target);
            return target == form.Handle && hit == expectedHit;
        }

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
                long frameStyle = NativeMethods.GetWindowLongPtr(form.Handle, NativeMethods.GWL_STYLE).ToInt64();
                Check((frameStyle & NativeMethods.WS_THICKFRAME) != 0,
                    "main window has the native WS_THICKFRAME resize style",
                    "style=0x" + frameStyle.ToString("X"));

                // Verify the OS-visible hit targets, not just the arithmetic helper.
                // The old build had the right coordinates in its hit-test rule but
                // its native children were the windows under the pointer.
                int midX = form.Left + form.Width / 2, midY = form.Top + form.Height / 2;
                Point[] rims = new Point[] {
                    new Point(form.Left + 2, midY), new Point(form.Right - 2, midY),
                    new Point(midX, form.Top + 2), new Point(midX, form.Bottom - 2),
                    new Point(form.Left + 2, form.Top + 2), new Point(form.Right - 2, form.Top + 2),
                    new Point(form.Left + 2, form.Bottom - 2), new Point(form.Right - 2, form.Bottom - 2)
                };
                int[] rimHits = new int[] {
                    NativeMethods.HTLEFT, NativeMethods.HTRIGHT, NativeMethods.HTTOP, NativeMethods.HTBOTTOM,
                    NativeMethods.HTTOPLEFT, NativeMethods.HTTOPRIGHT, NativeMethods.HTBOTTOMLEFT, NativeMethods.HTBOTTOMRIGHT
                };
                string[] rimNames = new string[] { "left", "right", "top", "bottom", "top-left", "top-right", "bottom-left", "bottom-right" };
                bool rimRoutingOk = true; StringBuilder rimTrace = new StringBuilder();
                for (int i = 0; i < rims.Length; i++)
                {
                    bool ok = IsResizeHitOnForm(rims[i], rimHits[i]); rimRoutingOk &= ok;
                    rimTrace.Append(rimNames[i] + ":" + (ok ? "OK" : "BAD") + " " + DescribeHit(rims[i]) + "; ");
                }
                Check(rimRoutingOk, "real Windows hit-test hits the form with resize codes on all four edges and four corners", rimTrace.ToString());
                L("RESIZE_RIM " + rimTrace);

                Rectangle originalBounds = form.Bounds;
                int narrowWidth = form.MinimumSize.Width;
                Check(Math.Abs(UiDpi.Lp(narrowWidth) - 750) <= 1,
                    "narrowest window is about half a 1600-pixel desktop minus 50 logical pixels",
                    "minimumLogicalWidth=" + UiDpi.Lp(narrowWidth));
                form.Size = new Size(narrowWidth, originalBounds.Height); Pump(450);
                bool narrowedOk = form.Width == narrowWidth && form.Width < originalBounds.Width
                    && IsResizeHitOnForm(new Point(form.Right - 2, form.Top + form.Height / 2), NativeMethods.HTRIGHT);
                Check(narrowedOk, "window accepts its minimum width and the resized right border stays hit-testable",
                    "width=" + originalBounds.Width + "->" + form.Width + "; target=" + narrowWidth + "; " + DescribeHit(new Point(form.Right - 2, form.Top + form.Height / 2)));
                Shot("01b-window-narrowed");
                form.Size = originalBounds.Size; Pump(450);

                string samples = Path.Combine(repoRoot, "samples");
                form.TestOpenFiles(new string[] { Path.Combine(samples, "欢迎使用.md") });
                WaitFor(delegate { return form.TestActiveText != null && form.TestActiveText.Preview != null && form.TestActiveText.Preview.IsRenderReady; }, 15000);
                Pump(450);
                Check(form.TestActiveTitle == "欢迎使用.md" && form.TestActiveMode == "preview", "markdown opens in native preview", form.TestActiveTitle + " / " + form.TestActiveMode);
                Point previewRight = new Point(form.Right - 2, form.Top + form.Height / 2);
                L("RESIZE_PROBE markdown-preview " + DescribeHit(previewRight));
                Check(IsResizeHitOnForm(previewRight, NativeMethods.HTRIGHT),
                    "right window border is routed to the form over the Markdown WebView2 surface", DescribeHit(previewRight));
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
                TextDocumentView splitView = form.TestActiveText;
                int previewWidthBefore = splitView.Preview.Width;
                splitView.TestNudgeSplit(-80); Pump(180);
                Check(splitView.TestSplitGripVisible && splitView.Preview.Width < previewWidthBefore && form.TestSplitRatio > 0.47,
                    "Markdown preview/source divider can be dragged to resize both panes", "ratio=" + form.TestSplitRatio + "; preview=" + previewWidthBefore + "->" + splitView.Preview.Width);
                Shot("04b-markdown-split-resized");
                splitView.TestResetSplit(); Pump(180);
                Check(Math.Abs(form.TestSplitRatio - 0.46) < 0.0001 && splitView.Preview.Width == previewWidthBefore,
                    "double-click-style reset restores the original split ratio", "ratio=" + form.TestSplitRatio);

                form.TestShowSidebar(SidebarMode.Outline); Pump(300);
                Shot("05-outline");
                int sidebarBefore = form.TestSidebarWidth;
                form.TestDragSidebar(50); Pump(180);
                Check(sidebarBefore == 280 && form.TestSidebarWidth == 330 && form.TestSidebarControlWidth == 330 && form.TestSidebarGripVisible,
                    "sidebar splitter drag resizes the sidebar and workspace", "width=" + form.TestSidebarWidth + "; control=" + form.TestSidebarControlWidth);
                Shot("05b-sidebar-resized");
                form.TestDragSidebar(-50); Pump(140);
                form.TestShowSidebar(SidebarMode.Settings); Pump(300);
                Shot("06-settings");
                form.TestShowSidebar(SidebarMode.Explorer); Pump(300);
                Shot("07-explorer");

                TextDocumentView hiddenMarkdown = form.TestActiveText;
                form.TestOpenFiles(new string[] { Path.Combine(samples, "统计.py") }); Pump(350);
                Check(form.TestActiveTitle == "统计.py" && form.TestActiveText != null, "python file opens in Scintilla editor", form.TestActiveTitle);
                Point editorRight = new Point(form.Right - 2, form.Top + form.Height / 2);
                L("RESIZE_PROBE scintilla " + DescribeHit(editorRight));
                Check(IsResizeHitOnForm(editorRight, NativeMethods.HTRIGHT),
                    "right window border is routed to the form over the Scintilla editor", DescribeHit(editorRight));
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
                        PdfDocumentView pdf = form.TestActivePdf;
                        Point pdfRight = new Point(form.Right - 2, form.Top + form.Height / 2);
                        L("RESIZE_PROBE pdfium " + DescribeHit(pdfRight));
                        Check(IsResizeHitOnForm(pdfRight, NativeMethods.HTRIGHT),
                            "right window border is routed to the form over the PDF renderer", DescribeHit(pdfRight));
                        Check(pdf != null && !pdf.StockToolbarVisible, "PDF hides the stock icon toolbar", pdf == null ? "no PDF view" : "toolbar=" + pdf.StockToolbarVisible);
                        Check(form.TestPdfHeaderActive && form.TestPdfPageLabel == "1/3", "PDF header replaces Preview with + / - / current/total page", "label=" + form.TestPdfPageLabel);
                        string fileSize = UiDraw.FormatBytes(new FileInfo(p).Length);
                        Check(form.TestStatusDetail.Contains(fileSize) && form.TestStatusRight.IndexOf("MB", StringComparison.OrdinalIgnoreCase) < 0 && form.TestStatusRight.IndexOf("工作集") < 0,
                            "status bar shows the current file size instead of process memory", "detail=" + form.TestStatusDetail + "; right=" + form.TestStatusRight);
                        double zoomBefore = pdf == null ? 0 : pdf.Zoom;
                        if (pdf != null)
                        {
                            pdf.ZoomIn(); Pump(220);
                            Check(pdf.Zoom > zoomBefore + 0.01 && form.TestPdfPageLabel == "1/3", "PDF plus action enlarges pages and keeps the page count", "zoom=" + zoomBefore + "->" + pdf.Zoom);
                            Shot("file-pdf-zoomed");
                            pdf.ZoomOut(); Pump(220);
                            Check(Math.Abs(pdf.Zoom - zoomBefore) < 0.001, "PDF minus action restores the previous zoom", "zoom=" + pdf.Zoom);
                            pdf.TestScrollPageDown(); Pump(120); pdf.TestScrollPageDown(); Pump(350);
                            Check(pdf.CurrentPage == 2 && form.TestPdfPageLabel == "2/3",
                                "PDF page counter follows scrolling", "page=" + pdf.CurrentPage + "; label=" + form.TestPdfPageLabel + "; renderer=" + pdf.RawRendererPage);
                            pdf.GoToPage(1); Pump(220);

                            form.TestPdfBeginPageEdit(); Pump(100);
                            Check(form.TestPdfPageEditorVisible, "clicking the PDF page number opens an inline jump editor", "");
                            form.TestPdfSetPageText("2"); form.TestPdfCommitPage(); Pump(260);
                            Check(pdf.CurrentPage == 2 && form.TestPdfPageLabel == "2/3" && !form.TestPdfPageEditorVisible,
                                "PDF page jump moves to the requested page and updates the header", "page=" + pdf.CurrentPage + "; label=" + form.TestPdfPageLabel);
                            Shot("file-pdf-page2");
                            form.TestPdfBeginPageEdit(); Pump(80);
                            form.TestPdfSetPageText("99"); form.TestPdfCommitPage(); Pump(120);
                            Check(form.TestPdfPageEditorVisible && pdf.CurrentPage == 2, "invalid PDF page stays in the editor without navigating", "page=" + pdf.CurrentPage);
                            form.TestPdfSetPageText("1"); form.TestPdfCommitPage(); Pump(220);

                            form.TestShortcut(Keys.H, false); Pump(220);
                            PdfFindWidget pdfFind = pdf.FindWindow;
                            Check(pdfFind.IsOpen && !pdf.SupportsFindReplace && form.TestPdfHeaderActive,
                                "Ctrl+H opens PDF find-only mode without adding a header icon", "open=" + pdfFind.IsOpen);
                            Shot("file-pdf-find-open");
                            pdfFind.TestSetQuery("PDF"); Pump(220);
                            Check(pdfFind.MatchCount == 2 && pdfFind.CurrentMatch == 1 && pdf.SearchMarkerCount >= 2 && form.TestPdfPageLabel == "1/3",
                                "PDF find locates text, highlights matches and starts at the first match", "count=" + pdfFind.MatchCount + "; marks=" + pdf.SearchMarkerCount + "; label=" + form.TestPdfPageLabel);
                            pdfFind.TestStep(1); Pump(200);
                            Check(pdfFind.CurrentMatch == 2 && pdf.SearchCurrentMatch == 1, "PDF next match advances through results", "current=" + pdfFind.CurrentMatch);
                            Shot("file-pdf-find-results");
                            pdfFind.TestSetQuery("Privacy"); Pump(220);
                            Check(pdfFind.MatchCount == 1 && pdf.CurrentPage == 3 && form.TestPdfPageLabel == "3/3",
                                "PDF search jumps to the page containing the match", "count=" + pdfFind.MatchCount + "; page=" + pdf.CurrentPage);
                            Shot("file-pdf-find-page3");
                            pdfFind.TestSetQuery("privacy"); Pump(200);
                            int insensitiveCount = pdfFind.MatchCount;
                            pdfFind.TestToggleCase(); Pump(180);
                            Check(insensitiveCount == 1 && pdfFind.MatchCount == 0, "PDF case-sensitive search narrows the result set", "insensitive=" + insensitiveCount + "; sensitive=" + pdfFind.MatchCount);
                            pdfFind.TestToggleCase(); Pump(180);
                            pdfFind.Close(); Pump(150);
                            Check(!pdfFind.IsOpen && pdf.SearchMarkerCount == 0, "closing PDF find clears its highlights", "marks=" + pdf.SearchMarkerCount);
                            pdf.GoToPage(1); Pump(220);
                        }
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
                form.TestDragSidebar(50);
                form.TestSetSplitRatio(0.52);
                form.SavePaneLayout();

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
                Check(form.TestSidebarWidth == 330 && Math.Abs(form.TestSplitRatio - 0.52) < 0.0001,
                    "sidebar and split-pane sizes persist across restart", "sidebar=" + form.TestSidebarWidth + "; split=" + form.TestSplitRatio);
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
