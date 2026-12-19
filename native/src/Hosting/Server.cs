// FileMeow WebView2 host — the local HTTP service the UI talks to.
//
// Native in-process local service for Markdown/Office WebView2 hosts: routes,
// JSON shapes and file semantics (encoding sniffing, 12 MB text cap, atomic
// save, range requests, SSE change feed) are shared with the native views.
// Implemented on TcpListener rather than HttpListener because HttpListener
// needs an admin URL reservation on Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace FileMeow.WebView2
{
    public sealed class HttpRequest
    {
        public string Method;
        public string Path;
        public Dictionary<string, string> Query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public byte[] Body = new byte[0];
        public string RawTarget = "/";
    }

    public sealed class HttpResponse
    {
        public int Status = 200;
        public string ContentType = "application/json; charset=utf-8";
        public byte[] Body = new byte[0];
        public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Writable per-user folder for the WebView2 profile and the port file.
    /// The first candidate can be unusable (redirected profile, ACLs left by
    /// another tool), so every candidate is probed with a real write before use
    /// and the failures are reported instead of surfacing as 0x80070005 later.
    /// </summary>
    internal static class AppPaths
    {
        private static string _data;
        /// <summary>Per-candidate probe results, logged by the window on startup.</summary>
        public static readonly List<string> Attempts = new List<string>();

        public static string DataDir
        {
            get
            {
                if (_data != null) return _data;
                var candidates = new List<string>();
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(local) && Path.IsPathRooted(local))
                    candidates.Add(Path.Combine(local, "FileMeow-WebView2"));
                try { candidates.Add(Path.Combine(Path.GetTempPath(), "FileMeow-WebView2")); } catch { }
                candidates.Add(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "userdata"));

                foreach (string dir in candidates)
                {
                    try
                    {
                        Directory.CreateDirectory(dir);
                        string probe = Path.Combine(dir, ".write-test");
                        File.WriteAllText(probe, "ok");
                        File.Delete(probe);
                        _data = dir;
                        Attempts.Add("ok: " + dir);
                        return _data;
                    }
                    catch (Exception ex)
                    {
                        Attempts.Add("denied: " + dir + " -> " + ex.Message);
                    }
                }
                _data = candidates[candidates.Count - 1];
                Attempts.Add("fallback (no candidate passed): " + _data);
                return _data;
            }
        }
    }

    public sealed class HttpServer
    {
        public const int MaxTextBytes = 12 * 1024 * 1024;
        public const int MaxRawBytes = 512 * 1024 * 1024;
        public const int MaxBodyBytes = 64 * 1024 * 1024;

        readonly string _publicDir;
        readonly string _officeDir;
        readonly string _configDir;
        readonly string _configFile;
        readonly string _version;
        readonly JavaScriptSerializer _json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        readonly List<Stream> _sse = new List<Stream>();
        readonly object _sseLock = new object();
        // Editor-only event stream (theme/language pushes). Kept apart from the
        // file-watch SSE so neither channel has to understand the other's payload.
        readonly List<Stream> _officeSse = new List<Stream>();
        readonly object _officeSseLock = new object();
        // Shared by the host window and every Office editor.  The original H5
        // host always answered "dark"; the native shell now owns light/dark and
        // pushes it through the same SSE channel.
        volatile string _officeTheme = "dark";
        readonly Dictionary<string, FileSystemWatcher> _watchers = new Dictionary<string, FileSystemWatcher>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> _ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "node_modules", ".git", ".svn", ".hg", "dist", "build", "out", ".next", ".nuxt", ".cache",
            "__pycache__", ".venv", "venv", ".idea", ".vscode", ".gradle", "target", "vendor",
            "$recycle.bin", "system volume information", "appdata", ".qoder", ".qoder-cn"
        };

        static readonly HashSet<string> BinaryExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "png","jpg","jpeg","gif","webp","bmp","ico","avif","tiff","tif","heic","psd","icns",
            "pdf","doc","docx","xls","xlsx","xlsm","ppt","pptx","odt","ods","odp","rtf",
            "zip","rar","7z","gz","tar","bz2","xz","jar","war","apk","ipa","dmg","iso",
            "mp3","wav","ogg","flac","m4a","aac","wma","opus",
            "mp4","mkv","mov","avi","webm","wmv","flv","m4v","mpg","mpeg",
            "ttf","otf","woff","woff2","eot",
            "exe","dll","so","dylib","bin","dat","db","sqlite","sqlite3","pyc","class","o","obj",
            "wasm","blend","sketch","fig","ai","eps"
        };

        static readonly Dictionary<string, string> Mime = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".html", "text/html; charset=utf-8" },
            { ".css", "text/css; charset=utf-8" },
            { ".js", "text/javascript; charset=utf-8" },
            { ".mjs", "text/javascript; charset=utf-8" },
            { ".json", "application/json; charset=utf-8" },
            { ".map", "application/json; charset=utf-8" },
            { ".svg", "image/svg+xml" },
            { ".png", "image/png" },
            { ".jpg", "image/jpeg" },
            { ".jpeg", "image/jpeg" },
            { ".gif", "image/gif" },
            { ".webp", "image/webp" },
            { ".avif", "image/avif" },
            { ".bmp", "image/bmp" },
            { ".ico", "image/x-icon" },
            { ".woff", "font/woff" },
            { ".woff2", "font/woff2" },
            { ".ttf", "font/ttf" },
            { ".otf", "font/otf" },
            { ".pdf", "application/pdf" },
            { ".mp4", "video/mp4" },
            { ".webm", "video/webm" },
            { ".mov", "video/quicktime" },
            { ".mp3", "audio/mpeg" },
            { ".wav", "audio/wav" },
            { ".ogg", "audio/ogg" },
            { ".flac", "audio/flac" },
            { ".m4a", "audio/mp4" },
            { ".wasm", "application/wasm" },
            { ".txt", "text/plain; charset=utf-8" },
            { ".md", "text/plain; charset=utf-8" }
        };

        /// <summary>One-shot byte handoffs: the editor fetches its document from a
        /// token URL instead of an IPC reply (a 12 MB base64 reply is fine, a 1 GB
        /// one is not). Mirrors GenOffice's handOffBytes()/takeHandoff().</summary>
        readonly Dictionary<string, byte[]> _handoffs = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        readonly object _handoffLock = new object();

        string PutHandoff(byte[] bytes)
        {
            string token = Guid.NewGuid().ToString("N");
            lock (_handoffLock)
            {
                // oldest-first eviction, same policy as the Electron host
                while (_handoffs.Count >= 8)
                {
                    var first = _handoffs.Keys.First();
                    _handoffs.Remove(first);
                }
                _handoffs[token] = bytes;
            }
            string port = File.Exists(PortFile) ? File.ReadAllText(PortFile).Trim() : "0";
            return "http://127.0.0.1:" + port + "/office-media/handoff/" + token;
        }

        byte[] TakeHandoff(string token)
        {
            lock (_handoffLock)
            {
                byte[] bytes;
                if (!_handoffs.TryGetValue(token, out bytes)) return null;
                _handoffs.Remove(token);
                return bytes;
            }
        }

        /// <summary>Raised when another FileMeow instance asks this one to open a file.</summary>
        public event Action<string> OpenRequested;

        /// <summary>Where the running instance publishes its port (single-instance hand-off).</summary>
        public static readonly string PortFile = ResolvePortFile();

        static string ResolvePortFile()
        {
            string overridden = Environment.GetEnvironmentVariable("FILEMEOW_WV2_PORTFILE");
            if (!string.IsNullOrEmpty(overridden)) return Path.GetFullPath(overridden);
            return Path.Combine(AppPaths.DataDir, "port.txt");
        }

        TcpListener _listener;
        volatile bool _running;

        public HttpServer(string appRoot, string version)
        {
            _publicDir = Path.Combine(appRoot, "public");
            _officeDir = Path.Combine(appRoot, "office");
            _version = version;
            // Same location as the Electron server (~/.qoder-file-meow) so both
            // builds share settings; overridable for tests / portable installs.
            string dataDir = Environment.GetEnvironmentVariable("FILEMEOW_WV2_DATA");
            _configDir = string.IsNullOrEmpty(dataDir)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".qoder-file-meow")
                : Path.GetFullPath(dataDir);
            _configFile = Path.Combine(_configDir, "config.json");
        }

        public string PublicDir { get { return _publicDir; } }

        public int Start(int preferredPort)
        {
            for (int i = 0; i < 40; i++)
            {
                int port = preferredPort + i;
                try
                {
                    var listener = new TcpListener(IPAddress.Loopback, port);
                    listener.Start();
                    _listener = listener;
                    _running = true;
                    var thread = new Thread(AcceptLoop) { IsBackground = true, Name = "filemeow-http" };
                    thread.Start();
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(PortFile));
                        File.WriteAllText(PortFile, port.ToString(CultureInfo.InvariantCulture));
                    }
                    catch { }
                    return port;
                }
                catch (SocketException) { /* port busy, try the next one */ }
            }
            throw new InvalidOperationException("no free port");
        }

        public void Stop()
        {
            _running = false;
            try { if (_listener != null) _listener.Stop(); } catch { }
            try { if (File.Exists(PortFile)) File.Delete(PortFile); } catch { }
            lock (_sseLock) { foreach (var s in _sse) { try { s.Close(); } catch { } } _sse.Clear(); }
            lock (_officeSseLock) { foreach (var s in _officeSse) { try { s.Close(); } catch { } } _officeSse.Clear(); }
        }

        void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client;
                try { client = _listener.AcceptTcpClient(); }
                catch { if (!_running) return; continue; }
                var t = new Thread(ClientLoop) { IsBackground = true };
                t.Start(client);
            }
        }

        void ClientLoop(object state)
        {
            var client = (TcpClient)state;
            try
            {
                client.NoDelay = true;
                using (var stream = client.GetStream())
                {
                    var request = ReadRequest(stream);
                    if (request == null) return;
                    Dispatch(request, stream);
                }
            }
            catch { /* client went away */ }
            finally { try { client.Close(); } catch { } }
        }

        // ------------------------------------------------------------ HTTP plumbing

        static HttpRequest ReadRequest(Stream stream)
        {
            string line = ReadLine(stream);
            if (line == null || line.Length == 0) return null;
            var parts = line.Split(' ');
            if (parts.Length < 3) return null;
            var req = new HttpRequest();
            req.Method = parts[0].ToUpperInvariant();
            req.RawTarget = parts[1];
            int q = parts[1].IndexOf('?');
            req.Path = q >= 0 ? parts[1].Substring(0, q) : parts[1];
            if (q >= 0) ParseQuery(parts[1].Substring(q + 1), req.Query);
            for (;;)
            {
                string h = ReadLine(stream);
                if (h == null || h.Length == 0) break;
                int c = h.IndexOf(':');
                if (c <= 0) continue;
                req.Headers[h.Substring(0, c).Trim()] = h.Substring(c + 1).Trim();
            }
            string lenHeader;
            if (req.Headers.TryGetValue("content-length", out lenHeader))
            {
                int len;
                if (int.TryParse(lenHeader, out len) && len > 0)
                {
                    if (len > MaxBodyBytes) throw new InvalidOperationException("payload too large");
                    var body = new byte[len];
                    int read = 0;
                    while (read < len)
                    {
                        int n = stream.Read(body, read, len - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    if (read < len) Array.Resize(ref body, read);
                    req.Body = body;
                }
            }
            return req;
        }

        static string ReadLine(Stream stream)
        {
            var sb = new StringBuilder(128);
            for (;;)
            {
                int b = stream.ReadByte();
                if (b < 0) return sb.Length > 0 ? sb.ToString() : null;
                if (b == '\n')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] == '\r') sb.Length--;
                    return sb.ToString();
                }
                if (sb.Length > 16384) return sb.ToString();
                sb.Append((char)b);
            }
        }

        static void ParseQuery(string raw, Dictionary<string, string> into)
        {
            foreach (var pair in raw.Split('&'))
            {
                if (pair.Length == 0) continue;
                int eq = pair.IndexOf('=');
                string key = eq >= 0 ? pair.Substring(0, eq) : pair;
                string value = eq >= 0 ? pair.Substring(eq + 1) : "";
                into[Uri.UnescapeDataString(key.Replace('+', ' '))] = Uri.UnescapeDataString(value.Replace('+', ' '));
            }
        }

        static void WriteHeaders(Stream stream, HttpResponse res, long contentLength, bool keepAlive, string extra)
        {
            var sb = new StringBuilder();
            sb.Append("HTTP/1.1 ").Append(res.Status).Append(' ').Append(StatusText(res.Status)).Append("\r\n");
            sb.Append("Content-Type: ").Append(res.ContentType).Append("\r\n");
            sb.Append("Content-Length: ").Append(contentLength).Append("\r\n");
            if (!res.Headers.ContainsKey("Cache-Control")) sb.Append("Cache-Control: no-store\r\n");
            sb.Append("Connection: ").Append(keepAlive ? "keep-alive" : "close").Append("\r\n");
            foreach (var h in res.Headers) sb.Append(h.Key).Append(": ").Append(h.Value).Append("\r\n");
            if (!string.IsNullOrEmpty(extra)) sb.Append(extra);
            sb.Append("\r\n");
            var bytes = Encoding.ASCII.GetBytes(sb.ToString());
            stream.Write(bytes, 0, bytes.Length);
        }

        static string StatusText(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 206: return "Partial Content";
                case 400: return "Bad Request";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 409: return "Conflict";
                case 416: return "Range Not Satisfiable";
                default: return "Internal Server Error";
            }
        }

        void SendJson(Stream stream, HttpResponse res, object payload, bool head)
        {
            var body = Encoding.UTF8.GetBytes(_json.Serialize(payload));
            res.Body = body;
            WriteHeaders(stream, res, body.Length, false, null);
            if (!head) stream.Write(body, 0, body.Length);
        }

        void SendError(Stream stream, int status, string message, bool head)
        {
            var res = new HttpResponse { Status = status };
            SendJson(stream, res, new Dictionary<string, object> { { "error", message } }, head);
        }

        // ------------------------------------------------------------ dispatch

        void Dispatch(HttpRequest req, Stream stream)
        {
            bool head = req.Method == "HEAD";
            try
            {
                if (!GuardLocal(req)) { SendError(stream, 403, "仅限本机访问", head); return; }

                if (req.Path.StartsWith("/api/", StringComparison.Ordinal))
                {
                    HandleApi(req, stream, head);
                    return;
                }
                if (req.Path.StartsWith("/preview/", StringComparison.Ordinal))
                {
                    ServePreview(req, stream, head);
                    return;
                }
                if (req.Path.StartsWith("/office-media/", StringComparison.Ordinal))
                {
                    ServeHandoff(req, stream, head);
                    return;
                }
                if (req.Path.StartsWith("/bridge/", StringComparison.Ordinal))
                {
                    // The injected shims, served so a normal browser can load them
                    // (the /devtest page uses this to exercise the bridge without
                    // the WebView2 host).
                    ServeFrom(Path.Combine(Path.GetDirectoryName(_publicDir), "bridge"),
                        req.Path.Substring("/bridge".Length), stream, head);
                    return;
                }
                if (req.Path == "/devtest")
                {
                    ServeDevTest(stream, head);
                    return;
                }
                if (req.Path == "/devtest/editor")
                {
                    ServeDevEditor(req, stream, head);
                    return;
                }
                if (req.Path.StartsWith("/office/", StringComparison.Ordinal))
                {
                    // The GenOffice renderer (Word/Excel/PPT editors) is served from
                    // <app>/office, outside public/, so the editor can run in a frame.
                    ServeFrom(_officeDir, req.Path.Substring("/office".Length), stream, head);
                    return;
                }
                ServeStatic(req, stream, head);
            }
            catch (ApiException ex)
            {
                SendError(stream, ex.Status, ex.Message, head);
            }
            catch (FileNotFoundException) { SendError(stream, 404, "路径不存在", head); }
            catch (DirectoryNotFoundException) { SendError(stream, 404, "路径不存在", head); }
            catch (UnauthorizedAccessException) { SendError(stream, 403, "没有访问权限", head); }
            catch (Exception ex) { SendError(stream, 500, ex.Message, head); }
        }

        static bool GuardLocal(HttpRequest req)
        {
            string host;
            if (!req.Headers.TryGetValue("host", out host)) return false;
            host = host.Trim();
            return host.StartsWith("127.0.0.1:", StringComparison.Ordinal)
                || host.Equals("127.0.0.1", StringComparison.Ordinal)
                || host.StartsWith("localhost:", StringComparison.OrdinalIgnoreCase)
                || host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
        }

        // ------------------------------------------------------------ api

        sealed class ApiException : Exception
        {
            public int Status;
            public ApiException(int status, string message) : base(message) { Status = status; }
        }

        void HandleApi(HttpRequest req, Stream stream, bool head)
        {
            string route = req.Path;
            var q = req.Query;

            if (route == "/api/bootstrap" && req.Method == "GET")
            {
                SendJson(stream, new HttpResponse(), new Dictionary<string, object>
                {
                    { "platform", "win32" },
                    { "sep", "\\" },
                    { "home", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) },
                    // The explorer defaults to cwd; the app root is what Electron's
                    // launcher provided (it set WorkingDirectory to the install dir).
                    { "cwd", Path.GetDirectoryName(_publicDir) },
                    { "hostname", Environment.MachineName },
                    { "config", ReadConfig() },
                    { "version", _version }
                }, head);
                return;
            }

            if (route == "/api/config" && req.Method == "GET")
            {
                SendJson(stream, new HttpResponse(), ReadConfig(), head);
                return;
            }
            if (route == "/api/config" && req.Method == "POST")
            {
                SendJson(stream, new HttpResponse(), WriteConfig(ReadJson(req)), head);
                return;
            }

            if (route == "/api/list")
            {
                string target = SafePath(q.ContainsKey("path") ? q["path"] : null);
                bool hidden = q.ContainsKey("hidden") && q["hidden"] == "1";
                // Missing path and "points at a file" are different failures: the UI
                // distinguishes them in its toast, and Electron maps ENOENT to 404.
                if (!Directory.Exists(target))
                {
                    if (File.Exists(target)) throw new ApiException(400, "不是目录");
                    throw new ApiException(404, "路径不存在");
                }
                var info = new DirectoryInfo(target);
                var entries = new List<object>();
                foreach (var d in info.EnumerateFileSystemInfos())
                {
                    if (!hidden && (d.Name.StartsWith(".") || d.Name.StartsWith("$"))) continue;
                    long size = 0;
                    long mtime = 0;
                    bool isDir = (d.Attributes & FileAttributes.Directory) == FileAttributes.Directory;
                    try
                    {
                        if (isDir) { size = 0; mtime = ToMs(d.LastWriteTimeUtc); }
                        else { var fi = (FileInfo)d; size = fi.Length; mtime = ToMs(fi.LastWriteTimeUtc); }
                    }
                    catch { }
                    entries.Add(new Dictionary<string, object>
                    {
                        { "name", d.Name },
                        { "path", d.FullName },
                        { "dir", isDir },
                        { "symlink", false },
                        { "size", size },
                        { "mtime", mtime },
                        { "ext", isDir ? "" : d.Extension.TrimStart('.').ToLowerInvariant() }
                    });
                }
                var sorted = entries
                    .OrderByDescending(e => (bool)((Dictionary<string, object>)e)["dir"])
                    .ThenBy(e => (string)((Dictionary<string, object>)e)["name"], new NaturalComparer())
                    .ToList();
                SendJson(stream, new HttpResponse(), new Dictionary<string, object>
                {
                    { "path", info.FullName },
                    { "parent", info.Parent == null ? null : info.Parent.FullName },
                    { "entries", sorted }
                }, head);
                return;
            }

            if (route == "/api/file")
            {
                SendJson(stream, new HttpResponse(), ReadFileMeta(SafePath(q.ContainsKey("path") ? q["path"] : null)), head);
                return;
            }

            if (route == "/api/raw")
            {
                ServeRaw(req, stream, head, SafePath(q.ContainsKey("path") ? q["path"] : null));
                return;
            }

            if (route == "/api/save" && req.Method == "POST")
            {
                SendJson(stream, new HttpResponse(), SaveFile(ReadJson(req)), head);
                return;
            }

            if (route == "/api/rename" && req.Method == "POST")
            {
                var body = ReadJson(req);
                string from = SafePath(Str(body, "path"));
                // The UI sends a bare new name ("notes.md"); a relative target must
                // land next to the source, not relative to the server's cwd.
                string toRaw = Str(body, "to") ?? "";
                string to = Path.IsPathRooted(toRaw)
                    ? SafePath(toRaw)
                    : SafePath(Path.Combine(Path.GetDirectoryName(from) ?? "", toRaw));
                if (File.Exists(to) || Directory.Exists(to)) throw new ApiException(409, "目标名称已存在");
                if (Directory.Exists(from)) Directory.Move(from, to); else File.Move(from, to);
                Broadcast("rename", from);
                SendJson(stream, new HttpResponse(), new Dictionary<string, object> { { "path", to } }, head);
                return;
            }

            if (route == "/api/duplicate" && req.Method == "POST")
            {
                var body = ReadJson(req);
                string from = SafePath(Str(body, "path"));
                string ext = Path.GetExtension(from);
                string stem = from.Substring(0, from.Length - ext.Length);
                string to = stem + " 副本" + ext;
                int i = 2;
                while (File.Exists(to) || Directory.Exists(to)) to = stem + " 副本 " + (i++) + ext;
                File.Copy(from, to);
                Broadcast("change", Path.GetDirectoryName(from));
                SendJson(stream, new HttpResponse(), new Dictionary<string, object> { { "path", to } }, head);
                return;
            }

            if (route == "/api/delete" && req.Method == "POST")
            {
                var body = ReadJson(req);
                string target = SafePath(Str(body, "path"));
                bool permanent = body.ContainsKey("permanent") && body["permanent"] is bool && (bool)body["permanent"];
                if (permanent)
                {
                    if (Directory.Exists(target)) Directory.Delete(target, true); else File.Delete(target);
                }
                else
                {
                    if (Directory.Exists(target))
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(target,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    else
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(target,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                }
                Broadcast("change", Path.GetDirectoryName(target));
                SendJson(stream, new HttpResponse(), new Dictionary<string, object> { { "ok", true } }, head);
                return;
            }

            if (route == "/api/search")
            {
                string root = SafePath(q.ContainsKey("root") ? q["root"] : null);
                string query = (q.ContainsKey("q") ? q["q"] : "").Trim();
                int limit = q.ContainsKey("limit") ? ParseInt(q["limit"], 300) : 300;
                var results = SearchFiles(root, query, limit);
                SendJson(stream, new HttpResponse(), new Dictionary<string, object>
                {
                    { "results", results },
                    { "root", root }
                }, head);
                return;
            }

            if (route == "/api/grep")
            {
                string root = SafePath(q.ContainsKey("root") ? q["root"] : null);
                string query = q.ContainsKey("q") ? q["q"] : "";
                bool useRegex = q.ContainsKey("regex") && q["regex"] == "1";
                bool caseSensitive = q.ContainsKey("case") && q["case"] == "1";
                int limit = Math.Min(q.ContainsKey("limit") ? ParseInt(q["limit"], 200) : 200, 600);
                SendJson(stream, new HttpResponse(), Grep(root, query, useRegex, caseSensitive, limit), head);
                return;
            }

            if (route == "/api/reveal" && req.Method == "POST")
            {
                var body = ReadJson(req);
                string target = SafePath(Str(body, "path"));
                try { Process.Start("explorer.exe", "/select,\"" + target + "\""); } catch { }
                SendJson(stream, new HttpResponse(), new Dictionary<string, object> { { "ok", true } }, head);
                return;
            }

            if (route == "/api/watch" && req.Method == "POST")
            {
                var body = ReadJson(req);
                foreach (var p in List(body, "paths")) { try { Watch(SafePath(p)); } catch { } }
                foreach (var p in List(body, "unwatch")) { try { Unwatch(SafePath(p)); } catch { } }
                List<string> keys;
                lock (_watchers) keys = _watchers.Keys.ToList();
                SendJson(stream, new HttpResponse(), new Dictionary<string, object> { { "watching", keys } }, head);
                return;
            }

            if (route == "/api/pick-folder" && req.Method == "POST")
            {
                string picked = null;
                var thread = new Thread(() =>
                {
                    try
                    {
                        using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
                        {
                            dialog.ShowNewFolderButton = true;
                            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK) picked = dialog.SelectedPath;
                        }
                    }
                    catch { }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
                SendJson(stream, new HttpResponse(), new Dictionary<string, object> { { "path", picked } }, head);
                return;
            }

            if (route == "/api/pick-file" && req.Method == "POST")
            {
                var picked = new List<string>();
                var thread = new Thread(() =>
                {
                    try
                    {
                        using (var dialog = new System.Windows.Forms.OpenFileDialog())
                        {
                            dialog.Multiselect = true;
                            dialog.Filter = "所有文件 (*.*)|*.*|文本与文档|*.md;*.txt;*.json;*.js;*.ts;*.csv;*.html;*.pdf;*.docx;*.xlsx;*.pptx";
                            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                                picked.AddRange(dialog.FileNames);
                        }
                    }
                    catch { }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
                SendJson(stream, new HttpResponse(), new Dictionary<string, object> { { "paths", picked } }, head);
                return;
            }

            if (route == "/api/new-file" && req.Method == "POST")
            {
                SendJson(stream, new HttpResponse(), NewFile(ReadJson(req), Path.GetDirectoryName(_publicDir)), head);
                return;
            }

            if (route == "/api/office/events")
            {
                ServeSse(stream, _officeSse, _officeSseLock, "{\"channel\":\"office:hello\",\"payload\":null}");
                return;
            }

            if (route == "/api/office/selftest")
            {
                SendJson(stream, new HttpResponse(), OfficeSelfTest(), head);
                return;
            }

            if (route == "/api/office/theme" && req.Method == "POST")
            {
                var body = ReadJson(req);
                string theme = Str(body, "theme") == "light" ? "light" : "dark";
                SetOfficeTheme(theme);
                SendJson(stream, new HttpResponse(), new Dictionary<string, object> { { "ok", true }, { "theme", theme } }, head);
                return;
            }

            if (route == "/api/office/rpc" && req.Method == "POST")
            {
                var body = ReadJson(req);
                string channel = Str(body, "channel") ?? "";
                object[] args = new object[0];
                object rawArgs;
                if (body.TryGetValue("args", out rawArgs) && rawArgs != null)
                {
                    // JavaScriptSerializer hands JSON arrays back as ArrayList, not object[].
                    if (rawArgs is object[]) args = (object[])rawArgs;
                    else if (rawArgs is System.Collections.ArrayList) args = ((System.Collections.ArrayList)rawArgs).ToArray();
                }
                SendJson(stream, new HttpResponse(), new Dictionary<string, object>
                {
                    { "ok", true },
                    { "result", Rpc(channel, args) }
                }, head);
                return;
            }

            if (route == "/api/office/handoff" && req.Method == "POST")
            {
                var body = ReadJson(req);
                byte[] bytes;
                try { bytes = Convert.FromBase64String(Str(body, "base64") ?? ""); }
                catch { throw new ApiException(400, "无效的 base64"); }
                SendJson(stream, new HttpResponse(), new Dictionary<string, object>
                {
                    { "url", PutHandoff(bytes) },
                    { "size", bytes.Length }
                }, head);
                return;
            }

            if (route == "/api/office/bytes")
            {
                string target = SafePath(q.ContainsKey("path") ? q["path"] : null);
                var info = new FileInfo(target);
                if (!info.Exists) throw new ApiException(404, "路径不存在");
                if (info.Length > 256L * 1024 * 1024) throw new ApiException(400, "文件过大");
                SendJson(stream, new HttpResponse(), new Dictionary<string, object>
                {
                    { "path", info.FullName },
                    { "name", info.Name },
                    { "size", info.Length },
                    { "mtime", ToMs(info.LastWriteTimeUtc) },
                    { "base64", Convert.ToBase64String(File.ReadAllBytes(target)) }
                }, head);
                return;
            }

            if (route == "/api/office/write" && req.Method == "POST")
            {
                var body = ReadJson(req);
                string target = SafePath(Str(body, "path"));
                string b64 = Str(body, "base64") ?? "";
                byte[] bytes;
                try { bytes = Convert.FromBase64String(b64); }
                catch { throw new ApiException(400, "无效的 base64"); }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                string tmp = target + ".fp-" + Process.GetCurrentProcess().Id + ".tmp";
                File.WriteAllBytes(tmp, bytes);
                if (File.Exists(target)) File.Delete(target);
                File.Move(tmp, target);
                Broadcast("saved", target);
                var after = new FileInfo(target);
                SendJson(stream, new HttpResponse(), new Dictionary<string, object>
                {
                    { "ok", true },
                    { "path", after.FullName },
                    { "size", after.Length },
                    { "mtime", ToMs(after.LastWriteTimeUtc) }
                }, head);
                return;
            }

            if (route == "/api/internal-open" && req.Method == "POST")
            {
                var body = ReadJson(req);
                string file = Str(body, "path");
                var handler = OpenRequested;
                if (handler != null && !string.IsNullOrEmpty(file)) handler(file);
                SendJson(stream, new HttpResponse(), new Dictionary<string, object> { { "ok", handler != null } }, head);
                return;
            }

            if (route == "/api/events")
            {
                ServeSse(stream, _sse, _sseLock, "{\"type\":\"hello\",\"at\":" + NowMs() + "}");
                return;
            }

            SendError(stream, 404, "未知接口 " + route, head);
        }

        // ------------------------------------------------------------ api helpers

        static string Str(Dictionary<string, object> body, string key)
        {
            object v;
            return body != null && body.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;
        }

        static IEnumerable<string> List(Dictionary<string, object> body, string key)
        {
            object v;
            var result = new List<string>();
            if (body == null || !body.TryGetValue(key, out v) || v == null) return result;
            // JavaScriptSerializer hands JSON arrays back as ArrayList, not object[].
            var sequence = v as System.Collections.IEnumerable;
            if (sequence != null && !(v is string))
            {
                foreach (var item in sequence)
                    if (item != null) result.Add(Convert.ToString(item, CultureInfo.InvariantCulture));
                return result;
            }
            result.Add(Convert.ToString(v, CultureInfo.InvariantCulture));
            return result;
        }

        static int ParseInt(string s, int fallback)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        static long NowMs() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds; }
        static long ToMs(DateTime utc) { return (long)(utc - new DateTime(1970, 1, 1)).TotalMilliseconds; }

        Dictionary<string, object> ReadJson(HttpRequest req)
        {
            if (req.Body == null || req.Body.Length == 0) return new Dictionary<string, object>();
            int offset = 0;
            // Tolerate a UTF-8 BOM in the body (proxies and test tools add one);
            // JavaScriptSerializer rejects it as an invalid primitive.
            if (req.Body.Length >= 3 && req.Body[0] == 0xEF && req.Body[1] == 0xBB && req.Body[2] == 0xBF) offset = 3;
            var text = Encoding.UTF8.GetString(req.Body, offset, req.Body.Length - offset);
            var data = _json.Deserialize<Dictionary<string, object>>(text);
            return data ?? new Dictionary<string, object>();
        }

        internal static string SafePath(string p)
        {
            if (string.IsNullOrEmpty(p)) throw new ApiException(400, "缺少路径");
            if (p.IndexOf('\0') >= 0) throw new ApiException(400, "非法路径");
            return Path.GetFullPath(p);
        }

        Dictionary<string, object> ReadConfig()
        {
            try
            {
                if (File.Exists(_configFile))
                {
                    var data = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(_configFile, Encoding.UTF8));
                    if (data != null)
                    {
                        var defaults = DefaultConfig();
                        foreach (var kv in data) defaults[kv.Key] = kv.Value;
                        return defaults;
                    }
                }
            }
            catch { }
            return DefaultConfig();
        }

        Dictionary<string, object> DefaultConfig()
        {
            return new Dictionary<string, object>
            {
                { "bookmarks", new object[0] },
                { "recent", new object[0] },
                { "settings", new Dictionary<string, object>
                    {
                        { "theme", "dark" }, { "fontSize", 14 }, { "wordWrap", true },
                        { "showHidden", false }, { "tabSize", 2 }
                    }
                }
            };
        }

        Dictionary<string, object> WriteConfig(Dictionary<string, object> patch)
        {
            var current = ReadConfig();
            foreach (var kv in patch)
            {
                if (kv.Key == "settings" && kv.Value is Dictionary<string, object>)
                {
                    var merged = (Dictionary<string, object>)current["settings"];
                    foreach (var s in (Dictionary<string, object>)kv.Value) merged[s.Key] = s.Value;
                    current["settings"] = merged;
                }
                else current[kv.Key] = kv.Value;
            }
            Directory.CreateDirectory(_configDir);
            File.WriteAllText(_configFile, _json.Serialize(current), new UTF8Encoding(false));
            return current;
        }

        Dictionary<string, object> ReadFileMeta(string target)
        {
            if (Directory.Exists(target)) throw new ApiException(400, "目标是目录");
            var info = new FileInfo(target);
            if (!info.Exists) throw new FileNotFoundException(target);
            string ext = info.Extension.TrimStart('.').ToLowerInvariant();
            var meta = new Dictionary<string, object>
            {
                { "path", info.FullName },
                { "name", info.Name },
                { "dir", info.DirectoryName },
                { "ext", ext },
                { "size", info.Length },
                { "mtime", ToMs(info.LastWriteTimeUtc) },
                { "birthtime", ToMs(info.CreationTimeUtc) },
                { "readonly", info.IsReadOnly }
            };
            if (info.Length > MaxRawBytes) { meta["kind"] = "huge"; meta["content"] = null; return meta; }

            byte[] probe = new byte[Math.Min(info.Length, 8192)];
            int probeLen = 0;
            using (var fs = File.OpenRead(target))
            {
                probeLen = fs.Read(probe, 0, probe.Length);
            }
            if (probeLen < probe.Length) Array.Resize(ref probe, probeLen);
            // A UTF-16 file is full of NUL bytes; its BOM must win over the binary
            // heuristic or every UTF-16 text file opens as "binary".
            bool hasBom = (probeLen >= 2 && probe[0] == 0xFF && probe[1] == 0xFE)
                || (probeLen >= 2 && probe[0] == 0xFE && probe[1] == 0xFF)
                || (probeLen >= 3 && probe[0] == 0xEF && probe[1] == 0xBB && probe[2] == 0xBF);
            if (!hasBom && LooksBinary(probe, ext)) { meta["kind"] = "binary"; meta["content"] = null; return meta; }

            int len = (int)Math.Min(info.Length, MaxTextBytes);
            var buf = new byte[len];
            using (var fs = File.OpenRead(target))
            {
                int read = 0;
                while (read < len) { int n = fs.Read(buf, read, len - read); if (n <= 0) break; read += n; }
                if (read < len) Array.Resize(ref buf, read);
            }
            string encoding, bom;
            string text = Decode(buf, out encoding, out bom);
            meta["kind"] = "text";
            meta["encoding"] = encoding;
            meta["bom"] = bom;
            meta["truncated"] = info.Length > MaxTextBytes;
            meta["content"] = text;
            meta["lines"] = text.Split('\n').Length;
            return meta;
        }

        Dictionary<string, object> SaveFile(Dictionary<string, object> body)
        {
            string target = SafePath(Str(body, "path"));
            string content = Str(body, "content") ?? "";
            string encoding = Str(body, "encoding") ?? "utf8";
            string bom = Str(body, "bom");
            bool force = body.ContainsKey("force") && body["force"] is bool && (bool)body["force"];

            var info = new FileInfo(target);
            if (info.Exists && body.ContainsKey("baseMtime") && body["baseMtime"] != null)
            {
                long baseMtime;
                if (long.TryParse(Convert.ToString(body["baseMtime"]), out baseMtime))
                {
                    long actual = ToMs(info.LastWriteTimeUtc);
                    if (Math.Abs(actual - baseMtime) > 1500 && !force)
                    {
                        var conflict = new Dictionary<string, object>
                        {
                            { "error", "文件已在外部被修改" },
                            { "mtime", actual },
                            { "size", info.Length }
                        };
                        throw new ApiException(409, _json.Serialize(conflict));
                    }
                }
            }

            byte[] bytes = Encode(content, encoding, bom);
            string tmp = target + ".peek-" + Process.GetCurrentProcess().Id + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            try
            {
                if (File.Exists(target)) File.Delete(target);
                File.Move(tmp, target);
            }
            catch
            {
                try { File.Delete(tmp); } catch { }
                throw;
            }
            Broadcast("saved", target);
            MarkWritten(target);
            var after = new FileInfo(target);
            return new Dictionary<string, object>
            {
                { "mtime", ToMs(after.LastWriteTimeUtc) },
                { "size", after.Length },
                { "path", target }
            };
        }

        void ServeRaw(HttpRequest req, Stream stream, bool head, string target)
        {
            var info = new FileInfo(target);
            if (!info.Exists) throw new FileNotFoundException(target);
            string type = MimeFor(target);
            string range;
            if (req.Headers.TryGetValue("range", out range))
            {
                var m = Regex.Match(range, @"bytes=(\d*)-(\d*)");
                if (m.Success)
                {
                    long start = m.Groups[1].Value.Length > 0 ? long.Parse(m.Groups[1].Value) : 0;
                    long end = m.Groups[2].Value.Length > 0 ? long.Parse(m.Groups[2].Value) : info.Length - 1;
                    if (m.Groups[1].Value.Length == 0 && m.Groups[2].Value.Length > 0)
                    {
                        start = Math.Max(0, info.Length - long.Parse(m.Groups[2].Value));
                        end = info.Length - 1;
                    }
                    end = Math.Min(end, info.Length - 1);
                    if (start > end || start >= info.Length)
                    {
                        var bad = Encoding.ASCII.GetBytes("HTTP/1.1 416 Range Not Satisfiable\r\nContent-Range: bytes */" + info.Length + "\r\nConnection: close\r\n\r\n");
                        stream.Write(bad, 0, bad.Length);
                        return;
                    }
                    var res = new HttpResponse { Status = 206, ContentType = type };
                    res.Headers["Content-Range"] = "bytes " + start + "-" + end + "/" + info.Length;
                    res.Headers["Accept-Ranges"] = "bytes";
                    WriteHeaders(stream, res, end - start + 1, false, null);
                    if (head) return;
                    using (var fs = File.OpenRead(target))
                    {
                        fs.Seek(start, SeekOrigin.Begin);
                        CopyRange(fs, stream, end - start + 1);
                    }
                    return;
                }
            }
            var ok = new HttpResponse { ContentType = type };
            ok.Headers["Accept-Ranges"] = "bytes";
            WriteHeaders(stream, ok, info.Length, false, null);
            if (head) return;
            using (var fs = File.OpenRead(target)) CopyRange(fs, stream, info.Length);
        }

        static void CopyRange(Stream from, Stream to, long count)
        {
            var buffer = new byte[64 * 1024];
            long left = count;
            while (left > 0)
            {
                int want = (int)Math.Min(buffer.Length, left);
                int n = from.Read(buffer, 0, want);
                if (n <= 0) break;
                to.Write(buffer, 0, n);
                left -= n;
            }
        }

        // ------------------------------------------------------------ office rpc
        //
        // The GenOffice renderer expects `window.wordDesktop` (Electron preload) and
        // `window.openDeskOfficeWordHostBridge`. The shim injected by the host maps
        // every method onto one of these channels; this is the subset FileMeow uses
        // for open/save/theme. Unknown channels answer null and are logged once.

        readonly Dictionary<string, string> _pendingOpens = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly object _pendingOpenLock = new object();
        readonly HashSet<string> _loggedUnknown = new HashSet<string>(StringComparer.Ordinal);

        object Rpc(string channel, object[] args)
        {
            switch (channel)
            {
                case "app:get-theme": return _officeTheme;
                case "app:get-document-theme": return "follow";
                case "app:get-language": return "zh";
                case "app:get-auto-save-default": return new Dictionary<string, object> { { "on", false }, { "updatedAt", 0 } };
                case "app:get-author-name": return "FileMeow";
                case "app:get-ai-panel-prefs":
                    return new Dictionary<string, object>
                    {
                        { "side", "left" }, { "fontSize", "default" }, { "customFontSize", 14 },
                        { "spellcheck", false }, { "openInNewDocs", false }, { "showAiSidebar", false }
                    };
                // app:set-theme / set-document-theme / set-author-name /
                // set-auto-save-default do not exist in the preload; only the AI
                // panel patch is a real channel.
                case "app:set-ai-panel-prefs":
                    return args.Length > 0 ? args[0] : null;

                case "word-host:prepare-open-path":
                {
                    // args: [path, token?] — one pending slot per editor frame, so two
                    // Office tabs booting together cannot steal each other's document.
                    string token = args.Length > 1 ? Convert.ToString(args[1], CultureInfo.InvariantCulture) : "";
                    lock (_pendingOpenLock)
                        _pendingOpens[token ?? ""] = args.Length > 0 ? Convert.ToString(args[0], CultureInfo.InvariantCulture) : null;
                    return true;
                }

                case "docs:consume-pending-open":
                {
                    string token = args.Length > 0 ? Convert.ToString(args[0], CultureInfo.InvariantCulture) : "";
                    string path;
                    lock (_pendingOpenLock)
                    {
                        _pendingOpens.TryGetValue(token ?? "", out path);
                        _pendingOpens.Remove(token ?? "");
                    }
                    return path == null ? null : OpenDocResult(path);
                }

                case "docs:open-path":
                    return args.Length > 0 ? OpenDocResult(Convert.ToString(args[0], CultureInfo.InvariantCulture)) : null;

                case "docs:save":
                {
                    // args: [path, base64, auto?]
                    string path = SafePath(Convert.ToString(args[0], CultureInfo.InvariantCulture));
                    byte[] bytes = FromBase64(args.Length > 1 ? args[1] : null);
                    WriteAtomically(path, bytes);
                    return new Dictionary<string, object> { { "ok", true } };
                }

                case "docs:save-to":
                {
                    string path = SafePath(Convert.ToString(args[0], CultureInfo.InvariantCulture));
                    byte[] bytes = FromBase64(args.Length > 1 ? args[1] : null);
                    bool overwrite = args.Length > 2 && args[2] is bool && (bool)args[2];
                    if (File.Exists(path) && !overwrite)
                        return new Dictionary<string, object> { { "ok", false }, { "error", "exists" } };
                    WriteAtomically(path, bytes);
                    return new Dictionary<string, object> { { "ok", true }, { "path", path } };
                }

                case "docs:save-as":
                {
                    // args: [defaultName, base64, sourcePath?]
                    string defaultName = args.Length > 0 ? Convert.ToString(args[0], CultureInfo.InvariantCulture) : "未命名.docx";
                    byte[] bytes = FromBase64(args.Length > 1 ? args[1] : null);
                    string sourcePath = args.Length > 2 ? Convert.ToString(args[2], CultureInfo.InvariantCulture) : null;
                    string target = SaveDialog(defaultName, sourcePath);
                    if (string.IsNullOrEmpty(target)) return new Dictionary<string, object> { { "ok", false }, { "error", "cancelled" } };
                    WriteAtomically(target, bytes);
                    return new Dictionary<string, object> { { "ok", true }, { "path", target } };
                }

                case "docs:save-new":
                {
                    string defaultName = args.Length > 0 ? Convert.ToString(args[0], CultureInfo.InvariantCulture) : "未命名.docx";
                    byte[] bytes = FromBase64(args.Length > 1 ? args[1] : null);
                    string dir = Environment.GetEnvironmentVariable("FILEMEOW_NEWFILE_DIR");
                    if (string.IsNullOrEmpty(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    Directory.CreateDirectory(dir);
                    string target = UniquePath(dir, defaultName);
                    WriteAtomically(target, bytes);
                    return new Dictionary<string, object> { { "ok", true }, { "path", target } };
                }

                case "docs:consume-new-blank": return false;
                case "docs:consume-ai-doc-content": return null;
                case "docs:consume-headless-export": return null;
                // One-way reports the renderer sends; no reply is used.
                case "docs:headless-export-done":
                case "docs:spell-diag":
                case "docs:context-menu-arm":
                case "docs:context-menu-claim":
                    return null;
                // Printing is desktop-only in the WebView2 build.
                case "docs:printers": return new object[0];
                // Opening a second document in the same editor asks first; answering
                // false would leave the editor blank, so allow the replacement.
                case "docs:confirm-document-replace": return true;
                case "docs:set-password": return new Dictionary<string, object> { { "ok", true } };
                case "docs:password-intent-revision": return 0;
                case "docs:discard-password-intents": return new Dictionary<string, object> { { "ok", true } };
                case "docs:write-recovery": return new Dictionary<string, object> { { "ok", false } };
                case "docs:accept-external-file": return null;

                case "docs:pick-image": return null;
                case "files:pick": return null;
                case "files:read": return null;
                case "office:list-font-families": return ListFontFamilies();
                case "docs:font-metrics": return null;
                case "docs:system-locale": return "zh-CN";
                case "docs:recent": return new object[0];
                // The tab strip maps over this; null would throw.
                case "win:list": return new object[0];
                case "win:new":
                case "win:focus": return null;
                // SpellLanguages is { active, available } — not { languages, ... }.
                case "docs:spell-languages":
                    return new Dictionary<string, object> { { "active", new object[0] }, { "available", new object[0] } };
                case "docs:spell-set-languages":
                    return new Dictionary<string, object> { { "active", new object[0] }, { "available", new object[0] } };
                case "docs:spell-add-word":
                case "docs:spell-ignore-word": return true;
                case "docs:spell-replace":
                case "docs:respell-kick": return null;

                default:
                    if (_loggedUnknown.Add(channel)) Console.Error.WriteLine("[office-rpc] unhandled channel: " + channel);
                    return null;
            }
        }

        static List<string> _fontCache;

        /// <summary>Installed font families for the editor's font picker (the Electron
        /// host answered this from Electron's font list; here the OS list is enough).</summary>
        static List<string> ListFontFamilies()
        {
            if (_fontCache != null) return _fontCache;
            var names = new List<string>();
            try
            {
                foreach (var family in System.Drawing.FontFamily.Families)
                    names.Add(family.Name);
            }
            catch { }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            _fontCache = names;
            return names;
        }

        Dictionary<string, object> OpenDocResult(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            byte[] bytes = File.ReadAllBytes(path);
            string hash;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            return new Dictionary<string, object>
            {
                { "path", info.FullName },
                { "name", info.Name },
                { "dataUrl", PutHandoff(bytes) },
                { "hash", hash },
                { "encrypted", false }
            };
        }

        static byte[] FromBase64(object value)
        {
            // The shim encodes ArrayBuffer arguments as { "$b64": "..." }; plain
            // strings are accepted too (curl tests, string channels).
            if (value is Dictionary<string, object>)
            {
                object inner;
                if (((Dictionary<string, object>)value).TryGetValue("$b64", out inner)) value = inner;
            }
            string b64 = value == null ? "" : Convert.ToString(value, CultureInfo.InvariantCulture);
            try { return Convert.FromBase64String(b64 ?? ""); }
            catch { throw new ApiException(400, "无效的 base64"); }
        }

        void WriteAtomically(string target, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string tmp = target + ".fp-" + Process.GetCurrentProcess().Id + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            if (File.Exists(target)) File.Delete(target);
            File.Move(tmp, target);
            Broadcast("saved", target);
            MarkWritten(target);
        }

        string SaveDialog(string defaultName, string sourcePath)
        {
            string testDir = Environment.GetEnvironmentVariable("FILEMEOW_SAVE_DIR");
            if (!string.IsNullOrEmpty(testDir))
            {
                Directory.CreateDirectory(testDir);
                return UniquePath(testDir, defaultName);
            }
            string target = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var dialog = new System.Windows.Forms.SaveFileDialog())
                    {
                        dialog.FileName = defaultName;
                        dialog.Filter = "Word 文档 (*.docx)|*.docx|所有文件 (*.*)|*.*";
                        if (!string.IsNullOrEmpty(sourcePath)) dialog.InitialDirectory = Path.GetDirectoryName(sourcePath);
                        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK) target = dialog.FileName;
                    }
                }
                catch { }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            return target;
        }

        /// <summary>
        /// Keeps an SSE response alive for the lifetime of the connection. The
        /// request handler must not return: the client loop closes the socket when
        /// it does, which used to kill the stream right after the hello frame.
        /// </summary>
        /// <summary>
        /// End-to-end check of the parts the editor bridge needs, answered over HTTP
        /// so a user can run it from the app (or a browser) and paste the result:
        /// read a sample .docx, hand its bytes over a one-shot URL, take them back,
        /// and write a temp copy.
        /// </summary>
        Dictionary<string, object> OfficeSelfTest()
        {
            var checks = new List<Dictionary<string, object>>();
            Action<string, bool, string> add = (name, ok, detail) =>
                checks.Add(new Dictionary<string, object> { { "name", name }, { "ok", ok }, { "detail", detail ?? "" } });

            string appRoot = Path.GetDirectoryName(_publicDir);
            string sample = null;
            try
            {
                string dir = Path.Combine(appRoot, "samples");
                if (Directory.Exists(dir))
                {
                    var files = Directory.GetFiles(dir, "*.docx");
                    if (files.Length > 0) sample = files[0];
                }
            }
            catch { }
            add("sample docx", sample != null, sample ?? "no .docx under samples/");

            if (sample != null)
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(sample);
                    add("read file", bytes.Length > 0, bytes.Length + " bytes");
                    string url = PutHandoff(bytes);
                    add("handoff url", url.Contains("/office-media/handoff/"), url);
                    string token = url.Substring(url.LastIndexOf('/') + 1);
                    byte[] taken = TakeHandoff(token);
                    add("handoff bytes match", taken != null && BytesEqual(taken, bytes), taken == null ? "null" : taken.Length + " bytes");
                    add("handoff is one-shot", TakeHandoff(token) == null, "");
                }
                catch (Exception ex) { add("read/handoff", false, ex.Message); }
            }

            // The app writes its own state under %LOCALAPPDATA%\FileMeowWebView2;
            // probe that first (TEMP is the fallback when a policy blocks it).
            string[] probeDirs = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FileMeowWebView2"),
                Path.GetTempPath()
            };
            string probeDetail = null;
            bool probeOk = false;
            foreach (string dir in probeDirs)
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    string tmp = Path.Combine(dir, "filemeow-selftest-" + Process.GetCurrentProcess().Id + ".docx");
                    File.WriteAllBytes(tmp, new byte[] { 1, 2, 3, 4 });
                    probeOk = File.Exists(tmp) && new FileInfo(tmp).Length == 4;
                    File.Delete(tmp);
                    probeDetail = dir;
                    break;
                }
                catch (Exception ex) { probeDetail = dir + " -> " + ex.Message; }
            }
            add("write access", probeOk, probeDetail);

            var fonts = ListFontFamilies();
            add("font list", fonts.Count > 0, fonts.Count + " families");

            bool allOk = true;
            foreach (var c in checks) if (!(bool)c["ok"]) allOk = false;
            return new Dictionary<string, object> { { "ok", allOk }, { "checks", checks } };
        }

        static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        void ServeSse(Stream stream, List<Stream> list, object gate, string helloJson)
        {
            var header = Encoding.ASCII.GetBytes(
                "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream; charset=utf-8\r\n" +
                "Cache-Control: no-store\r\nConnection: keep-alive\r\nX-Accel-Buffering: no\r\n\r\n");
            stream.Write(header, 0, header.Length);
            byte[] hello = Encoding.UTF8.GetBytes("data: " + helloJson + "\n\n");
            stream.Write(hello, 0, hello.Length);
            stream.Flush();
            lock (gate) list.Add(stream);
            try
            {
                byte[] ping = Encoding.ASCII.GetBytes(": ping\n\n");
                for (;;)
                {
                    Thread.Sleep(25000);
                    stream.Write(ping, 0, ping.Length);
                    stream.Flush();
                }
            }
            catch { }
            finally { lock (gate) list.Remove(stream); }
        }

        void BroadcastOffice(string channel, object payload)
        {
            string line = "data: " + _json.Serialize(new Dictionary<string, object>
            {
                { "channel", channel },
                { "payload", payload }
            }) + "\n\n";
            byte[] bytes = Encoding.UTF8.GetBytes(line);
            lock (_officeSseLock)
            {
                foreach (var stream in _officeSse.ToArray())
                {
                    try { stream.Write(bytes, 0, bytes.Length); stream.Flush(); }
                    catch { _officeSse.Remove(stream); }
                }
            }
        }

        /// <summary>Update the theme used by later editor pages and notify live ones.</summary>
        public void SetOfficeTheme(string theme)
        {
            _officeTheme = theme == "light" ? "light" : "dark";
            BroadcastOffice("app:theme-changed", _officeTheme);
        }

        public string OfficeTheme { get { return _officeTheme; } }

        /// <summary>
        /// Bridge test page for a normal browser: the host injects the shim into
        /// every WebView2 document, but a plain Edge/Chrome window gets no such
        /// injection. This page (plus /devtest/editor) loads the same shim as a
        /// script before the editor frame and reports whether the editor mounted,
        /// so the bridge can be checked without building/running the WebView2 host.
        /// </summary>
        void ServeDevTest(Stream stream, bool head)
        {
            const string html = "<!doctype html><meta charset=\"utf-8\"><title>FileMeow Office bridge test</title>"
                + "<style>body{font:13px system-ui;background:#101317;color:#e6e9ef;margin:0}"
                + "#bar{padding:8px 12px;border-bottom:1px solid #2a2f37}#status{color:#9aa4b2}"
                + "iframe{width:100%;height:calc(100vh - 96px);border:0}"
                + "pre{margin:4px 12px;max-height:70px;overflow:auto;color:#9aa4b2;font-size:11px}</style>"
                + "<div id=\"bar\">FileMeow Office 桥接测试 — <span id=\"status\">加载中…</span></div>"
                + "<iframe id=\"f\"></iframe><pre id=\"log\"></pre>"
                + "<script>var q=new URLSearchParams(location.search),file=q.get('file')||'',kind=q.get('kind')||'word';"
                + "var f=document.getElementById('f'),st=document.getElementById('status'),t0=Date.now();"
                + "document.getElementById('log').textContent='file: '+(file||'(未指定，编辑器会停在空白/开始页)');"
                + "f.src='/devtest/editor?kind='+encodeURIComponent(kind)+'&file='+encodeURIComponent(file);"
                + "var timer=setInterval(function(){try{var d=f.contentWindow.document;"
                + "if(d.querySelector('.app')||d.querySelector('.app-shell')){st.textContent='编辑器已挂载，用时 '+((Date.now()-t0)/1000).toFixed(1)+' 秒';clearInterval(timer);return;}"
                + "}catch(e){}if(Date.now()-t0>20000){st.textContent='20 秒内编辑器没有挂载';clearInterval(timer);}},300);"
                + "</script>";
            var res = new HttpResponse { ContentType = "text/html; charset=utf-8" };
            byte[] bytes = Encoding.UTF8.GetBytes(html);
            WriteHeaders(stream, res, bytes.Length, false, null);
            if (!head) stream.Write(bytes, 0, bytes.Length);
        }

        void ServeDevEditor(HttpRequest req, Stream stream, bool head)
        {
            string kind = (req.Query.ContainsKey("kind") ? req.Query["kind"] : "word") ?? "word";
            if (kind != "word" && kind != "slides" && kind != "sheets") kind = "word";
            string page = Path.Combine(_officeDir, "renderer", kind + ".html");
            if (!File.Exists(page)) { SendError(stream, 404, "editor page missing", head); return; }
            string html = File.ReadAllText(page, Encoding.UTF8);
            // Same directory as the real page, so its relative ./assets/... resolve.
            const string shimTag = "<script src=\"/bridge/word-desktop-shim.js\"></script>";
            int headAt = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
            html = headAt >= 0 ? html.Insert(headAt, shimTag) : shimTag + html;
            byte[] bytes = Encoding.UTF8.GetBytes(html);
            var res = new HttpResponse { ContentType = "text/html; charset=utf-8" };
            res.Headers["Cache-Control"] = "no-cache";
            WriteHeaders(stream, res, bytes.Length, false, null);
            if (!head) stream.Write(bytes, 0, bytes.Length);
        }

        void ServeHandoff(HttpRequest req, Stream stream, bool head)
        {
            const string prefix = "/office-media/handoff/";
            if (!req.Path.StartsWith(prefix, StringComparison.Ordinal)) { SendError(stream, 404, "404", head); return; }
            string token = req.Path.Substring(prefix.Length);
            byte[] bytes = TakeHandoff(token);
            if (bytes == null) { SendError(stream, 404, "handoff expired or already used", head); return; }
            var res = new HttpResponse { ContentType = "application/octet-stream" };
            res.Headers["Cache-Control"] = "no-store";
            WriteHeaders(stream, res, bytes.Length, false, null);
            if (!head) stream.Write(bytes, 0, bytes.Length);
        }

        void ServeFrom(string rootDir, string relative, Stream stream, bool head)
        {
            string rel = Uri.UnescapeDataString(relative).TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            string full = Path.GetFullPath(Path.Combine(rootDir, rel));
            if (!full.StartsWith(rootDir, StringComparison.OrdinalIgnoreCase))
            {
                SendError(stream, 403, "forbidden", head);
                return;
            }
            if (Directory.Exists(full)) full = Path.Combine(full, "index.html");
            if (!File.Exists(full)) { SendError(stream, 404, "404 Not Found", head); return; }
            var info = new FileInfo(full);
            var res = new HttpResponse { ContentType = MimeFor(full) };
            // Bundler output under assets/ is content-hashed, so it can be cached
            // forever: every Office tab builds a fresh iframe and would otherwise
            // re-download ~40 MB of engine code from this loopback server.
            bool hashed = full.IndexOf(Path.DirectorySeparatorChar + "assets" + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase) >= 0;
            res.Headers["Cache-Control"] = hashed
                ? "public, max-age=31536000, immutable"
                : "no-cache";
            WriteHeaders(stream, res, info.Length, false, null);
            if (head) return;
            using (var fs = File.OpenRead(full)) CopyRange(fs, stream, info.Length);
        }

        void ServeStatic(HttpRequest req, Stream stream, bool head)
        {
            string rel = Uri.UnescapeDataString(req.Path);
            if (rel == "/" || rel.Length == 0) rel = "/index.html";
            string full = Path.GetFullPath(Path.Combine(_publicDir, rel.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(_publicDir, StringComparison.OrdinalIgnoreCase))
            {
                SendError(stream, 403, "forbidden", head);
                return;
            }
            if (Directory.Exists(full)) full = Path.Combine(full, "index.html");
            if (!File.Exists(full)) { SendError(stream, 404, "404 Not Found", head); return; }
            var info = new FileInfo(full);
            var res = new HttpResponse { ContentType = MimeFor(full) };
            WriteHeaders(stream, res, info.Length, false, null);
            if (head) return;
            using (var fs = File.OpenRead(full)) CopyRange(fs, stream, info.Length);
        }

        void ServePreview(HttpRequest req, Stream stream, bool head)
        {
            string rel;
            try { rel = Uri.UnescapeDataString(req.Path.Substring("/preview/".Length)); }
            catch { rel = ""; }
            if (string.IsNullOrEmpty(rel)) { SendError(stream, 400, "bad path", head); return; }
            string target = Path.GetFullPath(rel);
            if (Directory.Exists(target)) target = Path.Combine(target, "index.html");
            if (!File.Exists(target)) { SendError(stream, 404, "404", head); return; }
            var info = new FileInfo(target);
            var res = new HttpResponse { ContentType = MimeFor(target) };
            res.Headers["Content-Security-Policy"] = "default-src 'self' data: blob: 'unsafe-inline' 'unsafe-eval'; connect-src 'self' data: blob:; frame-src 'none';";
            WriteHeaders(stream, res, info.Length, false, null);
            if (head) return;
            using (var fs = File.OpenRead(target)) CopyRange(fs, stream, info.Length);
        }

        string MimeFor(string path)
        {
            string type;
            return Mime.TryGetValue(Path.GetExtension(path), out type) ? type : "application/octet-stream";
        }

        // ------------------------------------------------------------ encoding

        static string Decode(byte[] buf, out string encoding, out string bom)
        {
            encoding = "utf8";
            bom = null;
            if (buf.Length >= 3 && buf[0] == 0xEF && buf[1] == 0xBB && buf[2] == 0xBF)
            {
                encoding = "utf8-bom"; bom = "utf8";
                return Encoding.UTF8.GetString(buf, 3, buf.Length - 3);
            }
            if (buf.Length >= 2 && buf[0] == 0xFF && buf[1] == 0xFE)
            {
                encoding = "utf16le"; bom = "utf16le";
                return Encoding.Unicode.GetString(buf, 2, buf.Length - 2);
            }
            if (buf.Length >= 2 && buf[0] == 0xFE && buf[1] == 0xFF)
            {
                encoding = "utf16be"; bom = "utf16be";
                return Encoding.BigEndianUnicode.GetString(buf, 2, buf.Length - 2);
            }
            try
            {
                return new UTF8Encoding(false, true).GetString(buf);
            }
            catch
            {
                foreach (var codePage in new[] { 936, 950, 932, 28591 })
                {
                    try
                    {
                        var text = Encoding.GetEncoding(codePage).GetString(buf);
                        if (text.IndexOf('\uFFFD') < 0)
                        {
                            encoding = CodePageName(codePage);
                            return text;
                        }
                    }
                    catch { }
                }
                encoding = "latin1";
                return Encoding.GetEncoding(28591).GetString(buf);
            }
        }

        static string CodePageName(int codePage)
        {
            switch (codePage)
            {
                case 936: return "gbk";
                case 950: return "big5";
                case 932: return "shift_jis";
                default: return "latin1";
            }
        }

        static byte[] Encode(string text, string encoding, string bom)
        {
            byte[] body;
            if (encoding == "utf16le") body = Encoding.Unicode.GetBytes(text);
            else if (encoding == "utf16be") body = Encoding.BigEndianUnicode.GetBytes(text);
            else if (!string.IsNullOrEmpty(encoding) && encoding != "utf8" && encoding != "utf8-bom")
            {
                int cp = encoding == "gbk" ? 936 : encoding == "big5" ? 950 : encoding == "shift_jis" ? 932 : 28591;
                body = Encoding.GetEncoding(cp).GetBytes(text);
            }
            else body = new UTF8Encoding(false).GetBytes(text);

            var prefix = new List<byte>();
            if (bom == "utf8") prefix.AddRange(new byte[] { 0xEF, 0xBB, 0xBF });
            else if (bom == "utf16le") prefix.AddRange(new byte[] { 0xFF, 0xFE });
            else if (bom == "utf16be") prefix.AddRange(new byte[] { 0xFE, 0xFF });
            if (prefix.Count == 0) return body;
            var result = new byte[prefix.Count + body.Length];
            prefix.CopyTo(result);
            Buffer.BlockCopy(body, 0, result, prefix.Count, body.Length);
            return result;
        }

        static bool LooksBinary(byte[] buf, string ext)
        {
            if (BinaryExt.Contains(ext)) return true;
            int n = Math.Min(buf.Length, 8000);
            if (n == 0) return false;
            int suspicious = 0;
            for (int i = 0; i < n; i++)
            {
                byte b = buf[i];
                if (b == 0) return true;
                if (b < 7 || (b > 13 && b < 27)) suspicious++;
            }
            return (double)suspicious / n > 0.12;
        }

        Dictionary<string, object> NewFile(Dictionary<string, object> body, string appRoot)
        {
            string type = (Str(body, "type") ?? "").ToLowerInvariant();
            string label, ext, template, defaultName;
            switch (type)
            {
                case "docx": label = "Word 文档"; ext = "docx"; template = "blank.docx"; defaultName = "未命名.docx"; break;
                case "xlsx": label = "Excel 表格"; ext = "xlsx"; template = "blank.xlsx"; defaultName = "未命名.xlsx"; break;
                case "pptx": label = "PowerPoint 演示文稿"; ext = "pptx"; template = "blank.pptx"; defaultName = "未命名.pptx"; break;
                case "md": label = "Markdown 文件"; ext = "md"; template = null; defaultName = "未命名.md"; break;
                case "txt": label = "文本文件"; ext = "txt"; template = null; defaultName = "未命名.txt"; break;
                default: throw new ApiException(400, "unsupported-type");
            }

            string target = null;
            string testDir = Environment.GetEnvironmentVariable("FILEMEOW_NEWFILE_DIR");
            if (!string.IsNullOrEmpty(testDir))
            {
                Directory.CreateDirectory(testDir);
                target = UniquePath(testDir, defaultName);
            }
            else
            {
                var thread = new Thread(() =>
                {
                    try
                    {
                        using (var dialog = new System.Windows.Forms.SaveFileDialog())
                        {
                            dialog.Title = "新建" + label;
                            dialog.FileName = defaultName;
                            dialog.Filter = label + " (*." + ext + ")|*." + ext;
                            dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK) target = dialog.FileName;
                        }
                    }
                    catch { }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
            }
            if (string.IsNullOrEmpty(target))
                return new Dictionary<string, object> { { "ok", false }, { "canceled", true } };

            if (Path.GetExtension(target).ToLowerInvariant() != "." + ext) target += "." + ext;
            try
            {
                if (template != null)
                {
                    string source = Path.Combine(appRoot, "templates", template);
                    if (!File.Exists(source)) return new Dictionary<string, object> { { "ok", false }, { "error", "missing-template" } };
                    File.Copy(source, target, true);
                }
                else File.WriteAllText(target, "", new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                return new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } };
            }
            return new Dictionary<string, object> { { "ok", true }, { "path", target }, { "ext", ext } };
        }

        static string UniquePath(string dir, string fileName)
        {
            string ext = Path.GetExtension(fileName);
            string stem = fileName.Substring(0, fileName.Length - ext.Length);
            string target = Path.Combine(dir, fileName);
            for (int i = 2; File.Exists(target); i++) target = Path.Combine(dir, stem + " (" + i + ")" + ext);
            return target;
        }

        // ------------------------------------------------------------ search

        sealed class NaturalComparer : IComparer<string>
        {
            public int Compare(string a, string b) { return StringComparer.Create(CultureInfo.GetCultureInfo("zh-CN"), true).Compare(a, b); }
        }

        static int FuzzyScore(string needle, string haystack)
        {
            string n = needle.ToLowerInvariant();
            string h = haystack.ToLowerInvariant();
            if (n.Length == 0) return 0;
            int direct = h.IndexOf(n, StringComparison.Ordinal);
            if (direct >= 0) return 1000 - direct + (direct == 0 ? 400 : 0);
            int hi = 0, score = 0, streak = 0;
            for (int i = 0; i < n.Length; i++)
            {
                int found = h.IndexOf(n[i], hi);
                if (found < 0) return -1;
                streak = found == hi ? streak + 1 : 0;
                score += 10 + streak * 6 - Math.Min(found - hi, 12);
                hi = found + 1;
            }
            return score;
        }

        List<object> SearchFiles(string root, string query, int limit)
        {
            var results = new List<object>();
            var deadline = DateTime.UtcNow.AddSeconds(4);
            int visited = 0;
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0 && results.Count < limit && DateTime.UtcNow < deadline && visited < 120000)
            {
                string dir = stack.Pop();
                string[] names;
                try { names = Directory.GetFileSystemEntries(dir); }
                catch { continue; }
                foreach (var full in names)
                {
                    visited++;
                    string name = Path.GetFileName(full);
                    if (name.StartsWith(".") && name != ".env") continue;
                    bool isDir = Directory.Exists(full);
                    if (isDir)
                    {
                        if (!_ignored.Contains(name.ToLowerInvariant())) stack.Push(full);
                        continue;
                    }
                    string rel = full.Substring(root.Length).TrimStart('\\', '/');
                    int score = Math.Max(FuzzyScore(query, name), FuzzyScore(query, rel) - 120);
                    if (score > 0)
                    {
                        results.Add(new Dictionary<string, object>
                        {
                            { "name", name },
                            { "path", full },
                            { "rel", rel },
                            { "score", score },
                            { "ext", Path.GetExtension(name).TrimStart('.').ToLowerInvariant() }
                        });
                    }
                }
            }
            return results.OrderByDescending(r => (int)((Dictionary<string, object>)r)["score"]).Take(limit).ToList();
        }

        Dictionary<string, object> Grep(string root, string query, bool useRegex, bool caseSensitive, int limit)
        {
            if (string.IsNullOrEmpty(query) || query.Trim().Length == 0)
                return new Dictionary<string, object> { { "results", new object[0] }, { "scanned", 0 } };

            Regex re;
            try
            {
                string pattern = useRegex ? query : Regex.Escape(query);
                re = new Regex(pattern, (caseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase));
            }
            catch (Exception ex) { throw new ApiException(400, "正则表达式无效：" + ex.Message); }

            var results = new List<object>();
            var deadline = DateTime.UtcNow.AddSeconds(6);
            int scanned = 0;
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0 && results.Count < limit && DateTime.UtcNow < deadline && scanned < 6000)
            {
                string dir = stack.Pop();
                string[] names;
                try { names = Directory.GetFileSystemEntries(dir); } catch { continue; }
                foreach (var full in names)
                {
                    if (results.Count >= limit || DateTime.UtcNow > deadline) break;
                    string name = Path.GetFileName(full);
                    if (name.StartsWith(".")) continue;
                    bool isDir = Directory.Exists(full);
                    if (isDir)
                    {
                        if (!_ignored.Contains(name.ToLowerInvariant())) stack.Push(full);
                        continue;
                    }
                    string ext = Path.GetExtension(name).TrimStart('.').ToLowerInvariant();
                    if (BinaryExt.Contains(ext)) continue;
                    var info = new FileInfo(full);
                    if (!info.Exists || info.Length == 0 || info.Length > 2 * 1024 * 1024) continue;
                    scanned++;
                    string text;
                    try
                    {
                        var buf = File.ReadAllBytes(full);
                        var probe = new byte[Math.Min(buf.Length, 4096)];
                        Buffer.BlockCopy(buf, 0, probe, 0, probe.Length);
                        if (LooksBinary(probe, ext)) continue;
                        string enc, bom;
                        text = Decode(buf, out enc, out bom);
                    }
                    catch { continue; }
                    var lines = text.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        var m = re.Match(lines[i]);
                        if (!m.Success) continue;
                        results.Add(new Dictionary<string, object>
                        {
                            { "path", full },
                            { "rel", full.Substring(root.Length).TrimStart('\\', '/') },
                            { "name", name },
                            { "ext", ext },
                            { "line", i + 1 },
                            { "col", m.Index + 1 },
                            { "text", lines[i].Length > 400 ? lines[i].Substring(0, 400) : lines[i] },
                            { "match", m.Value.Length > 120 ? m.Value.Substring(0, 120) : m.Value }
                        });
                        if (results.Count >= limit) break;
                    }
                }
            }
            return new Dictionary<string, object> { { "results", results }, { "scanned", scanned }, { "root", root } };
        }

        // ------------------------------------------------------------ watchers / sse

        /// <summary>Our own writes are temp-file + rename, which the watcher sees as
        /// Removed/Renamed. Remember recent writes so the UI is not told that its own
        /// save deleted the file.</summary>
        readonly Dictionary<string, DateTime> _recentWrites = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly object _recentWriteLock = new object();

        void MarkWritten(string path)
        {
            try
            {
                lock (_recentWriteLock) _recentWrites[Path.GetFullPath(path)] = DateTime.UtcNow;
            }
            catch { }
        }

        bool WasJustWritten(string path)
        {
            try
            {
                lock (_recentWriteLock)
                {
                    DateTime at;
                    if (!_recentWrites.TryGetValue(Path.GetFullPath(path), out at)) return false;
                    return (DateTime.UtcNow - at).TotalSeconds < 4;
                }
            }
            catch { return false; }
        }

        void Watch(string file)
        {
            lock (_watchers)
            {
                if (_watchers.ContainsKey(file)) return;
                var dir = Path.GetDirectoryName(file);
                if (dir == null || !Directory.Exists(dir)) return;
                var watcher = new FileSystemWatcher(dir, Path.GetFileName(file));
                watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName;
                var timer = new System.Threading.Timer(_ => { }, null, Timeout.Infinite, Timeout.Infinite);
                watcher.Changed += (s, e) => { if (!WasJustWritten(file)) Broadcast("change", file); };
                watcher.Created += (s, e) => { if (!WasJustWritten(file)) Broadcast("change", file); };
                watcher.Deleted += (s, e) => { if (!WasJustWritten(file)) Broadcast("removed", file); };
                watcher.Renamed += (s, e) => { if (!WasJustWritten(file)) Broadcast("removed", file); };
                watcher.EnableRaisingEvents = true;
                _watchers[file] = watcher;
            }
        }

        void Unwatch(string file)
        {
            lock (_watchers)
            {
                FileSystemWatcher w;
                if (_watchers.TryGetValue(file, out w))
                {
                    try { w.EnableRaisingEvents = false; w.Dispose(); } catch { }
                    _watchers.Remove(file);
                }
            }
        }

        void Broadcast(string type, string path)
        {
            string payload = "{\"type\":\"" + type + "\",\"path\":" + _json.Serialize(path) + ",\"at\":" + NowMs() + "}";
            lock (_sseLock)
            {
                var dead = new List<Stream>();
                foreach (var stream in _sse)
                {
                    try { WriteEvent(stream, payload); }
                    catch { dead.Add(stream); }
                }
                foreach (var d in dead) _sse.Remove(d);
            }
        }

        static void WriteEvent(Stream stream, string json)
        {
            var bytes = Encoding.UTF8.GetBytes("data: " + json + "\n\n");
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }
    }
}
