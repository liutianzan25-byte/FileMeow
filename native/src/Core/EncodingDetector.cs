using System;
using System.IO;
using System.Text;

namespace FileMeow.Core
{
    public sealed class TextEncodingInfo
    {
        public string Name;
        public Encoding Encoding;
        public byte[] Preamble;
        public bool IsUtf8;

        public int PreambleLength { get { return Preamble == null ? 0 : Preamble.Length; } }
    }

    public static class EncodingDetector
    {
        public static TextEncodingInfo Detect(byte[] data)
        {
            if (data == null) data = new byte[0];
            if (data.Length >= 4 && data[0] == 0xFF && data[1] == 0xFE && data[2] == 0 && data[3] == 0)
                return Info("UTF-32 LE BOM", new UTF32Encoding(false, false, true), new byte[] { 0xFF, 0xFE, 0, 0 }, false);
            if (data.Length >= 4 && data[0] == 0 && data[1] == 0 && data[2] == 0xFE && data[3] == 0xFF)
                return Info("UTF-32 BE BOM", new UTF32Encoding(true, false, true), new byte[] { 0, 0, 0xFE, 0xFF }, false);
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
                return Info("UTF-8 BOM", new UTF8Encoding(false, true), new byte[] { 0xEF, 0xBB, 0xBF }, true);
            if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
                return Info("UTF-16 LE", new UnicodeEncoding(false, false, true), new byte[] { 0xFF, 0xFE }, false);
            if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
                return Info("UTF-16 BE", new UnicodeEncoding(true, false, true), new byte[] { 0xFE, 0xFF }, false);
            // Validate UTF-8 without BOM; fall back to GB18030 for Chinese legacy text.
            try
            {
                UTF8Encoding strict = new UTF8Encoding(false, true);
                if (data.Length == 0) return Info("UTF-8", strict, new byte[0], true);
                strict.GetString(data, 0, data.Length);
                return Info("UTF-8", new UTF8Encoding(false, false), new byte[0], true);
            }
            catch { }
            try { return Info("GB18030", Encoding.GetEncoding(54936), new byte[0], false); }
            catch { }
            return Info("ANSI", Encoding.Default, new byte[0], false);
        }

        private static TextEncodingInfo Info(string name, Encoding enc, byte[] preamble, bool utf8)
        {
            TextEncodingInfo i = new TextEncodingInfo();
            i.Name = name; i.Encoding = enc; i.Preamble = preamble; i.IsUtf8 = utf8;
            return i;
        }

        public static string Decode(byte[] data, TextEncodingInfo info)
        {
            int skip = info.PreambleLength;
            if (skip > data.Length) skip = 0;
            return info.Encoding.GetString(data, skip, data.Length - skip);
        }

        public static byte[] Encode(string text, TextEncodingInfo info)
        {
            byte[] body = info.Encoding.GetBytes(text ?? string.Empty);
            if (info.PreambleLength == 0) return body;
            byte[] result = new byte[info.PreambleLength + body.Length];
            Buffer.BlockCopy(info.Preamble, 0, result, 0, info.PreambleLength);
            Buffer.BlockCopy(body, 0, result, info.PreambleLength, body.Length);
            return result;
        }

        public static string DetectNewline(string text)
        {
            int crlf = 0, lf = 0, cr = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\r') { if (i + 1 < text.Length && text[i + 1] == '\n') { crlf++; i++; } else cr++; }
                else if (text[i] == '\n') lf++;
            }
            if (crlf >= lf && crlf >= cr) return "\r\n";
            if (cr > lf) return "\r";
            return "\n";
        }
    }

    public sealed class TextLoadResult
    {
        public string Text;
        public TextEncodingInfo Encoding;
        public bool Truncated;
        public long ByteLength;
        public DateTime LastWriteUtc;
    }

    public static class TextFile
    {
        public static TextLoadResult Load(string path)
        {
            byte[] all;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long len = fs.Length;
                int take = (int)Math.Min(len, AppInfo.MaxTextBytes);
                all = new byte[take];
                int offset = 0;
                while (offset < take)
                {
                    int n = fs.Read(all, offset, take - offset);
                    if (n <= 0) break;
                    offset += n;
                }
                if (offset != take) Array.Resize(ref all, offset);
            }
            TextLoadResult r = new TextLoadResult();
            r.ByteLength = new System.IO.FileInfo(path).Length;
            r.LastWriteUtc = System.IO.File.GetLastWriteTimeUtc(path);
            r.Truncated = r.ByteLength > AppInfo.MaxTextBytes;
            r.Encoding = EncodingDetector.Detect(all);
            r.Text = EncodingDetector.Decode(all, r.Encoding);
            if (r.Truncated)
            {
                // Do not leave half a UTF-8 sequence at the cut; decoder already
                // replaces invalid bytes with U+FFFD. Drop that trailing marker.
                if (r.Text.EndsWith("\uFFFD")) r.Text = r.Text.Substring(0, r.Text.Length - 1);
            }
            return r;
        }

        public static void Save(string path, string text, TextEncodingInfo encoding)
        {
            byte[] bytes = EncodingDetector.Encode(text, encoding);
            AppStore.WriteAtomic(path, bytes);
        }
    }
}
