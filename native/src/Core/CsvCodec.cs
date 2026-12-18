using System;
using System.Collections.Generic;
using System.Text;

namespace FileMeow.Core
{
    public static class CsvCodec
    {
        public static char DetectDelimiter(string text, string extension)
        {
            if (string.Equals(extension, "tsv", StringComparison.OrdinalIgnoreCase)) return '\t';
            int commas = 0, tabs = 0, semis = 0;
            string[] lines = (text ?? "").Split(new char[] { '\n' }, 12);
            for (int i = 0; i < Math.Min(lines.Length, 10); i++)
            {
                string line = lines[i];
                if (line.Trim().Length == 0) continue;
                bool quoted = false;
                foreach (char c in line)
                {
                    if (c == '"') quoted = !quoted;
                    else if (!quoted)
                    {
                        if (c == ',') commas++; else if (c == '\t') tabs++; else if (c == ';') semis++;
                    }
                }
            }
            if (tabs > commas && tabs >= semis) return '\t';
            if (semis > commas && semis > tabs) return ';';
            return ',';
        }

        /// <summary>RFC 4180-style reader. Handles quoted cells, embedded newlines and doubled quotes.</summary>
        public static List<List<string>> Parse(string text, char delimiter)
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> row = new List<string>();
            StringBuilder cell = new StringBuilder();
            bool inQuotes = false;
            bool any = false;
            string s = text ?? "";
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < s.Length && s[i + 1] == '"') { cell.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else cell.Append(c);
                    any = true;
                }
                else if (c == '"' && cell.Length == 0) { inQuotes = true; any = true; }
                else if (c == delimiter) { row.Add(cell.ToString()); cell.Length = 0; any = true; }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < s.Length && s[i + 1] == '\n') i++;
                    if (any || cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); cell.Length = 0; rows.Add(row); row = new List<string>(); any = false; }
                }
                else { cell.Append(c); any = true; }
            }
            if (any || cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }

        public static string Format(List<List<string>> rows, char delimiter)
        {
            StringBuilder sb = new StringBuilder();
            for (int r = 0; r < rows.Count; r++)
            {
                List<string> row = rows[r];
                for (int c = 0; c < row.Count; c++)
                {
                    if (c > 0) sb.Append(delimiter);
                    string cell = row[c] ?? "";
                    bool quote = false;
                    foreach (char ch in cell) if (ch == delimiter || ch == '"' || ch == '\r' || ch == '\n') { quote = true; break; }
                    if (quote) sb.Append('"').Append(cell.Replace("\"", "\"\"")).Append('"');
                    else sb.Append(cell);
                }
                if (r < rows.Count - 1) sb.Append("\r\n");
            }
            return sb.ToString();
        }
    }
}
