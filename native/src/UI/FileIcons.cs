using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace FileMeow.Native
{
    public enum IconRole { Accent, Blue, Amber, Magenta, Green, Red, Violet, Orange, TextMuted, TextDim }

    public sealed class FileVisualInfo
    {
        public string Icon;
        public IconRole Role;
    }

    /// <summary>
    /// Per-extension icon/colour mapping copied from the original 1.1.2 web UI
    /// (public/js/icons.js).  The native build renders the same SVG masks,
    /// tinted from this mapping, instead of coloured two-letter badges.
    /// </summary>
    public static class FileVisual
    {
        private static readonly Dictionary<string, FileVisualInfo> ExtMap = new Dictionary<string, FileVisualInfo>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, FileVisualInfo> NameMap = new Dictionary<string, FileVisualInfo>(StringComparer.OrdinalIgnoreCase);

        private static FileVisualInfo Make(string icon, IconRole role)
        {
            FileVisualInfo info = new FileVisualInfo();
            info.Icon = icon; info.Role = role;
            return info;
        }

        private static void Put(string exts, string icon, IconRole role, string[] extras)
        {
            foreach (string ext in exts.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                ExtMap[ext] = Make(icon, role);
                if (extras != null) foreach (string extra in extras) NameMap[extra] = ExtMap[ext];
            }
        }

        static FileVisual()
        {
            // Keep this table in lockstep with FILE_KINDS / EXT_MAP / NAME_MAP
            // in public/js/icons.js.
            Put("md markdown mdx mdown mkd", "markdown", IconRole.Blue, null);
            Put("txt text log nfo me", "doc", IconRole.TextMuted, null);
            Put("json jsonc json5 geojson webmanifest ipynbmap", "json", IconRole.Amber, null);
            Put("ipynb", "notebook", IconRole.Orange, null);
            Put("csv tsv", "table", IconRole.Green, null);
            Put("xls xlsx xlsm xlsb ods", "table", IconRole.Green, null);
            Put("doc docx odt rtf", "doc", IconRole.Blue, null);
            Put("ppt pptx odp key", "ppt", IconRole.Orange, null);
            Put("pdf", "pdf", IconRole.Red, null);
            Put("png jpg jpeg gif webp bmp ico avif tif tiff heic icns svg", "image", IconRole.Magenta, null);
            Put("html htm xhtml vue svelte astro", "html", IconRole.Orange, null);
            Put("css scss sass less styl", "css", IconRole.Blue, null);
            Put("js mjs cjs jsx", "js", IconRole.Amber, null);
            Put("ts tsx mts cts", "ts", IconRole.Blue, null);
            Put("py pyw pyi", "py", IconRole.Green, null);
            Put("sh bash zsh fish ps1 psm1 bat cmd", "terminal", IconRole.Green, null);
            Put("sql sqlite sqlite3 db", "db", IconRole.Violet, null);
            Put("zip jar war apk ipa ear gz tar bz2 xz 7z rar tgz", "zip", IconRole.Violet, null);
            Put("mp3 wav ogg flac m4a aac wma opus", "music", IconRole.Violet, null);
            Put("mp4 mkv mov avi webm wmv flv m4v mpg mpeg", "video", IconRole.Magenta, null);
            Put("ttf otf woff woff2 eot", "font", IconRole.TextMuted, null);
            Put("yaml yml toml ini cfg conf env properties editorconfig gitignore gitattributes npmrc", "settings", IconRole.TextMuted, null);
            Put("xml xsl xslt plist rss atom csproj vbproj fsproj props targets manifest", "code", IconRole.Orange, null);
            Put("c h", "code", IconRole.Blue, null);
            Put("cpp cc cxx hpp hh hxx", "code", IconRole.Blue, null);
            Put("cs", "code", IconRole.Violet, null);
            Put("java", "code", IconRole.Orange, null);
            Put("kt kts", "code", IconRole.Violet, null);
            Put("go", "code", IconRole.Accent, null);
            Put("rs", "code", IconRole.Orange, null);
            Put("rb", "code", IconRole.Red, null);
            Put("php", "code", IconRole.Violet, null);
            Put("swift", "code", IconRole.Orange, null);
            Put("dart", "code", IconRole.Blue, null);
            Put("lua", "code", IconRole.Blue, null);
            Put("r", "code", IconRole.Blue, null);
            Put("pl pm", "code", IconRole.Blue, null);
            Put("ex exs", "code", IconRole.Violet, null);
            Put("hs", "code", IconRole.Violet, null);
            Put("scala", "code", IconRole.Red, null);
            Put("graphql gql", "code", IconRole.Magenta, null);
            Put("proto", "code", IconRole.Blue, null);
            Put("dockerfile containerfile", "code", IconRole.Blue, new string[] { "dockerfile", "containerfile" });
            Put("makefile mk", "code", IconRole.TextMuted, new string[] { "makefile" });
            Put("cmake", "code", IconRole.TextMuted, new string[] { "cmakelists.txt" });
            Put("diff patch", "split", IconRole.Green, null);
            Put("lock", "lock", IconRole.TextDim, null);
            Put("exe dll so dylib bin dat o obj class pyc wasm", "binary", IconRole.TextDim, null);

            NameMap[".gitignore"] = Make("settings", IconRole.TextMuted);
            NameMap[".env"] = Make("settings", IconRole.TextMuted);
            NameMap["license"] = Make("book", IconRole.TextMuted);
            NameMap["readme"] = Make("markdown", IconRole.Blue);
            // The generic "code" fallbacks used by the original implementation.
            ExtMap["xml"] = Make("code", IconRole.Orange);
            ExtMap["go"] = Make("code", IconRole.Accent);
        }

        public static FileVisualInfo ForPath(string path)
        {
            string name = "";
            try { name = Path.GetFileName(path ?? "").Trim().ToLowerInvariant(); } catch { }
            int dot = name.LastIndexOf('.');
            string baseName = dot > 0 ? name.Substring(0, dot) : name;
            string ext = dot >= 0 && dot < name.Length - 1 ? name.Substring(dot + 1) : "";
            FileVisualInfo hit;
            if (NameMap.TryGetValue(name, out hit)) return hit;
            if (baseName.Length > 0 && dot >= 0 && NameMap.TryGetValue(baseName, out hit)) return hit;
            if (ext.Length > 0 && ExtMap.TryGetValue(ext, out hit)) return hit;
            // The original falls back to FILE_KINDS.text (doc icon, --txt-2).
            return Make("doc", IconRole.TextMuted);
        }

        public static string IconForPath(string path) { return ForPath(path).Icon; }
        public static Color ColorForPath(string path) { return ColorForRole(ForPath(path).Role); }

        public static Color ColorForRole(IconRole role)
        {
            Palette p = Palette.Current;
            switch (role)
            {
                case IconRole.Blue: return p.Blue;
                case IconRole.Amber: return p.Amber;
                case IconRole.Magenta: return p.Magenta;
                case IconRole.Green: return p.Green;
                case IconRole.Red: return p.Danger;
                case IconRole.Violet: return p.Violet;
                case IconRole.Orange: return p.Orange;
                case IconRole.TextMuted: return p.TextMuted;
                case IconRole.TextDim: return p.TextDim;
                default: return p.Accent;
            }
        }
    }

    /// <summary>Draws cached tinted masks generated from the original SVG icon set.</summary>
    public static class FileIcons
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Bitmap> Masks = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Bitmap> Tinted = new Dictionary<string, Bitmap>();
        private static string iconDir;

        public static bool Available(string name)
        {
            return LoadMask(name) != null;
        }

        private static string IconDir
        {
            get
            {
                if (iconDir != null) return iconDir;
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icons");
                iconDir = dir;
                return dir;
            }
        }

        private static Bitmap LoadMask(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            lock (Gate)
            {
                Bitmap cached;
                if (Masks.TryGetValue(name, out cached)) return cached;
                try
                {
                    string path = Path.Combine(IconDir, name + ".png");
                    if (!File.Exists(path)) { Masks[name] = null; return null; }
                    using (FileStream fs = File.OpenRead(path))
                    using (Bitmap source = new Bitmap(fs))
                    {
                        Bitmap copy = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(copy)) g.DrawImageUnscaled(source, 0, 0);
                        Masks[name] = copy;
                        return copy;
                    }
                }
                catch { Masks[name] = null; return null; }
            }
        }

        private static Bitmap TintedFor(string name, Color color)
        {
            string key = name.ToLowerInvariant() + ":" + color.ToArgb().ToString();
            lock (Gate)
            {
                Bitmap cached;
                if (Tinted.TryGetValue(key, out cached)) return cached;
                Bitmap mask = LoadMask(name);
                if (mask == null) return null;
                Bitmap result = new Bitmap(mask.Width, mask.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(result))
                using (ImageAttributes attrs = new ImageAttributes())
                {
                    ColorMatrix cm = new ColorMatrix();
                    cm.Matrix00 = color.R / 255f;
                    cm.Matrix11 = color.G / 255f;
                    cm.Matrix22 = color.B / 255f;
                    cm.Matrix33 = 1f;
                    cm.Matrix44 = 1f;
                    attrs.SetColorMatrix(cm);
                    g.DrawImage(mask, new Rectangle(0, 0, mask.Width, mask.Height), 0, 0, mask.Width, mask.Height, GraphicsUnit.Pixel, attrs);
                }
                Tinted[key] = result;
                return result;
            }
        }

        public static void Draw(Graphics g, string name, Color color, Rectangle rect)
        {
            if (g == null || string.IsNullOrEmpty(name) || rect.Width <= 0 || rect.Height <= 0) return;
            Bitmap bmp = TintedFor(name, color);
            if (bmp == null) return;
            GraphicsState state = g.Save();
            try
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.DrawImage(bmp, rect);
            }
            finally { g.Restore(state); }
        }
    }
}
