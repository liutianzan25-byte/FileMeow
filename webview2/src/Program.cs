using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using WebView2Control = Microsoft.Web.WebView2.WinForms.WebView2;

namespace FileMeow.WebView2
{
    internal static class Program
    {
        private const string InstanceMutex = @"Local\FileMeow.WebView2";

        [STAThread]
        private static void Main(string[] args)
        {
            string file = PathFromArgs(args);
            string root = AppRoot();

            // Single instance: a second launch hands the file to the running app and exits.
            bool createdNew;
            using (var mutex = new Mutex(true, InstanceMutex, out createdNew))
            {
                if (!createdNew && HandOffToRunning(file))
                {
                    return;
                }
                // Either we own the instance, or the previous one died and left a
                // stale port file behind (force-closed, crash): start normally.

                var server = new HttpServer(root, VersionOf(root));
                int port = server.Start(4799);
                string url = "http://127.0.0.1:" + port + "/";

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(url, server, file));
            }
        }

        private static string PathFromArgs(string[] args)
        {
            foreach (var arg in args)
            {
                if (string.IsNullOrEmpty(arg) || arg.StartsWith("-")) continue;
                try { if (File.Exists(arg)) return Path.GetFullPath(arg); }
                catch { }
            }
            return null;
        }

        private static bool HandOffToRunning(string file)
        {
            try
            {
                string portText = File.ReadAllText(HttpServer.PortFile).Trim();
                int port;
                if (!int.TryParse(portText, out port)) return false;
                string body = "{\"path\":" + Json(file ?? "") + "}";
                var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(
                    "http://127.0.0.1:" + port + "/api/internal-open");
                request.Method = "POST";
                request.ContentType = "application/json";
                var bytes = System.Text.Encoding.UTF8.GetBytes(body);
                request.ContentLength = bytes.Length;
                using (var stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
                using (var response = request.GetResponse()) { }
                return true;
            }
            catch { return false; }
        }

        private static string Json(string value)
        {
            return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(value ?? "");
        }

        /// <summary>The folder that holds public/ — next to the exe, or two levels up in a source checkout.</summary>
        private static string AppRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            if (Directory.Exists(Path.Combine(dir, "public"))) return dir;
            string up = Path.GetFullPath(Path.Combine(dir, "..", ".."));
            if (Directory.Exists(Path.Combine(up, "public"))) return up;
            return dir;
        }

        private static string VersionOf(string root)
        {
            try
            {
                string pkg = Path.Combine(root, "package.json");
                if (File.Exists(pkg))
                {
                    var m = Regex.Match(File.ReadAllText(pkg), "\"version\"\\s*:\\s*\"([^\"]+)\"");
                    if (m.Success) return m.Groups[1].Value;
                }
            }
            catch { }
            return "";
        }
    }

    public sealed class MainForm : Form
    {
        private readonly string _url;
        private readonly HttpServer _server;
        private WebView2Control _web;
        private string _pendingOpen;
        private static readonly string LogPath = ResolveLogPath();

        private static string ResolveLogPath()
        {
            string overridden = Environment.GetEnvironmentVariable("FILEMEOW_WV2_LOG");
            if (!string.IsNullOrEmpty(overridden)) return Path.GetFullPath(overridden);
            try { return Path.Combine(AppPaths.DataDir, "host.log"); }
            catch { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "host.log"); }
        }

        /// <summary>Append-only diagnostics: the editor is a web page, so its console
        /// and navigation failures are the only thing available when a user reports a
        /// blank pane. Not a debugger — no DevTools protocol needed.</summary>
        private static void Log(string line)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
                File.AppendAllText(LogPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line + "\r\n",
                    new System.Text.UTF8Encoding(false));
            }
            catch { /* logging must never break the app */ }
        }

        public MainForm(string url, HttpServer server, string fileToOpen)
        {
            _url = url;
            _server = server;
            _pendingOpen = fileToOpen;
            Text = "FileMeow";
            Width = 1180;
            Height = 820;
            MinimumSize = new System.Drawing.Size(600, 520);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = System.Drawing.Color.FromArgb(16, 19, 23);

            _web = new WebView2Control();
            _web.Dock = DockStyle.Fill;
            _web.DefaultBackgroundColor = System.Drawing.Color.FromArgb(16, 19, 23);
            Controls.Add(_web);
            Load += OnLoaded;

            // A second launch (or "open with") arrives here as a file path.
            _server.OpenRequested += OnOpenRequested;
        }

        private async void OnLoaded(object sender, EventArgs e)
        {
            string stage = "init";
            string detected = "";
            try
            {
                // Probed writable folder: the profile lives here instead of a
                // hard-coded path that a redirected/acl'd profile can reject.
                string dataDir = AppPaths.DataDir;
                Directory.CreateDirectory(dataDir);
                Log("data dir: " + dataDir);
                foreach (string attempt in AppPaths.Attempts) Log("[paths] " + attempt);
                Directory.CreateDirectory(dataDir);
                try { detected = CoreWebView2Environment.GetAvailableBrowserVersionString(); }
                catch (Exception probeEx) { Log("[warn] runtime probe failed: " + probeEx.Message); }
                Log("WebView2 runtime: " + (string.IsNullOrEmpty(detected) ? "(not found)" : detected));

                // Several things can make environment creation fail (a stale or
                // ACL-locked profile folder being the usual one), so try the
                // documented path, then the default environment, then a fresh profile.
                CoreWebView2Environment env = null;
                stage = "CreateAsync(userDataFolder)";
                try { env = await CoreWebView2Environment.CreateAsync(null, dataDir); }
                catch (Exception ex) { Log("[warn] " + stage + " failed: 0x" + ex.HResult.ToString("X8") + " " + ex.Message); }

                if (env != null)
                {
                    stage = "EnsureCoreWebView2Async(env)";
                    try { await _web.EnsureCoreWebView2Async(env); }
                    catch (Exception ex)
                    {
                        Log("[warn] " + stage + " failed: 0x" + ex.HResult.ToString("X8") + " " + ex.Message);
                        env = null;
                    }
                }

                if (_web.CoreWebView2 == null)
                {
                    stage = "EnsureCoreWebView2Async(default)";
                    try { await _web.EnsureCoreWebView2Async(); }
                    catch (Exception ex) { Log("[warn] " + stage + " failed: 0x" + ex.HResult.ToString("X8") + " " + ex.Message); }
                }

                if (_web.CoreWebView2 == null)
                {
                    string alt = Path.Combine(dataDir, "profile-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
                    Directory.CreateDirectory(alt);
                    stage = "fresh profile " + alt;
                    var env2 = await CoreWebView2Environment.CreateAsync(null, alt);
                    await _web.EnsureCoreWebView2Async(env2);
                }
                if (_web.CoreWebView2 == null) throw new InvalidOperationException("CoreWebView2 is null after every strategy");

                var core = _web.CoreWebView2;
                Log("webview ready; navigating to " + _url);
                core.Settings.AreDevToolsEnabled = true;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = true;
                core.Settings.AreDefaultContextMenusEnabled = true;
                core.ProcessFailed += (s, args) => Log("[process-failed] " + args.ProcessFailedKind);
                // The shim forwards page errors through postMessage (WebView2 has no
                // ConsoleMessageReceived on this SDK build).
                core.WebMessageReceived += (s, args) => LogPageMessage(args.WebMessageAsJson);
                // Frames (the Office editor iframe) deliver postMessage to their own
                // CoreWebView2Frame, not to the top-level handler.
                core.FrameCreated += (s, args) =>
                {
                    var frame = args.Frame;
                    if (frame == null) return;
                    frame.WebMessageReceived += (fs, fe) => LogPageMessage(fe.WebMessageAsJson);
                    Log("frame created: " + frame.Name);
                };
                // The GenOffice editors expect Electron's preload (window.wordDesktop).
                // Inject the generated WebView2 shim into every document/frame before
                // any page script runs.
                try
                {
                    string bridgeDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bridge");
                    string[] shims = Directory.Exists(bridgeDir)
                        ? Directory.GetFiles(bridgeDir, "*.js")
                        : new string[0];
                    Array.Sort(shims, StringComparer.OrdinalIgnoreCase);
                    foreach (string shim in shims)
                    {
                        await core.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(shim));
                        Log("bridge shim injected: " + Path.GetFileName(shim) + " (" + new FileInfo(shim).Length + " bytes)");
                    }
                    if (shims.Length == 0) Log("[error] no bridge shims found in " + bridgeDir);
                }
                catch (Exception ex)
                {
                    Log("[error] shim injection failed: " + ex.Message);
                }
                core.NewWindowRequested += (s, args) => { args.Handled = true; };
                // The UI saves through /api/save; a browser download would mean a bug.
                core.DownloadStarting += (s, args) => { args.Cancel = true; };
                core.NavigationCompleted += (s, args) =>
                {
                    Log("navigation completed: success=" + args.IsSuccess + " status=" + args.WebErrorStatus);
                    OpenPendingFile();
                };

                core.Navigate(_url);
            }
            catch (Exception ex)
            {
                Log("[fatal] " + stage + ": 0x" + ex.HResult.ToString("X8") + " " + ex + "\r\n" + ex.StackTrace);
                MessageBox.Show(
                    "无法启动 WebView2 运行时。\r\n\r\n"
                    + "失败环节：" + stage + "\r\n"
                    + "已检测到运行时：" + (string.IsNullOrEmpty(detected) ? "未找到" : detected) + "\r\n"
                    + "错误：0x" + ex.HResult.ToString("X8") + " " + ex.Message
                    + "\r\n\r\n日志：" + LogPath,
                    "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        private void OnOpenRequested(string file)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(OnOpenRequested), file);
                return;
            }
            _pendingOpen = file;
            OpenPendingFile();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void OpenPendingFile()
        {
            if (string.IsNullOrEmpty(_pendingOpen)) return;
            var core = _web.CoreWebView2;
            if (core == null) return;
            string file = _pendingOpen;
            _pendingOpen = null;
            string script = "window.__peekOpen && window.__peekOpen(" + Program_Json(file) + ")";
            core.ExecuteScriptAsync(script);
        }

        private static string Program_Json(string value)
        {
            return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(value ?? "");
        }

        private static void LogPageMessage(string json)
        {
            try
            {
                if (!string.IsNullOrEmpty(json) && json.IndexOf("__fpLog", StringComparison.Ordinal) >= 0)
                    Log("[page] " + json);
            }
            catch { }
        }

        private bool _closeConfirmed;
        private readonly System.Web.Script.Serialization.JavaScriptSerializer _json =
            new System.Web.Script.Serialization.JavaScriptSerializer();

        /// <summary>
        /// The WebView2 host plays the part Electron's main process played: before
        /// the window closes, ask the page for its dirty tabs and let the user save.
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_closeConfirmed || e.CloseReason != CloseReason.UserClosing)
            {
                base.OnFormClosing(e);
                return;
            }
            e.Cancel = true;
            BeginInvoke(new Action(async () => await ConfirmCloseAsync()));
        }

        private async Task ConfirmCloseAsync()
        {
            try
            {
                var core = _web == null ? null : _web.CoreWebView2;
                if (core == null) { CloseNow(); return; }
                string raw = await core.ExecuteScriptAsync(
                    "JSON.stringify(window.__filemeowDirtyCheck ? window.__filemeowDirtyCheck() : [])");
                var dirty = ParseDirty(raw);
                if (dirty.Count == 0) { CloseNow(); return; }

                var names = string.Join("\r\n", dirty.ConvertAll(d => "  · " + d));
                var choice = MessageBox.Show(
                    "有 " + dirty.Count + " 个文件未保存：\r\n\r\n" + names + "\r\n\r\n是否保存后退出？",
                    "FileMeow",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);
                if (choice == DialogResult.Cancel) return;
                if (choice == DialogResult.Yes)
                {
                    await core.ExecuteScriptAsync("window.__filemeowSaveAllDirty ? window.__filemeowSaveAllDirty() : 0");
                    // saves run sequentially in the page; give the last write time to land
                    await Task.Delay(1500);
                }
                CloseNow();
            }
            catch
            {
                CloseNow();
            }
        }

        private List<string> ParseDirty(string raw)
        {
            var names = new List<string>();
            try
            {
                // ExecuteScriptAsync returns JSON; JSON.stringify() in the page makes
                // it a JSON string, so unwrap one level when needed.
                var outer = _json.Deserialize<object>(raw ?? "[]");
                string inner = outer as string ?? raw;
                var arr = _json.Deserialize<object[]>(inner ?? "[]");
                foreach (var item in arr ?? new object[0])
                {
                    var dict = item as Dictionary<string, object>;
                    if (dict == null) continue;
                    object name;
                    names.Add(dict.TryGetValue("name", out name) ? Convert.ToString(name) : "(未命名)");
                }
            }
            catch { }
            return names;
        }

        private void CloseNow()
        {
            _closeConfirmed = true;
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { _server.Stop(); } catch { }
            base.OnFormClosed(e);
        }
    }
}
