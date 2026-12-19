using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace FileMeow.Core
{
    public enum FileKind
    {
        Unknown,
        Text,
        Markdown,
        Csv,
        Image,
        Pdf,
        Word,
        Excel,
        PowerPoint,
        Archive,
        Binary,
        Unsupported
    }

    public static class AppInfo
    {
        public const string Name = "FileMeow";
        public const string Version = "2.1.0";
        public const string Edition = "Native";
        public const string TagLine = "原生内核 · 更轻、更快、更省";
        public const int MaxTextBytes = 12 * 1024 * 1024;
        public const string ReleasesUrl = "https://github.com/liutianzan25-byte/FileMeow/releases";
        public const string RepoUrl = "https://github.com/liutianzan25-byte/FileMeow";
    }

    public static class RangeSpec
    {
        public const int MaxDays = 30;
        public static readonly int[] RecentChoices = new int[] { 0, 1, 3, 7, 14, 30 };
        public static readonly int[] RestoreChoices = new int[] { 0, 1, 3, 7, 30 };

        public static int Normalize(object raw, int fallback)
        {
            if (raw == null) return fallback;
            if (raw is string && ((string)raw).Length == 0) return fallback;
            try
            {
                double d = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
                if (double.IsNaN(d) || double.IsInfinity(d)) return fallback;
                int n = (int)Math.Round(d, MidpointRounding.AwayFromZero);
                if (n < 0) n = 0;
                if (n > MaxDays) n = MaxDays;
                return n;
            }
            catch { return fallback; }
        }

        /// <summary>3 → "3 天", 7 → "一周", 14 → "两周", 30 → "一个月".</summary>
        public static string RecentLabel(int days)
        {
            int n = Normalize(days, 0);
            if (n == 0) return "从不保留";
            if (n == 7) return "一周";
            if (n == 14) return "两周";
            if (n == 30) return "一个月";
            return n + " 天";
        }

        public static string RecentHint(int days)
        {
            int n = Normalize(days, 0);
            if (n == 0) return "从不保留";
            if (n == 7) return "最近 7 天";
            if (n == 14) return "最近 14 天";
            if (n == 30) return "最近 30 天";
            return "最近 " + n + " 天";
        }

        public static string RestoreLabel(int days)
        {
            int n = Normalize(days, 0);
            if (n == 0) return "从不打开";
            if (n == 1) return "1 天内";
            if (n == 3) return "3 天内";
            if (n == 7) return "一周内";
            if (n == 30) return "一个月内";
            return n + " 天内";
        }
    }

    public sealed class AppSettings
    {
        public string Theme = "dark";
        public int FontSize = 14;
        public int MdWidth = 1020;
        public int EditorFontSize = 13;
        public bool WordWrap = true;
        public bool ShowHidden = false;
        public int TabSize = 2;
        public bool AutoSave = false;
        public int RecentDays = 3;
        public int RestoreDays = 30;

        public AppSettings Clone()
        {
            return (AppSettings)MemberwiseClone();
        }

        public static AppSettings FromDictionary(Dictionary<string, object> d)
        {
            AppSettings s = new AppSettings();
            if (d == null) return s;
            s.Theme = string.Equals(JsonUtil.Str(d, "theme", "dark"), "light", StringComparison.OrdinalIgnoreCase) ? "light" : "dark";
            s.FontSize = Clamp(JsonUtil.Int(d, "fontSize", 14), 11, 26);
            s.MdWidth = Clamp(JsonUtil.Int(d, "mdWidth", 1020), 480, 1600);
            s.EditorFontSize = Clamp(JsonUtil.Int(d, "editorFontSize", 13), 10, 28);
            s.WordWrap = JsonUtil.Bool(d, "wordWrap", true);
            s.ShowHidden = JsonUtil.Bool(d, "showHidden", false);
            s.TabSize = Clamp(JsonUtil.Int(d, "tabSize", 2), 1, 8);
            s.AutoSave = JsonUtil.Bool(d, "autoSave", false);
            s.RecentDays = RangeSpec.Normalize(d.ContainsKey("recentDays") ? d["recentDays"] : null, 3);
            s.RestoreDays = RangeSpec.Normalize(d.ContainsKey("restoreDays") ? d["restoreDays"] : null, 30);
            return s;
        }

        private static int Clamp(int v, int min, int max) { return v < min ? min : (v > max ? max : v); }

        public Dictionary<string, object> ToDictionary()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["theme"] = Theme;
            d["fontSize"] = FontSize;
            d["mdWidth"] = MdWidth;
            d["editorFontSize"] = EditorFontSize;
            d["wordWrap"] = WordWrap;
            d["showHidden"] = ShowHidden;
            d["tabSize"] = TabSize;
            d["autoSave"] = AutoSave;
            d["recentDays"] = RecentDays;
            d["restoreDays"] = RestoreDays;
            return d;
        }

        public bool IsLight { get { return Theme == "light"; } }
    }

    public sealed class RecentEntry
    {
        public string Path;
        public string Name;
        public string Ext;
        public long At;

        public static RecentEntry FromPath(string path, long at)
        {
            RecentEntry e = new RecentEntry();
            e.Path = path;
            e.Name = System.IO.Path.GetFileName(path);
            e.Ext = System.IO.Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
            e.At = at;
            return e;
        }
    }

    public sealed class LanguageSpec
    {
        public string Label;
        public string Lexer;
        public string Keywords;     // optional primary keyword set for Cpp-style lexers
        public bool IsMarkupCss;
    }

    public static class FileClassifier
    {
        private static readonly HashSet<string> ArchiveExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "zip", "jar", "war", "ear", "nupkg", "apk", "tar", "gz", "tgz" };
        private static readonly HashSet<string> ImageExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "png", "jpg", "jpeg", "gif", "bmp", "tif", "tiff", "ico", "webp" };
        private static readonly HashSet<string> MediaExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "mp3", "wav", "ogg", "flac", "m4a", "aac", "wma", "opus", "mp4", "mkv", "mov", "avi", "webm", "wmv", "flv", "m4v", "mpg", "mpeg" };
        private static readonly HashSet<string> BinaryExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "exe", "dll", "so", "dylib", "bin", "dat", "db", "sqlite", "sqlite3", "pyc", "class", "o", "obj", "wasm", "ttf", "otf", "woff", "woff2", "eot", "psd", "blend", "sketch", "fig", "dmg", "iso", "doc", "xls", "ppt", "odt", "odp", "rtf", "rar", "7z", "bz2", "xz" };

        public static string ExtOf(string path)
        {
            try { return Path.GetExtension(path).TrimStart('.').ToLowerInvariant(); }
            catch { return string.Empty; }
        }

        /// <summary>Classify from the extension alone. Unknown files return Unknown and can be sniffed by content.</summary>
        public static FileKind ClassifyByExtension(string path)
        {
            string ext = ExtOf(path);
            if (ext == "md" || ext == "markdown" || ext == "mdx" || ext == "mdown") return FileKind.Markdown;
            if (ext == "csv" || ext == "tsv") return FileKind.Csv;
            if (ImageExts.Contains(ext)) return FileKind.Image;
            if (ext == "pdf") return FileKind.Pdf;
            if (ext == "docx" || ext == "docm" || ext == "dotx") return FileKind.Word;
            if (ext == "xlsx" || ext == "xlsm" || ext == "xltx" || ext == "ods") return FileKind.Excel;
            if (ext == "pptx" || ext == "pptm" || ext == "potx") return FileKind.PowerPoint;
            if (ArchiveExts.Contains(ext)) return FileKind.Archive;
            if (BinaryExts.Contains(ext) || MediaExts.Contains(ext)) return FileKind.Binary;
            if (ext == "txt" || ext == "log" || ext == "html" || ext == "htm" || ext == "xhtml" || ext == "xml" || ext == "svg" || ext == "css" || ext == "json" || ext == "jsonc" || ext == "json5" || ext == "yaml" || ext == "yml" || ext == "toml" || ext == "ini" || ext == "cfg" || ext == "conf" || ext == "properties" || ext == "diff" || ext == "patch" || ext == "ipynb" || ext == "tex" || ext == "rst" || ext == "adoc" || ext == "srt" || ext == "vtt" || ext == "sql" || ext == "graphql" || ext == "gql" || ext == "bat" || ext == "cmd" || ext == "ps1" || ext == "sh" || ext == "bash" || ext == "zsh" || ext == "fish" || ext == "js" || ext == "mjs" || ext == "cjs" || ext == "jsx" || ext == "ts" || ext == "tsx" || ext == "vue" || ext == "svelte" || ext == "py" || ext == "pyw" || ext == "rb" || ext == "php" || ext == "java" || ext == "kt" || ext == "kts" || ext == "scala" || ext == "groovy" || ext == "gradle" || ext == "c" || ext == "h" || ext == "cc" || ext == "cpp" || ext == "cxx" || ext == "hpp" || ext == "hh" || ext == "cs" || ext == "fs" || ext == "vb" || ext == "go" || ext == "rs" || ext == "swift" || ext == "m" || ext == "mm" || ext == "lua" || ext == "pl" || ext == "pm" || ext == "r" || ext == "dart" || ext == "zig" || ext == "sql") return FileKind.Text;
            return FileKind.Unknown;
        }

        public static FileKind ClassifyWithSniff(string path)
        {
            FileKind k = ClassifyByExtension(path);
            if (k != FileKind.Unknown) return k;
            try
            {
                byte[] buffer = new byte[4096];
                int read;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    read = fs.Read(buffer, 0, buffer.Length);
                }
                if (read <= 0) return FileKind.Text;
                // BOM-carrying UTF-16 text is still text.
                if (read >= 2 && ((buffer[0] == 0xFF && buffer[1] == 0xFE) || (buffer[0] == 0xFE && buffer[1] == 0xFF))) return FileKind.Text;
                int control = 0;
                for (int i = 0; i < read; i++)
                {
                    byte b = buffer[i];
                    if (b == 0) return FileKind.Binary;
                    if (b < 8 || (b > 13 && b < 32)) control++;
                }
                if (control > read / 20) return FileKind.Binary;
            }
            catch { }
            return FileKind.Text;
        }

        public static string CategoryLabel(FileKind kind, string path)
        {
            string ext = ExtOf(path);
            switch (kind)
            {
                case FileKind.Markdown: return "Markdown";
                case FileKind.Csv: return ext == "tsv" ? "TSV 表格" : "CSV 表格";
                case FileKind.Image: return ext.Length > 0 ? ext.ToUpperInvariant() + " 图片" : "图片";
                case FileKind.Pdf: return "PDF 文档";
                case FileKind.Word: return "Word 文档";
                case FileKind.Excel: return "Excel 工作簿";
                case FileKind.PowerPoint: return "PowerPoint 演示文稿";
                case FileKind.Archive: return "压缩包";
                case FileKind.Binary: return MediaExts.Contains(ext) ? "媒体文件" : "二进制文件";
                case FileKind.Unsupported: return "未支持格式";
                default:
                    if (ext == "json" || ext == "jsonc" || ext == "json5") return "JSON";
                    if (ext == "html" || ext == "htm" || ext == "xhtml") return "HTML 源码";
                    if (ext == "diff" || ext == "patch") return "Diff";
                    if (ext == "ipynb") return "Jupyter Notebook";
                    LanguageSpec lang = Language(ext);
                    return lang != null && lang.Label.Length > 0 ? lang.Label : "文本";
            }
        }

        public static string Badge(FileKind kind, string path)
        {
            string ext = ExtOf(path).ToUpperInvariant();
            switch (kind)
            {
                case FileKind.Markdown: return "MD";
                case FileKind.Csv: return ext;
                case FileKind.Pdf: return "PDF";
                case FileKind.Word: return "DOC";
                case FileKind.Excel: return "XLS";
                case FileKind.PowerPoint: return "PPT";
                case FileKind.Archive: return ext == "ZIP" ? "ZIP" : "ARC";
                case FileKind.Image: return "IMG";
                case FileKind.Binary: return "BIN";
                default: break;
            }
            if (ext.Length > 4) ext = ext.Substring(0, 4);
            if (ext.Length == 0) ext = "TXT";
            return ext;
        }

        public static Color Accent(FileKind kind, string path)
        {
            string ext = ExtOf(path);
            switch (kind)
            {
                case FileKind.Markdown: return Color.FromArgb(35, 199, 176);
                case FileKind.Csv: return Color.FromArgb(55, 181, 121);
                case FileKind.Pdf: return Color.FromArgb(235, 82, 82);
                case FileKind.Word: return Color.FromArgb(72, 149, 239);
                case FileKind.Excel: return Color.FromArgb(54, 181, 107);
                case FileKind.PowerPoint: return Color.FromArgb(236, 118, 62);
                case FileKind.Archive: return Color.FromArgb(203, 160, 64);
                case FileKind.Image: return Color.FromArgb(188, 123, 240);
                case FileKind.Binary: return Color.FromArgb(133, 146, 166);
                default: break;
            }
            if (ext == "json" || ext == "jsonc") return Color.FromArgb(235, 197, 74);
            if (ext == "js" || ext == "mjs" || ext == "cjs" || ext == "jsx" || ext == "ts" || ext == "tsx") return Color.FromArgb(240, 208, 68);
            if (ext == "html" || ext == "htm" || ext == "css" || ext == "scss") return Color.FromArgb(242, 125, 84);
            if (ext == "py") return Color.FromArgb(85, 166, 226);
            if (ext == "cs" || ext == "java" || ext == "go" || ext == "rs" || ext == "c" || ext == "cpp") return Color.FromArgb(155, 142, 235);
            return Color.FromArgb(111, 168, 220);
        }

        public static bool IsOffice(FileKind kind)
        {
            return kind == FileKind.Word || kind == FileKind.Excel || kind == FileKind.PowerPoint;
        }

        public static bool IsMedia(string path)
        {
            return MediaExts.Contains(ExtOf(path));
        }

        public static bool IsHtml(string path)
        {
            string ext = ExtOf(path);
            return ext == "html" || ext == "htm" || ext == "xhtml";
        }

        public static bool IsJson(string path)
        {
            string ext = ExtOf(path);
            return ext == "json" || ext == "jsonc";
        }

        public static LanguageSpec Language(string ext)
        {
            switch (ext)
            {
                case "py": case "pyw": return new LanguageSpec { Label = "Python", Lexer = "python", Keywords = "False None True and as assert async await break class continue def del elif else except finally for from global if import in is lambda nonlocal not or pass raise return try while with yield" };
                case "js": case "mjs": case "cjs": case "jsx": return new LanguageSpec { Label = "JavaScript", Lexer = "cpp", Keywords = "abstract arguments await boolean break byte case catch char class const constructor continue debugger default delete do double else enum eval export extends false final finally float for function goto if implements import in instanceof int interface let long native new null package private protected public return short static super switch synchronized this throw throws transient true try typeof var void volatile while with yield async of from as get set" };
                case "ts": case "tsx": return new LanguageSpec { Label = "TypeScript", Lexer = "cpp", Keywords = "abstract any as asserts async await boolean break case catch class const constructor continue debugger declare default delete do else enum export extends false finally for from function get if implements import in infer instanceof interface is keyof let module namespace never new null number object of package private protected public readonly return set static string super switch symbol this throw true try type typeof undefined unique unknown var void while with yield" };
                case "cs": return new LanguageSpec { Label = "C#", Lexer = "cpp", Keywords = "abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while async await var dynamic record init get set value nameof when where yield partial" };
                case "java": case "kt": case "kts": case "scala": case "groovy": case "gradle": return new LanguageSpec { Label = ext == "java" ? "Java" : "JVM", Lexer = "cpp", Keywords = "abstract assert boolean break byte case catch char class const continue default do double else enum extends final finally float for goto if implements import instanceof int interface long native new package private protected public return short static strictfp super switch synchronized this throw throws transient try void volatile while true false null var val fun when object is in out override open data sealed suspend lateinit by constructor companion init" };
                case "c": case "h": case "cc": case "cpp": case "cxx": case "hpp": case "hh": case "m": case "mm": return new LanguageSpec { Label = ext == "c" || ext == "h" ? "C" : "C / C++", Lexer = "cpp", Keywords = "alignas alignof auto bool break case catch char char16_t char32_t class const constexpr const_cast continue decltype default delete do double dynamic_cast else enum explicit export extern false float for friend goto if inline int long mutable namespace new noexcept nullptr operator private protected public register reinterpret_cast return short signed sizeof static static_assert static_cast struct switch template this thread_local throw true try typedef typeid typename union unsigned using virtual void volatile wchar_t while" };
                case "go": return new LanguageSpec { Label = "Go", Lexer = "cpp", Keywords = "break default func interface select case defer go map struct chan else goto package switch const fallthrough if range type continue for import return var true false nil iota make new len cap append copy close delete panic recover" };
                case "rs": return new LanguageSpec { Label = "Rust", Lexer = "cpp", Keywords = "as async await break const continue crate dyn else enum extern false fn for if impl in let loop match mod move mut pub ref return self Self static struct super trait true type unsafe use where while abstract become box do final macro override priv typeof unsized virtual yield" };
                case "php": return new LanguageSpec { Label = "PHP", Lexer = "phpscript" };
                case "rb": return new LanguageSpec { Label = "Ruby", Lexer = "ruby" };
                case "pl": case "pm": return new LanguageSpec { Label = "Perl", Lexer = "perl" };
                case "lua": return new LanguageSpec { Label = "Lua", Lexer = "lua" };
                case "r": return new LanguageSpec { Label = "R", Lexer = "r" };
                case "sql": return new LanguageSpec { Label = "SQL", Lexer = "sql" };
                case "html": case "htm": case "xhtml": case "vue": case "svelte": return new LanguageSpec { Label = "HTML", Lexer = "html" };
                case "xml": case "svg": case "xaml": case "csproj": case "props": return new LanguageSpec { Label = "XML", Lexer = "xml" };
                case "css": case "scss": case "less": return new LanguageSpec { Label = "CSS", Lexer = "css" };
                case "md": case "markdown": case "mdx": case "mdown": return new LanguageSpec { Label = "Markdown", Lexer = "markdown" };
                case "json": case "jsonc": case "json5": case "ipynb": return new LanguageSpec { Label = "JSON", Lexer = "json" };
                case "bat": case "cmd": return new LanguageSpec { Label = "批处理", Lexer = "batch" };
                case "ps1": case "psm1": case "psd1": return new LanguageSpec { Label = "PowerShell", Lexer = "powershell" };
                case "sh": case "bash": case "zsh": case "fish": return new LanguageSpec { Label = "Shell", Lexer = "bash", Keywords = "if then else elif fi for while until do done case esac function in select time coproc return break continue exit export readonly local declare typeset unset shift source alias" };
                case "vb": case "vbs": return new LanguageSpec { Label = "Visual Basic", Lexer = "vb" };
                case "yaml": case "yml": case "toml": case "ini": case "cfg": case "conf": case "properties": return new LanguageSpec { Label = ext == "yaml" || ext == "yml" ? "YAML" : (ext == "toml" ? "TOML" : "配置"), Lexer = "properties" };
                case "diff": case "patch": return new LanguageSpec { Label = "Diff", Lexer = "null" };
                case "log": return new LanguageSpec { Label = "日志", Lexer = "null" };
                case "tex": return new LanguageSpec { Label = "TeX", Lexer = "null" };
                default: return new LanguageSpec { Label = "文本", Lexer = "null" };
            }
        }
    }
}
