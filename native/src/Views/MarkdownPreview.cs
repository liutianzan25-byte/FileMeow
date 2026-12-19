using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using FileMeow.Core;
using FileMeow.WebView2;
using Microsoft.Web.WebView2.Core;
using WebView2Control = Microsoft.Web.WebView2.WinForms.WebView2;

namespace FileMeow.Native
{
    /// <summary>
    /// Markdown preview backed by the original 1.1.2 web renderer.  It loads
    /// public/markdown.html through the existing loopback asset server and sends
    /// the editor text over the WebView2 message channel.  This intentionally
    /// replaces the RichEdit approximation: the original marked/DOMPurify and
    /// markdown.css now own paragraph metrics, tables and code highlighting, so
    /// native and original screenshots share the same layout rules.
    /// </summary>
    public sealed class MarkdownPreview : DpiUserControl
    {
        private readonly WebView2Control web = new WebView2Control();
        private readonly Label failure = new Label();
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        public TabItem Tab;
        public MainForm Host;
        internal TextDocumentView Owner;
        private CoreWebView2 core;
        private CoreWebView2Controller controller;
        private AppSettings settings = new AppSettings();
        private string markdown = "";
        private bool initRequested;
        private bool ready;
        private bool pendingRender;
        private bool pendingKeepScroll;
        private bool disposed;
        private bool firstRenderDone;
        private int renderedCount;
        private double lastRenderMs;
        private double lastScrollTop;
        private double lastScrollHeight;
        private double lastClientHeight;
        private int lastTableCount;
        private string lastError = "";
        private string suspendTrace = "";
        private System.Windows.Forms.Timer suspendTimer;
        private bool suspendPending;
        private int suspendChecks;

        internal bool IsRenderReady { get { return firstRenderDone && !disposed; } }
        internal int RenderedCount { get { return renderedCount; } }
        internal double LastRenderMs { get { return lastRenderMs; } }
        internal double LastScrollTop { get { return lastScrollTop; } }
        internal double LastScrollHeight { get { return lastScrollHeight; } }
        internal double LastClientHeight { get { return lastClientHeight; } }
        internal int LastTableCount { get { return lastTableCount; } }
        internal string LastError { get { return lastError; } }

        public MarkdownPreview() : this(null) { }
        public MarkdownPreview(TextDocumentView owner)
        {
            Owner = owner;
            Palette p = Palette.Current;
            BackColor = p.Bg;
            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = p.Bg;
            web.Visible = true;
            Controls.Add(web);
            failure.Dock = DockStyle.Fill;
            failure.BackColor = p.Bg;
            failure.ForeColor = p.TextMuted;
            failure.TextAlign = ContentAlignment.MiddleCenter;
            failure.Font = UiFonts.Body;
            failure.Visible = false;
            Controls.Add(failure);
            Palette.Changed += OnPaletteChanged;
            HandleCreated += delegate { if (pendingRender || markdown.Length > 0) EnsureInitialize(); };
            VisibleChanged += delegate
            {
                if (Visible)
                {
                    if (pendingRender || markdown.Length > 0) EnsureInitialize();
                    ResumeForVisible();
                }
                else SuspendForBackground();
            };
        }

        private void OnPaletteChanged(object sender, EventArgs e)
        {
            BackColor = Palette.Current.Bg;
            web.DefaultBackgroundColor = Palette.Current.Bg;
            failure.BackColor = Palette.Current.Bg;
            failure.ForeColor = Palette.Current.TextMuted;
            if (ready) PostTheme();
        }

        public void SetContent(string md, AppSettings s, bool keepScroll)
        {
            markdown = md ?? "";
            settings = s == null ? new AppSettings() : s.Clone();
            pendingRender = true;
            pendingKeepScroll = keepScroll;
            if (ready) FlushPending();
            else EnsureInitialize();
        }

        public void RefreshTheme()
        {
            if (ready) PostTheme();
        }

        public void FocusContent()
        {
            if (ready && !disposed) { try { web.Focus(); } catch { } }
        }

        private void EnsureInitialize()
        {
            if (disposed || initRequested) return;
            if (!IsHandleCreated)
            {
                // Creating the handle now is safe (the parent already owns the
                // control); it guarantees the async init starts exactly once.
                IntPtr ignored = Handle;
                if (!IsHandleCreated) return;
            }
            initRequested = true;
            try { BeginInvoke((Action)InitializeAsync); } catch { }
        }

        private async void InitializeAsync()
        {
            if (disposed) return;
            try
            {
                string found = OfficeWebHost.FindRoot();
                if (found == null) { ShowFailure("未找到 Markdown 渲染资源（office-module/public/markdown.html）。"); return; }
                if (OfficeWebHost.RuntimeVersion().Length == 0)
                {
                    ShowFailure("Markdown 对齐渲染需要系统 Microsoft Edge WebView2 Runtime。\r\n请安装 WebView2 Runtime 后重新打开文件。");
                    return;
                }
                string dataDir = Path.Combine(Path.GetDirectoryName(OfficeWebHost.ProfileDir), "markdown-webview");
                CoreWebView2Environment env = null;
                Exception lastError = null;
                try
                {
                    Directory.CreateDirectory(dataDir);
                    env = await CoreWebView2Environment.CreateAsync(null, dataDir);
                }
                catch (Exception ex) { lastError = ex; }
                if (disposed) return;
                if (env != null)
                {
                    try { await web.EnsureCoreWebView2Async(env); }
                    catch (Exception ex) { lastError = ex; }
                }
                if (web.CoreWebView2 == null)
                {
                    string alt = dataDir + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    try
                    {
                        Directory.CreateDirectory(alt);
                        env = await CoreWebView2Environment.CreateAsync(null, alt);
                        await web.EnsureCoreWebView2Async(env);
                    }
                    catch (Exception ex) { lastError = ex; }
                }
                if (disposed) return;
                if (web.CoreWebView2 == null) throw lastError ?? new InvalidOperationException("CoreWebView2 初始化失败");
                core = web.CoreWebView2;
                try
                {
                    System.Reflection.FieldInfo ctlField = web.GetType().GetField("_coreWebView2Controller", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    controller = ctlField == null ? null : ctlField.GetValue(web) as CoreWebView2Controller;
                    if (controller != null)
                    {
                        controller.RasterizationScale = (double)UiDpi.Scale;
                        controller.AcceleratorKeyPressed += OnAcceleratorKeyPressed;
                    }
                }
                catch { }
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = true;
                // FileMeow owns Ctrl+F/H/R/P/O/V/S etc. Keep Edge's built-in
                // find/print/history accelerators out of the preview so the
                // native command routing is the single source of truth.
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.WebMessageReceived += OnWebMessageReceived;
                core.NavigationCompleted += OnNavigationCompleted;
                core.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e)
                {
                    e.Handled = true;
                    try { if (Host != null && !string.IsNullOrEmpty(e.Uri)) Host.OpenMarkdownLink(Tab, e.Uri); } catch { }
                };
                core.DownloadStarting += delegate(object s, CoreWebView2DownloadStartingEventArgs e) { e.Cancel = true; };
                core.ProcessFailed += delegate { if (!disposed && IsHandleCreated) { try { BeginInvoke((Action)(delegate { ShowFailure("WebView2 渲染进程异常退出，请重新打开当前 Markdown 标签。"); })); } catch { } } };
                core.Navigate(OfficeWebHost.Url("/markdown.html"));
            }
            catch (Exception ex) { ShowFailure("Markdown WebView2 初始化失败：" + ex.Message); }
        }

        private void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (disposed) return;
            if (!e.IsSuccess) ShowFailure("Markdown 页面加载失败：" + e.WebErrorStatus);
        }

        private void OnAcceleratorKeyPressed(object sender, CoreWebView2AcceleratorKeyPressedEventArgs e)
        {
            if (disposed || Host == null) return;
            if (e.KeyEventKind != CoreWebView2KeyEventKind.KeyDown && e.KeyEventKind != CoreWebView2KeyEventKind.SystemKeyDown) return;
            Keys modifiers = Control.ModifierKeys;
            if ((modifiers & Keys.Control) != Keys.Control) return;
            bool alt = (modifiers & Keys.Alt) == Keys.Alt;
            if (alt && e.VirtualKey != (uint)Keys.P) return;
            // WebView2 owns keyboard focus in preview mode. Forward app chords
            // from the CoreWebView2Controller event so Ctrl+F/H/S/V and the
            // other native commands behave exactly as they do in Scintilla.
            Keys key = (Keys)e.VirtualKey;
            if (Host.HandlePreviewShortcut(key, (modifiers & Keys.Shift) == Keys.Shift, alt)) e.Handled = true;
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (disposed) return;
            try
            {
                Dictionary<string, object> msg = json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
                if (msg == null) return;
                string type = msg.ContainsKey("type") && msg["type"] != null ? Convert.ToString(msg["type"]) : "";
                if (type == "ready")
                {
                    ready = true;
                    PostTheme();
                    FlushPending();
                }
                else if (type == "rendered")
                {
                    renderedCount++;
                    firstRenderDone = true;
                    lastError = "";
                    try
                    {
                        lastRenderMs = DoubleValue(msg, "ms");
                        lastScrollTop = DoubleValue(msg, "scrollTop");
                        lastScrollHeight = DoubleValue(msg, "scrollHeight");
                        lastClientHeight = DoubleValue(msg, "clientHeight");
                        lastTableCount = (int)DoubleValue(msg, "tableCount");
                    }
                    catch { }
                }
                else if (type == "error")
                {
                    lastError = msg.ContainsKey("message") && msg["message"] != null ? Convert.ToString(msg["message"]) : "Markdown 渲染失败";
                }
                else if (type == "open")
                {
                    string path = msg.ContainsKey("path") && msg["path"] != null ? Convert.ToString(msg["path"]) : "";
                    string hash = msg.ContainsKey("hash") && msg["hash"] != null ? Convert.ToString(msg["hash"]) : "";
                    if (Host != null && path.Length > 0) Host.OpenMarkdownLink(Tab, path + (hash.Length > 0 ? "#" + hash : ""));
                }
                else if (type == "setText")
                {
                    string text = msg.ContainsKey("text") && msg["text"] != null ? Convert.ToString(msg["text"]) : null;
                    if (text != null && Owner != null) Owner.ApplyMarkdownFromPreview(text);
                }
                else if (type == "setMode")
                {
                    string mode = msg.ContainsKey("mode") && msg["mode"] != null ? Convert.ToString(msg["mode"]) : "";
                    if (Owner != null && (mode == "source" || mode == "split" || mode == "preview")) Owner.SetMode(mode);
                }
            }
            catch { }
        }

        private static double DoubleValue(Dictionary<string, object> msg, string key)
        {
            object value;
            if (!msg.TryGetValue(key, out value) || value == null) return 0;
            try { return Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        private void FlushPending()
        {
            if (!ready || !pendingRender || disposed) return;
            pendingRender = false;
            SendRender(pendingKeepScroll);
        }

        private void SendRender(bool keepScroll)
        {
            if (core == null || disposed) return;
            try
            {
                Dictionary<string, object> opts = new Dictionary<string, object>();
                opts["keepScroll"] = keepScroll;
                Dictionary<string, object> st = new Dictionary<string, object>();
                st["fontSize"] = settings.FontSize;
                st["mdWidth"] = settings.MdWidth;
                st["wordWrap"] = settings.WordWrap;
                opts["settings"] = st;
                opts["baseDir"] = Tab != null && Tab.Path != null ? Path.GetDirectoryName(Tab.Path) : "";
                opts["sep"] = "\\";
                Dictionary<string, object> msg = new Dictionary<string, object>();
                msg["type"] = "render";
                msg["text"] = markdown;
                msg["options"] = opts;
                core.PostWebMessageAsJson(json.Serialize(msg));
            }
            catch (Exception ex) { lastError = ex.Message; }
        }

        private void PostTheme()
        {
            if (core == null || disposed) return;
            try
            {
                Dictionary<string, object> msg = new Dictionary<string, object>();
                msg["type"] = "theme";
                msg["theme"] = Palette.Current.IsLight ? "light" : "dark";
                core.PostWebMessageAsJson(json.Serialize(msg));
            }
            catch { }
        }

        private void ShowFailure(string message)
        {
            if (disposed) return;
            lastError = message ?? "Markdown WebView2 不可用";
            try { web.Visible = false; } catch { }
            failure.Text = lastError;
            failure.Visible = true;
            failure.BringToFront();
        }

        internal string TestExecute(string script, int timeoutMs)
        {
            if (core == null || disposed) return null;
            Task<string> task = core.ExecuteScriptAsync(script);
            DateTime until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (!task.IsCompleted && DateTime.UtcNow < until && !disposed)
            {
                Application.DoEvents();
                Thread.Sleep(12);
            }
            if (!task.IsCompleted) return null;
            try { return task.Result; } catch { return null; }
        }

        /// <summary>
        /// A hidden preview (another tab is active, or the editor is in source
        /// mode) is put to sleep the same way Edge sleeps a background tab.
        /// TrySuspendAsync lets Windows reclaim the renderer's working set and
        /// stops its timers; Resume() happens before the preview is shown again.
        /// </summary>
        internal void SuspendForBackground()
        {
            if (disposed || core == null || !firstRenderDone) return;
            // Hiding an ancestor does not always flip the WebView2 wrapper's
            // own visibility flag.  Hide its immediate child explicitly so
            // the native controller reports IsVisible=false.
            try { web.Visible = false; } catch { }
            try { if (controller != null) controller.IsVisible = false; } catch { }
            suspendTrace = "start visible=" + Visible + " controller=" + (controller == null ? "null" : controller.IsVisible.ToString());
            // Do the waits in a WinForms timer, which stays on the UI thread.
            // A Task.Delay continuation here has no WindowsForms sync context
            // in the test runner's message loop and would touch COM off-thread.
            if (suspendTimer == null)
            {
                suspendTimer = new System.Windows.Forms.Timer();
                suspendTimer.Interval = 80;
                suspendTimer.Tick += SuspendTimerTick;
            }
            suspendChecks = 0;
            suspendTimer.Start();
        }

        private void StopSuspendTimer()
        {
            try { if (suspendTimer != null) suspendTimer.Stop(); } catch { }
        }

        private void SuspendTimerTick(object sender, EventArgs e)
        {
            if (disposed || core == null) { StopSuspendTimer(); return; }
            try
            {
                if (Visible || core.IsSuspended) { StopSuspendTimer(); return; }
                if (++suspendChecks > 100) { StopSuspendTimer(); return; }
                if (suspendPending) return;
                // VisibleChanged can arrive just before WebView2 pushes
                // IsVisible=false to its controller.  Wait until it is hidden.
                if (controller != null && controller.IsVisible) return;
                Task<bool> task = core.TrySuspendAsync();
                suspendPending = true;
                suspendTrace += " attempt=" + suspendChecks;
                task.ContinueWith(delegate(Task<bool> done)
                {
                    try
                    {
                        if (web.IsDisposed) return;
                        web.BeginInvoke((Action)(delegate
                        {
                            suspendPending = false;
                            if (disposed) return;
                            try
                            {
                                if (done.Status == TaskStatus.RanToCompletion)
                                {
                                    suspendTrace += " result=" + done.Result;
                                    if (done.Result)
                                    {
                                        StopSuspendTimer();
                                        // The tab may have been shown while the
                                        // asynchronous suspend request was in flight.
                                        if (Visible && core.IsSuspended) core.Resume();
                                    }
                                }
                                else suspendTrace += " task=" + done.Status;
                            }
                            catch { }
                        }));
                    }
                    catch { }
                });
            }
            catch (Exception ex)
            {
                suspendPending = false;
                suspendTrace += " error=" + ex.Message;
                suspendChecks += 30;
            }
        }

        internal void ResumeForVisible()
        {
            if (disposed || core == null) return;
            StopSuspendTimer();
            suspendPending = false;
            try { web.Visible = true; } catch { }
            try { if (controller != null) controller.IsVisible = true; } catch { }
            try { if (core.IsSuspended) core.Resume(); } catch { }
        }

        internal bool TestIsSuspended
        {
            get { try { return core != null && core.IsSuspended; } catch { return false; } }
        }

        internal string TestSuspendTrace { get { return suspendTrace; } }

        internal string GetPrintHtml(int timeoutMs)
        {
            if (core == null || disposed || !firstRenderDone) return null;
            string raw = TestExecute("(function(){var b=document.querySelector('#pane-preview .md-body');return b?b.outerHTML:'';})()", timeoutMs);
            if (raw == null) return null;
            try { return json.Deserialize<string>(raw) ?? ""; } catch { return null; }
        }

        internal bool TestPreviewShortcut(Keys key, bool shift)
        {
            return Host != null && Host.HandlePreviewShortcut(key, shift);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                disposed = true;
                try { if (suspendTimer != null) { suspendTimer.Stop(); suspendTimer.Dispose(); } } catch { }
                try { Palette.Changed -= OnPaletteChanged; } catch { }
                try { if (core != null) core.WebMessageReceived -= OnWebMessageReceived; } catch { }
                try { if (controller != null) controller.AcceleratorKeyPressed -= OnAcceleratorKeyPressed; } catch { }
                try { web.Dispose(); } catch { }
                try { failure.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
