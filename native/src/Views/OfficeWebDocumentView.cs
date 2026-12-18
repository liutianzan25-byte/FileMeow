using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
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
    /// Loopback service and WebView2 runtime shared by office tabs.  The server
    /// is the already tested C# port of the old FileMeow web host, trimmed to
    /// what the in-tab Office views need (static renderer assets, file bytes,
    /// Word RPC bridge).  It starts only after the first Office tab is opened.
    /// </summary>
    public static class OfficeWebHost
    {
        private static readonly object Gate = new object();
        private static HttpServer server;
        private static int port;
        private static string root;
        private static string runtimeVersion;
        private static bool runtimeProbed;

        public static string FindRoot()
        {
            List<string> candidates = new List<string>();
            string overridden = Environment.GetEnvironmentVariable("FILEMEOW_OFFICE_ROOT");
            if (!string.IsNullOrEmpty(overridden)) candidates.Add(Path.GetFullPath(overridden));
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            candidates.Add(Path.Combine(baseDir, "office-module"));
            candidates.Add(baseDir);
            foreach (string candidate in candidates)
            {
                try
                {
                    string full = Path.GetFullPath(candidate);
                    if (File.Exists(Path.Combine(full, "public", "office-embed.html"))
                        && File.Exists(Path.Combine(full, "office", "renderer", "word.html"))
                        && File.Exists(Path.Combine(full, "bridge", "word-desktop-shim.js")))
                        return full;
                }
                catch { }
            }
            return null;
        }

        public static string RuntimeVersion()
        {
            lock (Gate)
            {
                if (runtimeProbed) return runtimeVersion;
                runtimeProbed = true;
                try { runtimeVersion = CoreWebView2Environment.GetAvailableBrowserVersionString() ?? ""; }
                catch { runtimeVersion = ""; }
                return runtimeVersion;
            }
        }

        public static bool IsAvailable()
        {
            return FindRoot() != null && RuntimeVersion().Length > 0;
        }

        public static string ProfileDir
        {
            get
            {
                // AppPaths probes real write access (LocalAppData, TEMP, then the
                // app folder) before returning a folder, so this also works in
                // portability / sandboxed-profile setups.
                return Path.Combine(AppPaths.DataDir, "office-webview");
            }
        }

        public static void EnsureStarted()
        {
            lock (Gate)
            {
                if (server != null) return;
                string found = FindRoot();
                if (found == null) throw new InvalidOperationException("未找到随程序分发的 Office WebView2 资源（office-module）");
                HttpServer started = new HttpServer(found, AppInfo.Version);
                int bound = started.Start(4860);
                server = started;
                port = bound;
                root = found;
            }
        }

        public static string Url(string relativePath)
        {
            EnsureStarted();
            lock (Gate)
            {
                return "http://127.0.0.1:" + port.ToString() + relativePath;
            }
        }

        public static int Port
        {
            get { lock (Gate) { return port; } }
        }

        public static void SetTheme(string theme)
        {
            HttpServer current;
            lock (Gate) { current = server; }
            if (current != null)
            {
                try { current.SetOfficeTheme(theme); } catch { }
            }
        }

        public static void Shutdown()
        {
            HttpServer current;
            lock (Gate)
            {
                current = server;
                server = null;
                port = 0;
            }
            if (current != null) { try { current.Stop(); } catch { } }
        }
    }

    /// <summary>
    /// Native tab backed by an in-process WebView2.  Word loads the complete
    /// GenOffice editor through the ported desktop shim; Excel and PowerPoint
    /// load FileMeow's original rich preview renderers through office-embed.html.
    /// Only the Office tab owns a browser control; the rest of the app stays
    /// native and does not load WebView2.
    /// </summary>
    public sealed class OfficeWebDocumentView : DocumentView
    {
        private const string HostBridgeScript =
            "(function(){\n" +
            "  try {\n" +
            "    window.addEventListener('error', function(e){\n" +
            "      try { window.chrome.webview.postMessage({type:'page-error', message:String((e && e.message) || 'script error')}); } catch(_){}\n" +
            "    }, true);\n" +
            "    window.addEventListener('unhandledrejection', function(e){\n" +
            "      try { var r=e && e.reason; window.chrome.webview.postMessage({type:'page-error', message:String((r && r.message) || r || 'unhandled rejection')}); } catch(_){}\n" +
            "    });\n" +
            "  } catch(_){}\n" +
            "})();";

        private const string SaveHookScript =
            "(function(){\n" +
            "  if (window.__filemeowNativeSaveHook) return true;\n" +
            "  var orig = window.__fpSave;\n" +
            "  if (typeof orig !== 'function') return false;\n" +
            "  window.__fpSave = function(){\n" +
            "    try { window.chrome.webview.postMessage({type:'save-started'}); } catch(_){}\n" +
            "    return orig.apply(this, arguments);\n" +
            "  };\n" +
            "  window.__filemeowNativeSaveHook = true;\n" +
            "  return true;\n" +
            "})()";

        private readonly WebView2Control web = new WebView2Control();
        private readonly System.Windows.Forms.Timer pollTimer = new System.Windows.Forms.Timer();
        private readonly Panel failurePanel = new Panel();
        private readonly Label failureTitle = new Label();
        private readonly Label failureDetail = new Label();
        private readonly Button fallbackButton = new Button();
        private readonly Button retryButton = new Button();
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly string engineKind;
        private readonly string pageId = Guid.NewGuid().ToString("N");
        private readonly bool editable;
        private readonly bool fullEditor;
        private readonly string originalPath;
        private CoreWebView2 core;
        private bool initRequested;
        private bool disposed;
        private bool ready;
        private bool failed;
        private bool liteInjected;
        private bool saveHookInstalled;
        private bool pollBusy;
        private bool savedHashSyncPending;
        private string savedHash;
        private string lastHash;
        private string errorText = "";
        private string pageErrorNote = "";
        private string readyDetail = "";
        private DateTime loadStartedUtc;
        private DateTime savedHashSyncAt = DateTime.MinValue;
        private int loadGeneration;

        public bool IsReady { get { return ready && !failed && !disposed; } }
        public bool HasFailed { get { return failed; } }
        public string ErrorText { get { return errorText; } }
        public string EngineKind { get { return engineKind; } }
        public bool IsEditableEngine { get { return editable; } }

        public override bool CanSave { get { return editable; } }
        public override string ActiveMode { get { return "webview"; } }

        public override string StatusDetail
        {
            get
            {
                if (failed || errorText.Length > 0) return "WebView2 Office 不可用 · 可切换原生预览";
                if (!ready) return "WebView2 Office 正在加载…";
                if (fullEditor)
                {
                    return "WebView2 " + EngineLabel + " 编辑器 · " + (IsDirty ? "有未保存修改" : "已保存")
                        + (readyDetail.Length > 0 ? " · " + readyDetail : "");
                }
                return EngineLabel + " WebView2 富预览 · 只读"
                    + (readyDetail.Length > 0 ? " · " + readyDetail : "");
            }
        }

        private string EngineLabel
        {
            get { return engineKind == "word" ? "Word" : (engineKind == "slides" ? "PowerPoint" : "Excel"); }
        }

        public override string CursorDetail
        {
            get
            {
                if (failed) return "WebView2 不可用 · 可切换原生只读预览";
                if (fullEditor) return "WebView2 · Ctrl+S 保存 · Ctrl+Z/Y 撤销/重做";
                return "WebView2 富预览 · 只读";
            }
        }

        public static bool Supports(TabItem tab)
        {
            if (tab == null || tab.Path == null) return false;
            string ext = FileClassifier.ExtOf(tab.Path);
            return ext == "docx" || ext == "xlsx" || ext == "xlsm" || ext == "pptx";
        }

        public OfficeWebDocumentView(TabItem tab, MainForm host)
        {
            Tab = tab; Host = host;
            originalPath = tab.Path ?? "";
            string ext = FileClassifier.ExtOf(originalPath);
            engineKind = ext == "docx" ? "word" : (ext == "pptx" ? "slides" : "sheets");
            fullEditor = engineKind == "word" || OfficeEditHost.IsAvailable();
            editable = fullEditor;
            BackColor = Palette.Current.Bg;
            DoubleBuffered = true;

            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = Palette.Current.Bg;
            web.Visible = true;
            Controls.Add(web);

            failurePanel.Dock = DockStyle.Fill;
            failurePanel.BackColor = Palette.Current.Bg;
            failurePanel.Visible = false;
            failureTitle.Text = "Office WebView2 模块暂时不可用";
            failureTitle.AutoSize = false;
            failureTitle.Font = new Font(UiFonts.Family, 13f, FontStyle.Bold);
            failureTitle.ForeColor = Palette.Current.Text;
            failureDetail.AutoSize = false;
            failureDetail.ForeColor = Palette.Current.TextMuted;
            failureDetail.Font = new Font(UiFonts.Family, 9.5f);
            fallbackButton.Text = "使用原生只读预览";
            fallbackButton.FlatStyle = FlatStyle.Flat;
            fallbackButton.BackColor = Palette.Current.Card;
            fallbackButton.ForeColor = Palette.Current.Text;
            fallbackButton.FlatAppearance.BorderColor = Palette.Current.Border;
            fallbackButton.Click += delegate { SwitchToNative(); };
            retryButton.Text = "重试 WebView2";
            retryButton.FlatStyle = FlatStyle.Flat;
            retryButton.BackColor = Palette.Current.Card;
            retryButton.ForeColor = Palette.Current.Text;
            retryButton.FlatAppearance.BorderColor = Palette.Current.Border;
            retryButton.Click += delegate { RetryWebView(); };
            failurePanel.Controls.Add(failureTitle);
            failurePanel.Controls.Add(failureDetail);
            failurePanel.Controls.Add(fallbackButton);
            failurePanel.Controls.Add(retryButton);
            failurePanel.Resize += delegate { LayoutFailurePanel(); };
            Controls.Add(failurePanel);
            failurePanel.BringToFront();
            LayoutFailurePanel();

            pollTimer.Interval = 650;
            pollTimer.Tick += PollTimerTick;
            VisibleChanged += delegate { if (Visible) EnsureInitialize(); };
            HandleCreated += delegate { EnsureInitialize(); };
            Palette.Changed += OnPaletteChanged;
        }

        private void LayoutFailurePanel()
        {
            int w = Math.Max(320, UiDpi.Lp(failurePanel.ClientSize.Width));
            int h = Math.Max(220, UiDpi.Lp(failurePanel.ClientSize.Height));
            int cardW = Math.Min(560, Math.Max(300, w - 72));
            int cardH = 184;
            int x = (w - cardW) / 2, y = Math.Max(30, (h - cardH) / 2);
            failureTitle.Bounds = UiDpi.P(new Rectangle(x + 24, y + 22, cardW - 48, 32));
            failureDetail.Bounds = UiDpi.P(new Rectangle(x + 24, y + 58, cardW - 48, 58));
            int bw = 132;
            fallbackButton.Bounds = UiDpi.P(new Rectangle(x + 24, y + 132, bw, 32));
            retryButton.Bounds = UiDpi.P(new Rectangle(x + 24 + bw + 10, y + 132, 112, 32));
        }

        private void OnPaletteChanged(object sender, EventArgs e)
        {
            BackColor = Palette.Current.Bg;
            web.DefaultBackgroundColor = Palette.Current.Bg;
            failurePanel.BackColor = Palette.Current.Bg;
            failureTitle.ForeColor = Palette.Current.Text;
            failureDetail.ForeColor = Palette.Current.TextMuted;
            fallbackButton.BackColor = Palette.Current.Card;
            fallbackButton.ForeColor = Palette.Current.Text;
            fallbackButton.FlatAppearance.BorderColor = Palette.Current.Border;
            retryButton.BackColor = Palette.Current.Card;
            retryButton.ForeColor = Palette.Current.Text;
            retryButton.FlatAppearance.BorderColor = Palette.Current.Border;
            ApplyTheme();
        }

        public override void ApplyTheme()
        {
            if (disposed) return;
            string theme = Palette.Current.IsLight ? "light" : "dark";
            if (fullEditor && engineKind != "word") OfficeEditHost.SetTheme(theme);
            else OfficeWebHost.SetTheme(theme);
            if (ready && core != null && !fullEditor)
            {
                try { core.ExecuteScriptAsync("window.__officeSetTheme && window.__officeSetTheme('" + theme + "')"); } catch { }
            }
            Invalidate(true);
        }

        private void EnsureInitialize()
        {
            if (disposed || initRequested || !IsHandleCreated) return;
            initRequested = true;
            loadStartedUtc = DateTime.UtcNow;
            BeginInvoke((Action)InitializeWebViewAsync);
        }

        private async void InitializeWebViewAsync()
        {
            if (disposed) return;
            try
            {
                string found = OfficeWebHost.FindRoot();
                if (found == null) { Fail("未找到 office-module 资源，请使用完整安装包。"); return; }
                if (OfficeWebHost.RuntimeVersion().Length == 0)
                {
                    Fail("未检测到系统 WebView2 Runtime。请安装 Microsoft Edge WebView2 Runtime 后重试。");
                    return;
                }

                string dataDir = OfficeWebHost.ProfileDir;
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
                    // A readable profile is the usual cause of an environment
                    // failure. Try a fresh sibling folder once before giving up.
                    string alt = Path.Combine(Path.GetDirectoryName(dataDir), "office-webview-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    try
                    {
                        Directory.CreateDirectory(alt);
                        env = await CoreWebView2Environment.CreateAsync(null, alt);
                        await web.EnsureCoreWebView2Async(env);
                    }
                    catch (Exception ex) { lastError = ex; }
                }
                if (disposed) return;
                if (web.CoreWebView2 == null)
                    throw lastError ?? new InvalidOperationException("CoreWebView2 初始化失败");

                core = web.CoreWebView2;
                // WebView2 may be created while WinForms is still using its logical
                // bounds; pin the rasterization scale to the same device scale so
                // Office text is rendered at native panel resolution.
                try
                {
                    System.Reflection.FieldInfo ctlField = web.GetType().GetField("_coreWebView2Controller", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    object ctl = ctlField == null ? null : ctlField.GetValue(web);
                    System.Reflection.PropertyInfo rs = ctl == null ? null : ctl.GetType().GetProperty("RasterizationScale");
                    if (rs != null && rs.CanWrite) rs.SetValue(ctl, (double)UiDpi.Scale, null);
                }
                catch { }
                bool nodeEditor = fullEditor && engineKind != "word";
                if (nodeEditor)
                {
                    try { OfficeEditHost.EnsureStarted(); }
                    catch (Exception ex) { Fail("Office 编辑宿主启动失败：" + ex.Message); return; }
                }
                core.Settings.AreDevToolsEnabled = true;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = true;
                core.Settings.AreDefaultContextMenusEnabled = true;
                core.ProcessFailed += OnProcessFailed;
                core.WebMessageReceived += OnWebMessageReceived;
                core.NavigationCompleted += OnNavigationCompleted;
                core.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
                core.DownloadStarting += delegate(object s, CoreWebView2DownloadStartingEventArgs e) { e.Cancel = true; };
                if (engineKind == "slides" && nodeEditor)
                {
                    core.AddWebResourceRequestedFilter("genoffice-slide-media://*", CoreWebView2WebResourceContext.All);
                    core.WebResourceRequested += OnWebResourceRequested;
                }

                if (nodeEditor)
                {
                    string browserPreload = Path.Combine(found, "office-host", "browser-" + engineKind + ".js");
                    if (!File.Exists(browserPreload)) { Fail("缺少 Office 预加载桥：" + browserPreload); return; }
                    await core.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(browserPreload, Encoding.UTF8));
                }
                else
                {
                    await core.AddScriptToExecuteOnDocumentCreatedAsync(HostBridgeScript);
                    if (engineKind == "word")
                    {
                        string bridgeDir = Path.Combine(found, "bridge");
                        if (Directory.Exists(bridgeDir))
                        {
                            string[] shims = Directory.GetFiles(bridgeDir, "*.js");
                            Array.Sort(shims, StringComparer.OrdinalIgnoreCase);
                            foreach (string shim in shims)
                                await core.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(shim, Encoding.UTF8));
                        }
                    }
                }
                if (disposed) return;

                string theme = Palette.Current.IsLight ? "light" : "dark";
                if (nodeEditor) OfficeEditHost.SetTheme(theme);
                else OfficeWebHost.SetTheme(theme);
                string token = Guid.NewGuid().ToString("N");
                loadGeneration++;
                string relative;
                string navigateUrl;
                if (nodeEditor)
                {
                    relative = "/office/renderer/" + engineKind + ".html?file=" + Uri.EscapeDataString(originalPath)
                        + "&peekTheme=" + theme + "&hostPage=" + Uri.EscapeDataString(pageId) + "&fpToken=" + token;
                    navigateUrl = OfficeEditHost.Url(relative);
                }
                else if (engineKind == "word")
                {
                    relative = "/office/renderer/word.html?file=" + Uri.EscapeDataString(originalPath)
                        + "&peekTheme=" + theme + "&fpToken=" + token;
                    navigateUrl = OfficeWebHost.Url(relative);
                }
                else
                {
                    relative = "/office-embed.html?path=" + Uri.EscapeDataString(originalPath)
                        + "&kind=" + engineKind + "&theme=" + theme + "&fpToken=" + token;
                    navigateUrl = OfficeWebHost.Url(relative);
                }
                loadStartedUtc = DateTime.UtcNow;
                core.Navigate(navigateUrl);
                pollTimer.Start();
            }
            catch (Exception ex)
            {
                Fail("WebView2 初始化失败：" + ex.Message);
            }
        }

        private void OnProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            if (disposed) return;
            if (IsHandleCreated) BeginInvoke((Action)(delegate { Fail("WebView2 进程异常退出：" + e.ProcessFailedKind); }));
        }

        private void OnWebResourceRequested(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            if (disposed || core == null) return;
            string uri = e.Request == null ? null : e.Request.Uri;
            if (string.IsNullOrEmpty(uri) || !uri.StartsWith("genoffice-slide-media://", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                byte[] data;
                string contentType;
                if (OfficeEditHost.FetchMedia(uri, out data, out contentType) && data != null)
                {
                    MemoryStream stream = new MemoryStream(data, false);
                    string headers = "Content-Type: " + contentType + "\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: *\r\n";
                    e.Response = core.Environment.CreateWebResourceResponse(stream, 200, "OK", headers);
                }
                else
                {
                    e.Response = core.Environment.CreateWebResourceResponse(null, 404, "Not Found", "Cache-Control: no-store\r\n");
                }
            }
            catch { }
        }

        private async void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (disposed) return;
            if (!e.IsSuccess)
            {
                Fail("WebView2 页面加载失败：" + e.WebErrorStatus);
                return;
            }
            if (!fullEditor) return; // rich preview posts ready after rendering
            try
            {
                await Task.Delay(engineKind == "word" ? 140 : 450);
                if (disposed || core == null) return;
                string root = OfficeWebHost.FindRoot();
                if (root == null) return;
                string litePath = Path.Combine(root, "public", "js", "render", "compact", engineKind + ".js");
                if (!File.Exists(litePath)) { Fail("缺少 " + EngineLabel + " 编辑器精简工具栏脚本。"); return; }
                await core.ExecuteScriptAsync(File.ReadAllText(litePath, Encoding.UTF8));
                liteInjected = true;
            }
            catch (Exception ex)
            {
                if (!disposed) pageErrorNote = ex.Message;
            }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (disposed) return;
            try
            {
                Dictionary<string, object> msg = json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
                if (msg == null) return;
                string type = msg.ContainsKey("type") ? Convert.ToString(msg["type"]) : "";
                if (type == "ready")
                {
                    readyDetail = "";
                    if (msg.ContainsKey("detail") && msg["detail"] != null) readyDetail = Convert.ToString(msg["detail"]);
                    MarkReady();
                }
                else if (type == "fatal")
                {
                    string message = msg.ContainsKey("message") && msg["message"] != null ? Convert.ToString(msg["message"]) : "未知错误";
                    Fail(message);
                }
                else if (type == "save-started")
                {
                    if (Host != null) Host.MarkSelfWrite(Tab, 5000);
                    savedHashSyncPending = true;
                    savedHashSyncAt = DateTime.UtcNow.AddMilliseconds(900);
                }
                else if (type == "page-error")
                {
                    string message = msg.ContainsKey("message") && msg["message"] != null ? Convert.ToString(msg["message"]) : "";
                    if (message.Length > 0) pageErrorNote = message;
                }
            }
            catch { }
        }

        private async void PollTimerTick(object sender, EventArgs e)
        {
            if (disposed || core == null || pollBusy) return;
            pollBusy = true;
            try
            {
                if (!ready && !failed)
                {
                    if (fullEditor && engineKind != "word")
                    {
                        string probe = "(function(){var r=document.getElementById('root');"
                            + "return {preload:!!window.__filemeowPreloadInstalled,lite:window.__fpLite||'',mounted:!!(r&&r.childElementCount>0),title:document.title};})()";
                        string raw = await core.ExecuteScriptAsync(probe);
                        if (disposed) return;
                        Dictionary<string, object> info = null;
                        try { info = json.Deserialize<Dictionary<string, object>>(raw); } catch { }
                        if (info != null && info.ContainsKey("preload") && JsonBool(info["preload"])
                            && info.ContainsKey("lite") && Convert.ToString(info["lite"]) == engineKind
                            && info.ContainsKey("mounted") && JsonBool(info["mounted"]))
                        {
                            MarkReady();
                        }
                    }
                    else if (engineKind == "word" && liteInjected)
                    {
                        string probe = "(function(){var app=document.querySelector('.app')||document.querySelector('.app-shell');"
                            + "return {lite:window.__fpLite||'',app:!!app,save:typeof window.__fpSave==='function',body:document.body?document.body.className:''};})()";
                        string raw = await core.ExecuteScriptAsync(probe);
                        if (disposed) return;
                        Dictionary<string, object> info = null;
                        try { info = json.Deserialize<Dictionary<string, object>>(raw); } catch { }
                        bool appReady = info != null && info.ContainsKey("lite") && Convert.ToString(info["lite"]) == "word"
                            && info.ContainsKey("app") && JsonBool(info["app"])
                            && info.ContainsKey("save") && JsonBool(info["save"])
                            && info.ContainsKey("body") && Convert.ToString(info["body"]).IndexOf("fp-ready", StringComparison.Ordinal) >= 0;
                        if (appReady)
                        {
                            try
                            {
                                string hookRaw = await core.ExecuteScriptAsync(SaveHookScript);
                                saveHookInstalled = string.Equals((hookRaw ?? "").Trim(), "true", StringComparison.OrdinalIgnoreCase);
                            }
                            catch { }
                            MarkReady();
                        }
                    }
                    if (!ready && (DateTime.UtcNow - loadStartedUtc).TotalSeconds > 28)
                    {
                        Fail("Office WebView2 内容加载超时"
                            + (pageErrorNote.Length > 0 ? "：" + pageErrorNote : ""));
                        return;
                    }
                }

                if (ready && fullEditor && engineKind == "word")
                {
                    if (!saveHookInstalled)
                    {
                        try
                        {
                            string hookRaw = await core.ExecuteScriptAsync(SaveHookScript);
                            saveHookInstalled = string.Equals((hookRaw ?? "").Trim(), "true", StringComparison.OrdinalIgnoreCase);
                        }
                        catch { }
                        if (disposed) return;
                    }
                    string rawHash = await core.ExecuteScriptAsync("window.__fpDocHash ? window.__fpDocHash() : null");
                    if (disposed) return;
                    string hash = JsonStringOrNull(rawHash);
                    if (!string.IsNullOrEmpty(hash))
                    {
                        lastHash = hash;
                        if (savedHash == null) savedHash = hash;
                        if (savedHashSyncPending && DateTime.UtcNow >= savedHashSyncAt)
                        {
                            savedHashSyncPending = false;
                            string sample = hash;
                            await Task.Delay(260);
                            if (disposed) return;
                            string again = JsonStringOrNull(await core.ExecuteScriptAsync("window.__fpDocHash ? window.__fpDocHash() : null"));
                            if (again != null && again == sample)
                            {
                                savedHash = again;
                                SetDirty(false);
                            }
                            else
                            {
                                SetDirty(again != null && again != savedHash);
                            }
                        }
                        else if (!savedHashSyncPending)
                        {
                            SetDirty(hash != savedHash);
                        }
                    }
                }
                else if (ready && fullEditor)
                {
                    try { SetDirty(OfficeEditHost.GetDirty(pageId)); }
                    catch { /* keep the last known dirty state if the sidecar is busy */ }
                }
            }
            catch { /* navigation in flight or editor is swapping DOM */ }
            finally { pollBusy = false; }
        }

        private static bool JsonBool(object value)
        {
            if (value is bool) return (bool)value;
            return value != null && string.Equals(Convert.ToString(value), "true", StringComparison.OrdinalIgnoreCase);
        }

        private string JsonStringOrNull(string raw)
        {
            if (string.IsNullOrEmpty(raw) || raw == "null" || raw == "undefined") return null;
            try { return json.Deserialize<string>(raw); }
            catch { return null; }
        }

        private void MarkReady()
        {
            if (disposed || failed || ready) return;
            ready = true;
            errorText = "";
            web.Visible = true;
            failurePanel.Visible = false;
            NotifyStateChanged();
        }

        private void Fail(string message)
        {
            if (disposed) return;
            failed = true;
            ready = false;
            errorText = message ?? "WebView2 不可用";
            pollTimer.Stop();
            retryButton.Enabled = core != null;
            failureTitle.Text = "Office WebView2 模块暂时不可用";
            failureDetail.Text = errorText + "\r\n可以重试，或先使用原生只读预览。";
            try { web.Visible = false; } catch { }
            failurePanel.Visible = true;
            failurePanel.BringToFront();
            LayoutFailurePanel();
            NotifyStateChanged();
        }

        private void SwitchToNative()
        {
            if (Tab == null || Host == null || disposed) return;
            Tab.PreferNativeOffice = true;
            Host.SwitchOfficeViewToNative(Tab, "已切换到原生只读预览");
        }

        private void RetryWebView()
        {
            if (disposed || core == null) return;
            TryReload();
        }

        private bool TryReload()
        {
            if (core == null || disposed) return false;
            try
            {
                failed = false; ready = false; errorText = ""; pageErrorNote = "";
                web.Visible = true;
                failurePanel.Visible = false;
                savedHash = null; lastHash = null; savedHashSyncPending = false;
                saveHookInstalled = false;
                SetDirty(false);
                loadStartedUtc = DateTime.UtcNow;
                string theme = Palette.Current.IsLight ? "light" : "dark";
                if (fullEditor && engineKind != "word")
                {
                    OfficeEditHost.ClosePage(pageId);
                    OfficeEditHost.SetTheme(theme);
                }
                else OfficeWebHost.SetTheme(theme);
                core.Reload();
                pollTimer.Start();
                NotifyStateChanged();
                return true;
            }
            catch (Exception ex)
            {
                Fail("重新加载 WebView2 失败：" + ex.Message);
                return false;
            }
        }

        public override List<ModeOption> GetModes()
        {
            List<ModeOption> modes = new List<ModeOption>();
            modes.Add(new ModeOption("webview", "WebView"));
            modes.Add(new ModeOption("native", "原生只读"));
            return modes;
        }

        public override void SetMode(string key)
        {
            if (key == "native") SwitchToNative();
        }

        private string EvalStringSync(string script, int timeoutMs)
        {
            if (core == null || disposed) return null;
            Task<string> task = null;
            try { task = core.ExecuteScriptAsync(script); } catch { return null; }
            DateTime until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (!task.IsCompleted && DateTime.UtcNow < until && !disposed)
            {
                Application.DoEvents();
                Thread.Sleep(12);
            }
            if (!task.IsCompleted) return null;
            try { return JsonStringOrNull(task.Result); }
            catch { return null; }
        }

        /// <summary>Ask the editor for its current signature right now (close path).</summary>
        public void SyncDirtyFromPage()
        {
            if (!fullEditor || ready == false || disposed) return;
            if (engineKind != "word")
            {
                try { SetDirty(OfficeEditHost.GetDirty(pageId)); }
                catch { /* closing must not discard a known-unsaved document on a status hiccup */ }
                return;
            }
            if (core == null) return;
            string hash = EvalStringSync("window.__fpDocHash ? window.__fpDocHash() : null", 1200);
            if (string.IsNullOrEmpty(hash)) return;
            lastHash = hash;
            if (savedHash == null) savedHash = hash;
            else SetDirty(hash != savedHash);
        }

        public override void SaveTo(string path)
        {
            if (!fullEditor) throw new NotSupportedException("当前为只读 Office 富预览，不能直接保存。");
            if (!ready || disposed || core == null) throw new InvalidOperationException(EngineLabel + " 编辑器仍在加载，请稍后再保存。");
            if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(originalPath), StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException(EngineLabel + " WebView 当前只支持保存回原文件。");
            if (Host != null) Host.MarkSelfWrite(Tab, 12000);
            DateTime before = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            if (engineKind != "word")
            {
                try { OfficeEditHost.SavePage(pageId); }
                catch (Exception ex) { throw new InvalidOperationException(ex.Message, ex); }
                DateTime saveStartedAt = DateTime.UtcNow;
                DateTime saveWaitUntil = saveStartedAt.AddMilliseconds(15000);
                bool saveWritten = false;
                while (DateTime.UtcNow < saveWaitUntil && !disposed)
                {
                    Application.DoEvents();
                    Thread.Sleep(55);
                    try
                    {
                        if (File.Exists(path) && File.GetLastWriteTimeUtc(path) > before) { saveWritten = true; break; }
                    }
                    catch { }
                    bool hostClean = false;
                    try { hostClean = !OfficeEditHost.GetDirty(pageId); } catch { }
                    if ((DateTime.UtcNow - saveStartedAt).TotalMilliseconds > 500 && hostClean)
                    {
                        saveWritten = true;
                        break;
                    }
                }
                if (!saveWritten) throw new InvalidOperationException("未能确认 " + EngineLabel + " 文档已写入；请稍后重试。");
                DateTime clearUntil = DateTime.UtcNow.AddMilliseconds(3500);
                bool dirty = false;
                bool dirtyKnown = false;
                while (DateTime.UtcNow < clearUntil && !disposed)
                {
                    try { dirty = OfficeEditHost.GetDirty(pageId); dirtyKnown = true; }
                    catch { break; }
                    if (!dirty) break;
                    Application.DoEvents();
                    Thread.Sleep(80);
                }
                SetDirty(dirtyKnown ? dirty : false);
                if (Host != null) Host.MarkSelfWrite(Tab, 3500);
                return;
            }
            string raw = null;
            Task<string> task = core.ExecuteScriptAsync("(function(){try{return !!(window.__fpSave && window.__fpSave());}catch(e){return 'ERR:'+e.message;}})()");
            DateTime until = DateTime.UtcNow.AddMilliseconds(3000);
            while (!task.IsCompleted && DateTime.UtcNow < until && !disposed)
            {
                Application.DoEvents();
                Thread.Sleep(15);
            }
            if (task.IsCompleted) raw = task.Result;
            bool started = raw != null && raw.Trim() == "true";
            if (!started) throw new InvalidOperationException("Word 编辑器还没有准备好保存。");

            DateTime waitUntil = DateTime.UtcNow.AddMilliseconds(6000);
            bool written = false;
            while (DateTime.UtcNow < waitUntil && !disposed)
            {
                Application.DoEvents();
                Thread.Sleep(45);
                try
                {
                    if (File.Exists(path))
                    {
                        DateTime after = File.GetLastWriteTimeUtc(path);
                        if (after > before) { written = true; break; }
                    }
                }
                catch { }
            }
            if (!written) throw new InvalidOperationException("未能确认 Word 文档已写入；请稍后重试。");
            Thread.Sleep(140);
            string hash = EvalStringSync("window.__fpDocHash ? window.__fpDocHash() : null", 1500);
            if (!string.IsNullOrEmpty(hash)) savedHash = hash;
            savedHashSyncPending = false;
            lastHash = hash;
            SetDirty(false);
            if (Host != null) Host.MarkSelfWrite(Tab, 3000);
        }

        private void SetDirty(bool dirty)
        {
            if (disposed) return;
            if (IsDirty == dirty) return;
            IsDirty = dirty;
            NotifyStateChanged();
        }

        public override void FocusContent()
        {
            if (failurePanel.Visible) { try { fallbackButton.Focus(); } catch { } }
            else { try { web.Focus(); } catch { } }
        }

        public override void ReloadFromDisk()
        {
            if (disposed) return;
            if (IsDirty) return;
            if (core != null) TryReload();
        }

        /// <summary>Internal smoke-test hook: evaluate JS in this tab and return its JSON result.</summary>
        internal string TestExecute(string script, int timeoutMs)
        {
            if (core == null || disposed) return null;
            Task<string> task = core.ExecuteScriptAsync(script);
            DateTime until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (!task.IsCompleted && DateTime.UtcNow < until && !disposed)
            {
                Application.DoEvents();
                Thread.Sleep(15);
            }
            if (!task.IsCompleted) return null;
            try { return task.Result; } catch { return null; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                disposed = true;
                try { pollTimer.Stop(); pollTimer.Dispose(); } catch { }
                Palette.Changed -= OnPaletteChanged;
                try { if (core != null) core.WebMessageReceived -= OnWebMessageReceived; } catch { }
                if (fullEditor && engineKind != "word")
                {
                    try { OfficeEditHost.ClosePage(pageId); } catch { }
                }
                try { web.Dispose(); } catch { }
                try { failurePanel.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
