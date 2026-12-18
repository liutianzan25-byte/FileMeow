using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace FileMeow.Core
{
    public sealed class ArchiveEntryInfo
    {
        public string Name;
        public long Size;
        public long CompressedSize;
        public bool IsDirectory;
        public int Index;
    }

    public sealed class ArchiveListing
    {
        public List<ArchiveEntryInfo> Entries = new List<ArchiveEntryInfo>();
        public long TotalSize;
        public bool Truncated;
        public string KindLabel = "ZIP";
    }

    public static class ArchiveFormats
    {
        private static Encoding LegacyZipEncoding()
        {
            try { return Encoding.GetEncoding(936); } catch { return Encoding.UTF8; }
        }

        public static ArchiveListing ReadListing(string path)
        {
            string ext = FileClassifier.ExtOf(path);
            if (ext == "tar" || ext == "tgz" || ext == "gz") return ReadTarLike(path, ext);
            return ReadZip(path);
        }

        private static ArchiveListing ReadZip(string path)
        {
            ArchiveListing list = new ArchiveListing(); list.KindLabel = "ZIP";
            using (FileStream fs = OpenRead(path))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read, false, LegacyZipEncoding()))
            {
                int index = 0;
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    if (list.Entries.Count >= 5000) { list.Truncated = true; break; }
                    ArchiveEntryInfo info = new ArchiveEntryInfo();
                    info.Index = index++;
                    info.Name = e.FullName.Replace('\\', '/');
                    info.Size = e.Length;
                    info.CompressedSize = e.CompressedLength;
                    info.IsDirectory = info.Name.EndsWith("/") || (e.Length == 0 && string.IsNullOrEmpty(Path.GetFileName(info.Name)) && info.Name.Length > 0);
                    list.Entries.Add(info);
                    if (!info.IsDirectory) list.TotalSize += info.Size;
                }
            }
            return list;
        }

        private static ArchiveListing ReadTarLike(string path, string ext)
        {
            ArchiveListing list = new ArchiveListing();
            if (ext == "gz")
            {
                list.KindLabel = "GZIP";
                ArchiveEntryInfo info = new ArchiveEntryInfo();
                info.Name = Path.GetFileName(path);
                if (info.Name.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)) info.Name = info.Name.Substring(0, info.Name.Length - 3);
                info.Index = 0;
                try { using (FileStream fs = OpenRead(path)) using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress)) { byte[] buf = new byte[65536]; int n; while ((n = gz.Read(buf, 0, buf.Length)) > 0) info.Size += n; } } catch { }
                list.Entries.Add(info); list.TotalSize = info.Size;
                return list;
            }
            list.KindLabel = ext == "tgz" ? "TAR.GZ" : "TAR";
            using (FileStream fs = OpenRead(path))
            {
                Stream stream = fs;
                if (ext == "tgz") stream = new GZipStream(fs, CompressionMode.Decompress);
                try { ReadTarHeaders(stream, list); }
                finally { if (stream != fs) stream.Dispose(); }
            }
            return list;
        }

        private static FileStream OpenRead(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }

        private static void ReadTarHeaders(Stream stream, ArchiveListing list)
        {
            byte[] h = new byte[512];
            int index = 0;
            while (list.Entries.Count < 5000)
            {
                int got = ReadFully(stream, h, 512);
                if (got < 512) break;
                bool allZero = true; for (int i = 0; i < 512; i++) if (h[i] != 0) { allZero = false; break; }
                if (allZero) break;
                string name = CString(h, 0, 100);
                string prefix = CString(h, 345, 155);
                if (prefix.Length > 0) name = prefix + "/" + name;
                long size = ParseOctal(h, 124, 12);
                char type = (char)h[156];
                ArchiveEntryInfo info = new ArchiveEntryInfo();
                info.Name = name.Replace('\\', '/'); info.Size = size; info.Index = index++;
                info.IsDirectory = type == '5' || name.EndsWith("/");
                list.Entries.Add(info);
                if (!info.IsDirectory) list.TotalSize += size;
                long skip = ((size + 511) / 512) * 512;
                if (stream.CanSeek) stream.Seek(skip, SeekOrigin.Current);
                else { long left = skip; byte[] buf = new byte[8192]; while (left > 0) { int n = stream.Read(buf, 0, (int)Math.Min(buf.Length, left)); if (n <= 0) break; left -= n; } }
            }
        }

        private static int ReadFully(Stream s, byte[] buffer, int count)
        {
            int off = 0; while (off < count) { int n = s.Read(buffer, off, count - off); if (n <= 0) break; off += n; } return off;
        }

        private static string CString(byte[] b, int offset, int length)
        {
            int end = offset; int max = Math.Min(b.Length, offset + length);
            while (end < max && b[end] != 0) end++;
            return Encoding.UTF8.GetString(b, offset, end - offset);
        }

        private static long ParseOctal(byte[] b, int offset, int length)
        {
            int end = offset; int max = Math.Min(b.Length, offset + length);
            while (end < max && (b[end] == 0 || b[end] == (byte)' ')) end++;
            long value = 0;
            while (end < max && b[end] >= '0' && b[end] <= '7') { value = value * 8 + (b[end] - '0'); end++; }
            return value;
        }

        public static byte[] ReadEntryBytes(string path, ArchiveEntryInfo entry, int maxBytes, out bool truncated)
        {
            truncated = false;
            string ext = FileClassifier.ExtOf(path);
            if (ext == "tar" || ext == "tgz" || ext == "gz") return ReadTarLikeEntry(path, ext, entry, maxBytes, out truncated);
            using (FileStream fs = OpenRead(path))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read, false, LegacyZipEncoding()))
            {
                ZipArchiveEntry target = null; int idx = 0;
                foreach (ZipArchiveEntry e in zip.Entries) { if (idx == entry.Index) { target = e; break; } idx++; }
                if (target == null) return new byte[0];
                using (Stream s = target.Open())
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[65536]; int total = 0;
                    while (total <= maxBytes)
                    {
                        int n = s.Read(buf, 0, Math.Min(buf.Length, maxBytes + 1 - total));
                        if (n <= 0) break;
                        ms.Write(buf, 0, n); total += n;
                    }
                    if (ms.Length > maxBytes) { truncated = true; ms.SetLength(maxBytes); }
                    return ms.ToArray();
                }
            }
        }

        private static byte[] ReadTarLikeEntry(string path, string ext, ArchiveEntryInfo entry, int maxBytes, out bool truncated)
        {
            truncated = false;
            using (FileStream fs = OpenRead(path))
            {
                if (ext == "gz")
                {
                    using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
                    using (MemoryStream ms = new MemoryStream())
                    {
                        byte[] buf = new byte[65536]; int total = 0;
                        while (total <= maxBytes) { int n = gz.Read(buf, 0, Math.Min(buf.Length, maxBytes + 1 - total)); if (n <= 0) break; ms.Write(buf, 0, n); total += n; }
                        if (ms.Length > maxBytes) { truncated = true; ms.SetLength(maxBytes); }
                        return ms.ToArray();
                    }
                }
                Stream stream = fs;
                if (ext == "tgz") stream = new GZipStream(fs, CompressionMode.Decompress);
                try
                {
                    byte[] h = new byte[512]; int index = 0;
                    while (true)
                    {
                        int got = ReadFully(stream, h, 512);
                        if (got < 512) return new byte[0];
                        bool zero = true; for (int i = 0; i < 512; i++) if (h[i] != 0) { zero = false; break; }
                        if (zero) return new byte[0];
                        string name = CString(h, 0, 100);
                        string prefix = CString(h, 345, 155);
                        if (prefix.Length > 0) name = prefix + "/" + name;
                        long size = ParseOctal(h, 124, 12);
                        long padded = ((size + 511) / 512) * 512;
                        if (index == entry.Index)
                        {
                            int take = (int)Math.Min(size, maxBytes);
                            byte[] result = new byte[take]; int off = 0;
                            while (off < take) { int n = stream.Read(result, off, take - off); if (n <= 0) break; off += n; }
                            if (off != take) Array.Resize(ref result, off);
                            truncated = size > maxBytes;
                            return result;
                        }
                        index++;
                        if (stream.CanSeek) stream.Seek(padded, SeekOrigin.Current);
                        else { long left = padded; byte[] buf = new byte[8192]; while (left > 0) { int n = stream.Read(buf, 0, (int)Math.Min(buf.Length, left)); if (n <= 0) break; left -= n; } }
                    }
                }
                finally { if (stream != fs) stream.Dispose(); }
            }
        }
    }
}
