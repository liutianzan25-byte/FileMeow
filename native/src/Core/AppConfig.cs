using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace FileMeow.Core
{
    /// <summary>
    /// Shared user data store. Deliberately uses the same location and keys as
    /// FileMeow 1.x (~/.qoder-file-meow/config.json) so existing favorites,
    /// recents and settings carry over without an import step.
    /// </summary>
    public sealed class AppStore
    {
        public readonly string HomeDir;
        public readonly string ConfigPath;
        public readonly string SessionPath;
        public AppSettings Settings;
        public readonly List<RecentEntry> Recents = new List<RecentEntry>();
        public readonly List<RecentEntry> Bookmarks = new List<RecentEntry>();
        private readonly Dictionary<string, object> root = new Dictionary<string, object>();
        public const long DayMs = 24L * 60 * 60 * 1000;
        public const int MaxRecents = 60;
        public const int MaxSessionFiles = 30;

        public AppStore(string homeDir)
        {
            HomeDir = homeDir;
            ConfigPath = Path.Combine(homeDir, "config.json");
            SessionPath = Path.Combine(homeDir, "native-session.json");
            Settings = new AppSettings();
            Load();
        }

        public static string DefaultHome()
        {
            string overrideHome = Environment.GetEnvironmentVariable("FILEMEOW_HOME");
            if (!string.IsNullOrEmpty(overrideHome)) return overrideHome;
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrEmpty(profile)) profile = Environment.GetEnvironmentVariable("USERPROFILE");
            return Path.Combine(profile, ".qoder-file-meow");
        }

        public static long NowMs() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }

        private void Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    Dictionary<string, object> data = JsonUtil.ParseObject(File.ReadAllText(ConfigPath, Encoding.UTF8));
                    if (data != null)
                    {
                        foreach (KeyValuePair<string, object> kv in data) root[kv.Key] = kv.Value;
                        object settingsObj;
                        if (root.TryGetValue("settings", out settingsObj))
                            Settings = AppSettings.FromDictionary(settingsObj as Dictionary<string, object>);
                        LoadEntries(root.ContainsKey("recent") ? root["recent"] : null, Recents);
                        if (Recents.Count == 0 && root.ContainsKey("recents")) LoadEntries(root["recents"], Recents);
                        LoadEntries(root.ContainsKey("bookmarks") ? root["bookmarks"] : null, Bookmarks);
                    }
                }
            }
            catch { /* corrupt or unreadable config: start with defaults, never destroy the file until saving */ }
            // Keep stored history for at most one month and 60 entries regardless
            // of the narrower viewing range (the previous 1.1.x semantics).
            long now = NowMs();
            Recents.RemoveAll(delegate(RecentEntry e) { return e == null || string.IsNullOrEmpty(e.Path) || e.At <= 0 || now - e.At > RangeSpec.MaxDays * DayMs; });
            if (Settings.RecentDays <= 0) Recents.Clear();
        }

        private static void LoadEntries(object raw, List<RecentEntry> into)
        {
            if (raw == null) return;
            System.Collections.IEnumerable list = raw as System.Collections.IEnumerable;
            if (list == null || raw is string) return;
            foreach (object item in list)
            {
                Dictionary<string, object> d = item as Dictionary<string, object>;
                if (d == null) continue;
                string path = JsonUtil.Str(d, "path", "");
                if (string.IsNullOrEmpty(path)) continue;
                RecentEntry e = new RecentEntry();
                e.Path = path;
                e.Name = JsonUtil.Str(d, "name", Path.GetFileName(path));
                e.Ext = JsonUtil.Str(d, "ext", Path.GetExtension(path).TrimStart('.'));
                e.At = JsonUtil.Long(d, "at", 0);
                into.Add(e);
            }
        }

        private Dictionary<string, object> EntryDict(RecentEntry e)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["path"] = e.Path;
            d["name"] = string.IsNullOrEmpty(e.Name) ? Path.GetFileName(e.Path) : e.Name;
            d["ext"] = string.IsNullOrEmpty(e.Ext) ? Path.GetExtension(e.Path).TrimStart('.').ToLowerInvariant() : e.Ext;
            d["at"] = e.At;
            return d;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(HomeDir);
                root["bookmarks"] = Bookmarks.Select(EntryDict).ToList();
                root["recent"] = Recents.Select(EntryDict).ToList();
                root["settings"] = Settings.ToDictionary();
                string json = JsonUtil.Stringify(root, true) + "\n";
                WriteAtomic(ConfigPath, new UTF8Encoding(false).GetBytes(json));
            }
            catch { /* keep the app usable even on a read-only profile */ }
        }

        public static void WriteAtomic(string path, byte[] bytes)
        {
            string dir = Path.GetDirectoryName(path);
            Directory.CreateDirectory(dir);
            string tmp = Path.Combine(dir, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (FileStream fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null, true); }
                    catch
                    {
                        try { File.Delete(path); } catch { }
                        File.Move(tmp, path);
                    }
                }
                else File.Move(tmp, path);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        /// <summary>Entries allowed by the "历史记录查看范围" setting.</summary>
        public List<RecentEntry> VisibleRecents(long nowMs)
        {
            List<RecentEntry> result = new List<RecentEntry>();
            int days = RangeSpec.Normalize(Settings.RecentDays, 3);
            if (days <= 0) return result;
            long ttl = days * DayMs;
            foreach (RecentEntry e in Recents)
            {
                if (e != null && !string.IsNullOrEmpty(e.Path) && e.At > 0 && nowMs - e.At <= ttl) result.Add(e);
            }
            return result;
        }

        public void RecordRecent(string path, long nowMs)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (Path.IsPathRooted(path)) path = Path.GetFullPath(path);
            if (RangeSpec.Normalize(Settings.RecentDays, 3) <= 0)
            {
                if (Recents.Count > 0) { Recents.Clear(); Save(); }
                return;
            }
            Recents.RemoveAll(delegate(RecentEntry e) { return e == null || string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase); });
            Recents.Insert(0, RecentEntry.FromPath(path, nowMs));
            long horizon = RangeSpec.MaxDays * DayMs;
            Recents.RemoveAll(delegate(RecentEntry e) { return e == null || e.At <= 0 || nowMs - e.At > horizon; });
            if (Recents.Count > MaxRecents) Recents.RemoveRange(MaxRecents, Recents.Count - MaxRecents);
            Save();
        }

        public void RemoveRecent(string path)
        {
            if (Recents.RemoveAll(delegate(RecentEntry e) { return string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase); }) > 0) Save();
        }

        public void ClearRecents()
        {
            if (Recents.Count > 0) { Recents.Clear(); Save(); }
        }

        public bool IsBookmark(string path)
        {
            return Bookmarks.Any(delegate(RecentEntry e) { return string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase); });
        }

        public bool ToggleBookmark(string path, long nowMs)
        {
            int removed = Bookmarks.RemoveAll(delegate(RecentEntry e) { return string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase); });
            if (removed > 0) { Save(); return false; }
            Bookmarks.Insert(0, RecentEntry.FromPath(path, nowMs));
            Save();
            return true;
        }

        public void RemoveBookmark(string path)
        {
            if (Bookmarks.RemoveAll(delegate(RecentEntry e) { return string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase); }) > 0) Save();
        }

        /// <summary>Call after changing Settings. Returns true when recents were cleared by turning history off.</summary>
        public bool ApplySettings(AppSettings updated)
        {
            bool wasOn = RangeSpec.Normalize(Settings.RecentDays, 3) > 0;
            bool nowOn = RangeSpec.Normalize(updated.RecentDays, 3) > 0;
            Settings = updated;
            bool cleared = false;
            if (!nowOn && wasOn && Recents.Count > 0) { Recents.Clear(); cleared = true; }
            if (!nowOn && Recents.Count > 0) { Recents.Clear(); cleared = true; }
            Save();
            return cleared;
        }

        public void SaveSession(IEnumerable<string> paths, string activePath, long savedAt)
        {
            SaveSession(paths, activePath, savedAt, 0, double.NaN);
        }

        public void SaveSession(IEnumerable<string> paths, string activePath, long savedAt, int sidebarWidth, double splitRatio)
        {
            try
            {
                Directory.CreateDirectory(HomeDir);
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["savedAt"] = savedAt;
                d["activePath"] = activePath ?? "";
                List<object> files = new List<object>();
                if (paths != null) foreach (string p in paths.Take(MaxSessionFiles)) if (!string.IsNullOrEmpty(p)) files.Add(p);
                d["files"] = files;
                if (sidebarWidth > 0) d["sidebarWidth"] = sidebarWidth;
                if (!double.IsNaN(splitRatio)) d["splitRatio"] = Math.Round(splitRatio, 4);
                WriteAtomic(SessionPath, new UTF8Encoding(false).GetBytes(JsonUtil.Stringify(d, true) + "\n"));
            }
            catch { }
        }

        /// <summary>A broken/missing layout falls back to the original 280px / 46% defaults.</summary>
        public void LoadLayoutState(out int sidebarWidth, out double splitRatio)
        {
            sidebarWidth = 280;
            splitRatio = 0.46;
            try
            {
                if (!File.Exists(SessionPath)) return;
                Dictionary<string, object> d = JsonUtil.ParseObject(File.ReadAllText(SessionPath, Encoding.UTF8));
                if (d == null) return;
                int w = JsonUtil.Int(d, "sidebarWidth", 280);
                sidebarWidth = Math.Max(190, Math.Min(560, w));
                object rawRatio;
                if (d.TryGetValue("splitRatio", out rawRatio) && rawRatio != null)
                {
                    double r = Convert.ToDouble(rawRatio, CultureInfo.InvariantCulture);
                    if (!double.IsNaN(r) && !double.IsInfinity(r)) splitRatio = Math.Max(0.2, Math.Min(0.8, r));
                }
            }
            catch { }
        }

        /// <summary>
        /// Returns files of a saved session only when "打开新文件时恢复未关闭的文件"
        /// allows it. A legacy session without savedAt is restored once (and stamped
        /// on the next SaveSession).
        /// </summary>
        public List<string> LoadRestorableSession(long nowMs, out string activePath)
        {
            activePath = null;
            List<string> result = new List<string>();
            int days = RangeSpec.Normalize(Settings.RestoreDays, 30);
            if (days <= 0 || !File.Exists(SessionPath)) return result;
            try
            {
                Dictionary<string, object> d = JsonUtil.ParseObject(File.ReadAllText(SessionPath, Encoding.UTF8));
                if (d == null) return result;
                long savedAt = JsonUtil.Long(d, "savedAt", -1);
                bool legacy = !d.ContainsKey("savedAt") || savedAt < 0;
                if (!legacy)
                {
                    if (savedAt <= 0 || nowMs - savedAt > days * DayMs) return result;
                }
                object filesObj = d.ContainsKey("files") ? d["files"] : null;
                System.Collections.IEnumerable list = filesObj as System.Collections.IEnumerable;
                if (list == null) return result;
                foreach (object item in list)
                {
                    string p = item as string;
                    if (!string.IsNullOrEmpty(p) && File.Exists(p)) result.Add(p);
                }
                if (result.Count == 0) return result;
                string wanted = JsonUtil.Str(d, "activePath", null);
                if (!string.IsNullOrEmpty(wanted) && !result.Any(delegate(string p) { return string.Equals(p, wanted, StringComparison.OrdinalIgnoreCase); }))
                    wanted = result[result.Count - 1];
                activePath = wanted;
                return result;
            }
            catch { return result; }
        }
    }
}
