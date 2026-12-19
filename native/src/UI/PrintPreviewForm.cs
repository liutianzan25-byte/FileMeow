using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using FileMeow.WebView2;
using Microsoft.Web.WebView2.Core;
using WebView2Control = Microsoft.Web.WebView2.WinForms.WebView2;

namespace FileMeow.Native
{
    /// <summary>
    /// Original 1.1.2 print preview: a visible light WebView2 window loading
    /// /print.html, handed the same { html } / { path } payloads as the Electron
    /// app, then opening the Windows print dialog. FILEMEOW_PRINT_PDF_DIR (or
    /// PEEK_PRINT_PDF_DIR) is an offline verification hook that renders the
    /// exact print job via PrintToPdfAsync instead of showing the system dialog.
    /// </summary>
    internal sealed class PrintPreviewForm : Form
    {
        // ShowPrintUI(Browser) draws Chromium's print preview as a browser
        // overlay, leaving the underlying page visible around its edges.  Only
        // screen rendering is hidden here; print media is what the preview
        // snapshots, so the actual print document is untouched.
        private const string BackdropScript =
            "(function(){try{var s=document.getElementById('filemeow-print-backdrop');" +
            "if(!s){s=document.createElement('style');s.id='filemeow-print-backdrop';" +
            "s.textContent='@media screen { html.filemeow-print-previewing, html.filemeow-print-previewing body { background:#fff !important; overflow:hidden !important; } html.filemeow-print-previewing body * { visibility:hidden !important; } }';" +
            "(document.head||document.documentElement).appendChild(s);}" +
            "if(!window.__filemeowPrintBackdropHooked){window.__filemeowPrintBackdropHooked=true;" +
            "addEventListener('beforeprint',function(){document.documentElement.classList.add('filemeow-print-previewing');});" +
            "addEventListener('afterprint',function(){document.documentElement.classList.remove('filemeow-print-previewing');});}" +
            "return 'ok';}catch(e){return 'ERR:'+e.message;}})()";
        private readonly WebView2Control web = new WebView2Control();
        private readonly Label loading = new Label();
        private readonly string mode;       // html | pdf | url
        private readonly string title;
        private readonly string html;
        private readonly string sourcePath;
        private readonly bool landscape;
        private CoreWebView2Environment env;
        private CoreWebView2 core;
        private bool initialized;
        private bool disposed;
        private bool started;
        private string tempHtmlPath;
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        private static int sequence;

        internal string LastError = "";
        internal string GeneratedPdfPath = "";

        public PrintPreviewForm(string title, string mode, string htmlOrPath, bool landscape)
        {
            this.title = title ?? "打印预览";
            this.mode = mode ?? "html";
            this.landscape = landscape;
            if (this.mode == "html" || this.mode == "full") html = htmlOrPath ?? ""; else sourcePath = htmlOrPath ?? "";

            Text = "打印预览 · " + this.title;
            BackColor = Color.White;
            ForeColor = Color.FromArgb(31, 35, 40);
            Font = UiFonts.Body;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(UiDpi.Px(420), UiDpi.Px(300));
            ShowInTaskbar = false;
            ShowIcon = false;
            try
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                int w = Math.Max(UiDpi.Px(520), Math.Min(UiDpi.Px(920), wa.Width - UiDpi.Px(80)));
                int h = Math.Max(UiDpi.Px(420), Math.Min(UiDpi.Px(1040), wa.Height - UiDpi.Px(80)));
                Bounds = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);
            }
            catch { Size = UiDpi.P(new Size(920, 960)); }

            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = Color.White;
            web.Visible = true;
            Controls.Add(web);
            loading.Dock = DockStyle.Fill;
            loading.BackColor = Color.White;
            loading.ForeColor = Color.FromArgb(107, 114, 128);
            loading.TextAlign = ContentAlignment.MiddleCenter;
            loading.Font = UiFonts.Body;
            loading.Text = "正在准备打印内容…";
            Controls.Add(loading);
            loading.BringToFront();
            Shown += delegate { if (!initialized) { initialized = true; BeginInvoke((Action)(delegate { InitializeAsync(); })); } };
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; } };
        }

        private async void InitializeAsync()
        {
            if (disposed) return;
            try
            {
                string root = OfficeWebHost.FindRoot();
                if (root == null) throw new InvalidOperationException("未找到随程序分发的打印资源（office-module）。");
                if (OfficeWebHost.RuntimeVersion().Length == 0) throw new InvalidOperationException("未检测到系统 WebView2 Runtime。");
                string dataDir = Path.Combine(Path.GetDirectoryName(OfficeWebHost.ProfileDir), "print-webview");
                Directory.CreateDirectory(dataDir);
                env = await CoreWebView2Environment.CreateAsync(null, dataDir);
                if (disposed) return;
                await web.EnsureCoreWebView2Async(env);
                if (disposed || web.CoreWebView2 == null) return;
                core = web.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = true;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                try
                {
                    System.Reflection.FieldInfo f = web.GetType().GetField("_coreWebView2Controller", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    CoreWebView2Controller ctl = f == null ? null : f.GetValue(web) as CoreWebView2Controller;
                    if (ctl != null) ctl.RasterizationScale = (double)UiDpi.Scale;
                }
                catch { }
                core.NavigationCompleted += OnNavigationCompleted;
                string url;
                if (mode == "full")
                {
                    // Excel/PowerPoint's own print dialogs produce complete
                    // self-contained HTML documents (including their @page
                    // rules and images).  Keep them away from print.html's
                    // wrapper styles and clean up once this preview closes.
                    string dir = Path.Combine(Path.GetDirectoryName(OfficeWebHost.ProfileDir), "print-documents");
                    Directory.CreateDirectory(dir);
                    tempHtmlPath = Path.Combine(dir, "document-" + Guid.NewGuid().ToString("N") + ".html");
                    File.WriteAllText(tempHtmlPath, html, new UTF8Encoding(false));
                    url = new Uri(tempHtmlPath).AbsoluteUri;
                }
                else if (mode == "url")
                    url = OfficeWebHost.Url("/preview/" + Uri.EscapeDataString((sourcePath ?? "").Replace("\\", "/")));
                else
                    url = OfficeWebHost.Url("/print.html?type=" + Uri.EscapeDataString(mode == "pdf" ? "pdf" : "html") + "&title=" + Uri.EscapeDataString(title));
                core.Navigate(url);
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private async void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (disposed) return;
            if (!e.IsSuccess) { ShowError("打印预览页面加载失败：" + e.WebErrorStatus); return; }
            if (started) return;
            started = true;
            await StartPrintAsync();
        }

        private async Task StartPrintAsync()
        {
            try
            {
                if (mode == "html" || mode == "pdf")
                {
                    Dictionary<string, object> payload = new Dictionary<string, object>();
                    if (mode == "pdf") payload["path"] = sourcePath; else payload["html"] = html;
                    await core.ExecuteScriptAsync("window.__peekPrintStart(" + Json.Serialize(payload) + ");");
                    DateTime until = DateTime.UtcNow.AddSeconds(35);
                    bool ready = false;
                    while (!ready && !disposed && DateTime.UtcNow < until)
                    {
                        string raw = await core.ExecuteScriptAsync("JSON.stringify({ready:window.__peekPrintReady===true,error:window.__peekPrintError||''})");
                        string inner = null;
                        try { inner = Json.Deserialize<string>(raw); } catch { }
                        Dictionary<string, object> state = null;
                        try { if (inner != null) state = Json.Deserialize<Dictionary<string, object>>(inner); } catch { }
                        if (state != null && state.ContainsKey("ready") && Convert.ToBoolean(state["ready"]))
                        {
                            ready = true;
                            string err = state.ContainsKey("error") && state["error"] != null ? Convert.ToString(state["error"]) : "";
                            if (err.Length > 0) throw new InvalidOperationException(err);
                        }
                        else await Task.Delay(80);
                    }
                    if (!ready) throw new TimeoutException("打印内容准备超时。");
                }
                else
                {
                    // Raw HTML files render themselves, matching the original
                    // preview's settle delay.  A renderer-generated full
                    // document has no __peekPrintReady callback to wait for.
                    await Task.Delay(mode == "full" ? 350 : 900);
                }
                if (disposed) return;
                loading.Visible = false;
                string pdfDir = Environment.GetEnvironmentVariable("FILEMEOW_PRINT_PDF_DIR");
                if (string.IsNullOrEmpty(pdfDir)) pdfDir = Environment.GetEnvironmentVariable("PEEK_PRINT_PDF_DIR");
                if (!string.IsNullOrEmpty(pdfDir))
                {
                    Directory.CreateDirectory(pdfDir);
                    CoreWebView2PrintSettings ps = env.CreatePrintSettings();
                    ps.ShouldPrintBackgrounds = true;
                    ps.ShouldPrintHeaderAndFooter = false;
                    ps.Orientation = landscape ? CoreWebView2PrintOrientation.Landscape : CoreWebView2PrintOrientation.Portrait;
                    int n = System.Threading.Interlocked.Increment(ref sequence);
                    string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + n.ToString();
                    string outPath = Path.Combine(pdfDir, "print-" + mode + "-" + stamp + ".pdf");
                    bool ok = await core.PrintToPdfAsync(outPath, ps);
                    if (!ok) throw new InvalidOperationException("WebView2 打印预览输出 PDF 失败。");
                    GeneratedPdfPath = outPath;
                    try { File.WriteAllText(outPath + ".ok", "ok"); } catch { }
                    Close();
                    return;
                }
                try { await core.ExecuteScriptAsync(BackdropScript); } catch { }
                if (disposed) return;
                core.ShowPrintUI(CoreWebView2PrintDialogKind.Browser);
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        private void ShowError(string message)
        {
            LastError = message ?? "打印失败";
            try
            {
                loading.Text = "打印内容准备失败：\r\n" + LastError;
                loading.ForeColor = Color.FromArgb(180, 35, 24);
                loading.Visible = true;
                loading.BringToFront();
            }
            catch { }
            string pdfDir = Environment.GetEnvironmentVariable("FILEMEOW_PRINT_PDF_DIR");
            if (string.IsNullOrEmpty(pdfDir)) pdfDir = Environment.GetEnvironmentVariable("PEEK_PRINT_PDF_DIR");
            if (!string.IsNullOrEmpty(pdfDir))
            {
                try { Directory.CreateDirectory(pdfDir); File.WriteAllText(Path.Combine(pdfDir, "print-error.txt"), LastError); } catch { }
                try { BeginInvoke((Action)Close); } catch { try { Close(); } catch { } }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                disposed = true;
                try { if (core != null) core.NavigationCompleted -= OnNavigationCompleted; } catch { }
                try { web.Dispose(); } catch { }
                try { loading.Dispose(); } catch { }
                if (!string.IsNullOrEmpty(tempHtmlPath))
                {
                    try { File.Delete(tempHtmlPath); } catch { }
                    tempHtmlPath = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
