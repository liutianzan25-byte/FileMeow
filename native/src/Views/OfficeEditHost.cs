using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using FileMeow.Core;
using FileMeow.WebView2;

namespace FileMeow.Native
{
    /// <summary>
    /// Manages the on-demand Node.js sidecar that runs GenOffice's original
    /// Excel/PowerPoint main-process hosts.  WebView2 is the UI; this process
    /// only owns edit sessions, zip/xlsx parsing and saving.  It is started on
    /// the first full Excel/PPT editor tab and stopped with FileMeow.
    /// </summary>
    public static class OfficeEditHost
    {
        private static readonly object Gate = new object();
        private static readonly object LogLock = new object();
        private static Process process;
        private static StreamWriter logWriter;
        private static int port;
        private static bool stopping;
        private static int retainedEditors;

        private static string HostDir
        {
            get
            {
                string root = OfficeWebHost.FindRoot();
                return root == null ? null : Path.Combine(root, "office-host");
            }
        }

        public static bool IsAvailable()
        {
            string dir = HostDir;
            if (dir == null) return false;
            return File.Exists(Path.Combine(dir, "node.exe"))
                && File.Exists(Path.Combine(dir, "host.mjs"))
                && File.Exists(Path.Combine(dir, "electron-shim.mjs"))
                && File.Exists(Path.Combine(dir, "vendor", "main.mjs"))
                && File.Exists(Path.Combine(dir, "vendor", "sheets-main.mjs"))
                && File.Exists(Path.Combine(dir, "browser-sheets.js"))
                && File.Exists(Path.Combine(dir, "browser-slides.js"));
        }

        public static string Url(string relativePath)
        {
            EnsureStarted();
            lock (Gate)
            {
                if (port == 0) throw new InvalidOperationException("Office 编辑宿主尚未就绪");
                return "http://127.0.0.1:" + port + relativePath;
            }
        }

        public static void EnsureStarted()
        {
            lock (Gate)
            {
                if (stopping) throw new InvalidOperationException("Office 编辑宿主正在退出");
                if (process != null && !process.HasExited && port != 0) return;
                if (!IsAvailable()) throw new InvalidOperationException("未找到 office-host（Node 编辑宿主）运行文件");
                string dir = HostDir;
                string stateDir = Path.Combine(AppPaths.DataDir, "office-edit");
                Directory.CreateDirectory(stateDir);
                string portFile = Path.Combine(stateDir, "port.txt");
                string logFile = Path.Combine(stateDir, "office-edit-host.log");
                try { if (File.Exists(portFile)) File.Delete(portFile); } catch { }
                try
                {
                    logWriter = new StreamWriter(new FileStream(logFile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false));
                    logWriter.AutoFlush = true;
                }
                catch { logWriter = null; }

                string node = Path.Combine(dir, "node.exe");
                string script = Path.Combine(dir, "host.mjs");
                string officeRoot = OfficeWebHost.FindRoot();
                string args = Quote(script)
                    + " --office-root " + Quote(officeRoot)
                    + " --state-dir " + Quote(stateDir)
                    + " --port-file " + Quote(portFile)
                    + " --port 4900 --parent-pipe";
                ProcessStartInfo psi = new ProcessStartInfo(node, args);
                psi.WorkingDirectory = dir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.RedirectStandardInput = true;
                string tempDir = Path.Combine(stateDir, "temp");
                Directory.CreateDirectory(tempDir);
                psi.EnvironmentVariables["TEMP"] = tempDir;
                psi.EnvironmentVariables["TMP"] = tempDir;

                Process started = new Process();
                started.StartInfo = psi;
                started.EnableRaisingEvents = true;
                started.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) AppendLog("OUT " + e.Data); };
                started.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) AppendLog("ERR " + e.Data); };
                started.Exited += delegate
                {
                    lock (Gate)
                    {
                        if (ReferenceEquals(process, started)) { process = null; port = 0; }
                    }
                    AppendLog("office-host exited");
                };
                try
                {
                    started.Start();
                    started.BeginOutputReadLine();
                    started.BeginErrorReadLine();
                }
                catch (Exception ex)
                {
                    try { started.Dispose(); } catch { }
                    throw new InvalidOperationException("无法启动 Office 编辑宿主：" + ex.Message, ex);
                }
                process = started;
                port = 0;

                DateTime limit = DateTime.UtcNow.AddSeconds(25);
                int bound = 0;
                while (DateTime.UtcNow < limit)
                {
                    if (started.HasExited)
                        throw new InvalidOperationException("Office 编辑宿主启动后立即退出，请查看 " + logFile);
                    if (File.Exists(portFile))
                    {
                        try
                        {
                            string text = File.ReadAllText(portFile, Encoding.UTF8).Trim();
                            if (int.TryParse(text, out bound) && bound > 0) break;
                        }
                        catch { }
                    }
                    Thread.Sleep(70);
                }
                if (bound <= 0)
                {
                    try { started.Kill(); } catch { }
                    throw new InvalidOperationException("Office 编辑宿主启动超时，请查看 " + logFile);
                }
                port = bound;
            }
        }

        private static void AppendLog(string line)
        {
            lock (LogLock)
            {
                try
                {
                    if (logWriter != null) logWriter.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line);
                }
                catch { }
            }
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
        }

        private static string Request(string method, string path, string jsonBody, int timeoutMs)
        {
            int localPort;
            lock (Gate)
            {
                localPort = port;
                if (localPort == 0) throw new InvalidOperationException("Office 编辑宿主尚未启动");
            }
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + localPort + path);
            req.Method = method;
            req.Proxy = null;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.KeepAlive = false;
            if (jsonBody != null)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(jsonBody);
                req.ContentType = "application/json; charset=utf-8";
                req.ContentLength = bytes.Length;
                using (Stream s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
            }
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream rs = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(rs, Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            catch (WebException ex)
            {
                try
                {
                    if (ex.Response != null)
                        using (StreamReader sr = new StreamReader(ex.Response.GetResponseStream(), Encoding.UTF8))
                            return sr.ReadToEnd();
                }
                catch { }
                throw new InvalidOperationException("Office 编辑宿主请求失败：" + ex.Message, ex);
            }
        }

        public static bool GetDirty(string pageId)
        {
            string text = Request("GET", "/api/office/status?page=" + Uri.EscapeDataString(pageId), null, 1500);
            Dictionary<string, object> data = JsonUtil.ParseObject(text);
            if (data == null || !JsonUtil.Bool(data, "ok", false))
                throw new InvalidOperationException("Office 编辑宿主状态异常");
            return JsonUtil.Bool(data, "dirty", false);
        }

        public static void SavePage(string pageId)
        {
            string text = Request("POST", "/api/office/save?page=" + Uri.EscapeDataString(pageId), "{}", 15000);
            Dictionary<string, object> data = JsonUtil.ParseObject(text);
            if (data == null || !JsonUtil.Bool(data, "ok", false))
                throw new InvalidOperationException(data == null ? "Office 编辑宿主返回异常" : JsonUtil.Str(data, "error", "保存失败"));
        }

        public static void ClosePage(string pageId)
        {
            if (string.IsNullOrEmpty(pageId)) return;
            try { Request("POST", "/api/office/close?page=" + Uri.EscapeDataString(pageId), "{}", 1500); }
            catch { }
        }

        /// <summary>
        /// Deliver one of the original Electron menu actions to a full editor.
        /// Excel and PowerPoint carry their own print preview in the renderer;
        /// the shell only has to ask the same menu channel the old host used.
        /// </summary>
        public static void SendMenuCommand(string pageId, string kind, string action)
        {
            if (string.IsNullOrEmpty(pageId) || string.IsNullOrEmpty(action)) return;
            string channel = kind == "slides" ? "slides:menu" : "menu:action";
            string path = "/api/office/push?page=" + Uri.EscapeDataString(pageId)
                + "&kind=" + Uri.EscapeDataString(kind ?? "sheets");
            string body = "{\"channel\":\"" + channel + "\",\"args\":[\"" + action.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"]}";
            string reply = Request("POST", path, body, 2500);
            Dictionary<string, object> data = JsonUtil.ParseObject(reply);
            if (data == null || !JsonUtil.Bool(data, "ok", false))
                throw new InvalidOperationException("Office 编辑器未接受打印命令");
        }

        public static void SetTheme(string theme)
        {
            try
            {
                string body = "{\"theme\":\"" + (theme == "light" ? "light" : "dark") + "\"}";
                Request("POST", "/api/office/theme", body, 1500);
            }
            catch { }
        }

        /// <summary>Count full Excel/PowerPoint editors that need the Node sidecar.</summary>
        public static void RetainEditor()
        {
            lock (Gate) retainedEditors++;
        }

        /// <summary>
        /// The sidecar is only useful while at least one full spreadsheet or
        /// presentation editor is alive.  Closing the last one stops Node and
        /// its browser-side copy; opening another tab transparently restarts it.
        /// </summary>
        public static void ReleaseEditor()
        {
            bool stop = false;
            lock (Gate)
            {
                if (retainedEditors > 0) retainedEditors--;
                stop = retainedEditors == 0 && process != null;
            }
            if (stop) Shutdown();
        }

        /// <summary>Take one print document produced by the original Excel/PowerPoint preview.</summary>
        public static string TakePrintJob(string pageId)
        {
            if (string.IsNullOrEmpty(pageId)) return null;
            string reply = Request("GET", "/api/office/print-job?page=" + Uri.EscapeDataString(pageId), null, 6000);
            Dictionary<string, object> data = JsonUtil.ParseObject(reply);
            if (data == null || !JsonUtil.Bool(data, "ok", false)) return null;
            return JsonUtil.Str(data, "html", "");
        }

        public static bool FetchMedia(string url, out byte[] bytes, out string contentType)
        {
            bytes = null; contentType = "application/octet-stream";
            int localPort;
            lock (Gate) { localPort = port; }
            if (localPort == 0 || string.IsNullOrEmpty(url)) return false;
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + localPort + "/api/office/media?url=" + Uri.EscapeDataString(url));
                req.Method = "GET";
                req.Proxy = null;
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;
                req.KeepAlive = false;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if (resp.StatusCode != HttpStatusCode.OK) return false;
                    contentType = resp.ContentType ?? contentType;
                    using (Stream rs = resp.GetResponseStream())
                    using (MemoryStream ms = new MemoryStream())
                    {
                        rs.CopyTo(ms);
                        bytes = ms.ToArray();
                    }
                    return true;
                }
            }
            catch { return false; }
        }

        public static void Shutdown()
        {
            Process current;
            lock (Gate)
            {
                stopping = true;
                current = process;
                process = null;
                port = 0;
            }
            if (current != null)
            {
                try
                {
                    if (!current.HasExited)
                    {
                        try { current.StandardInput.Close(); } catch { }
                        if (!current.WaitForExit(1200))
                        {
                            try { current.Kill(); } catch { }
                        }
                    }
                }
                catch { }
                try { current.Dispose(); } catch { }
            }
            lock (LogLock)
            {
                try { if (logWriter != null) logWriter.Dispose(); } catch { }
                logWriter = null;
            }
            lock (Gate) { stopping = false; }
        }
    }
}
