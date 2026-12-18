using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace FileMeow.Core
{
    public enum MdBlockType { Paragraph, Heading, Code, Quote, List, Table, Rule }

    public sealed class MdBlock
    {
        public MdBlockType Type;
        public int Level;
        public string Text = "";
        public List<string> Lines = new List<string>();
        public List<List<string>> Rows = new List<List<string>>();
        public bool Ordered;
        public int ListStart = 1;
        public bool HasTask;
    }

    public sealed class OutlineItem
    {
        public string Text;
        public int Level;
        public int Line;
        public OutlineItem() { }
        public OutlineItem(string text, int level, int line) { Text = text; Level = level; Line = line; }
    }

    /// <summary>A focused GFM reader implemented without HTML or a browser engine.</summary>
    public static class MarkdownParser
    {
        private static readonly Regex HeadingRx = new Regex(@"^(#{1,6})[ \t]+(.*?)(?:[ \t]+#+[ \t]*)?$", RegexOptions.Compiled);
        private static readonly Regex RuleRx = new Regex(@"^[ ]{0,3}((\*[ ]*){3,}|(-[ ]*){3,}|(_[ ]*){3,})$", RegexOptions.Compiled);
        private static readonly Regex ListRx = new Regex(@"^([ \t]*)([-*+]|\d+[.)])[ \t]+(.*)$", RegexOptions.Compiled);
        private static readonly Regex TableSepRx = new Regex(@"^[ ]*\|?[ ]*:?-{3,}:?[ ]*(\|[ ]*:?-{3,}:?[ ]*)+\|?[ ]*$", RegexOptions.Compiled);
        private static readonly Regex FenceRx = new Regex(@"^[ ]{0,3}(```+|~~~+)(.*)$", RegexOptions.Compiled);

        public static List<MdBlock> Parse(string text)
        {
            List<MdBlock> blocks = new List<MdBlock>();
            if (string.IsNullOrEmpty(text)) return blocks;
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');
            int i = 0;
            while (i < lines.Length)
            {
                string line = lines[i];
                if (line.Trim().Length == 0) { i++; continue; }

                Match fence = FenceRx.Match(line);
                if (fence.Success)
                {
                    string marker = fence.Groups[1].Value;
                    MdBlock b = new MdBlock(); b.Type = MdBlockType.Code; b.Text = fence.Groups[2].Value.Trim();
                    i++;
                    while (i < lines.Length)
                    {
                        string inside = lines[i];
                        string trimmed = inside.Trim();
                        if (trimmed.StartsWith(marker.Substring(0, Math.Min(3, marker.Length))) && trimmed.Trim(marker[0]).Length == 0) { i++; break; }
                        b.Lines.Add(inside);
                        i++;
                    }
                    blocks.Add(b);
                    continue;
                }

                Match heading = HeadingRx.Match(line);
                if (heading.Success)
                {
                    MdBlock b = new MdBlock(); b.Type = MdBlockType.Heading; b.Level = heading.Groups[1].Value.Length;
                    b.Text = heading.Groups[2].Value.Trim();
                    blocks.Add(b); i++; continue;
                }
                if (RuleRx.IsMatch(line.Trim()))
                {
                    MdBlock b = new MdBlock(); b.Type = MdBlockType.Rule; blocks.Add(b); i++; continue;
                }

                // GFM table: header row followed by a separator row.
                if (line.Contains("|") && i + 1 < lines.Length && TableSepRx.IsMatch(lines[i + 1]))
                {
                    MdBlock b = new MdBlock(); b.Type = MdBlockType.Table;
                    b.Rows.Add(SplitTableRow(line));
                    i += 2;
                    while (i < lines.Length && lines[i].Trim().Length > 0 && lines[i].Contains("|"))
                    {
                        b.Rows.Add(SplitTableRow(lines[i])); i++;
                    }
                    blocks.Add(b); continue;
                }

                if (line.TrimStart().StartsWith(">"))
                {
                    MdBlock b = new MdBlock(); b.Type = MdBlockType.Quote;
                    while (i < lines.Length && lines[i].TrimStart().StartsWith(">"))
                    {
                        string q = lines[i].TrimStart(); q = q.Substring(1); if (q.StartsWith(" ")) q = q.Substring(1);
                        b.Lines.Add(q); i++;
                    }
                    blocks.Add(b); continue;
                }

                Match list = ListRx.Match(line);
                if (list.Success && list.Groups[1].Value.Replace("\t", "    ").Length < 8)
                {
                    MdBlock b = new MdBlock(); b.Type = MdBlockType.List;
                    b.Ordered = char.IsDigit(list.Groups[2].Value[0]);
                    if (b.Ordered) int.TryParse(list.Groups[2].Value.TrimEnd('.', ')'), out b.ListStart);
                    while (i < lines.Length)
                    {
                        Match m = ListRx.Match(lines[i]);
                        if (!m.Success || m.Groups[1].Value.Replace("\t", "    ").Length >= 8) break;
                        string item = m.Groups[3].Value;
                        if (item.StartsWith("[ ] ") || item.StartsWith("[x] ") || item.StartsWith("[X] ")) b.HasTask = true;
                        b.Lines.Add(item); i++;
                        // Continuation lines (indented, not a new list marker).
                        while (i < lines.Length && lines[i].Trim().Length > 0 && !ListRx.IsMatch(lines[i]) && (lines[i].StartsWith("  ") || lines[i].StartsWith("\t")))
                        {
                            b.Lines[b.Lines.Count - 1] += " " + lines[i].Trim(); i++;
                        }
                    }
                    blocks.Add(b); continue;
                }

                // Paragraph: gather until blank or a line that starts another block.
                {
                    MdBlock b = new MdBlock(); b.Type = MdBlockType.Paragraph;
                    while (i < lines.Length && lines[i].Trim().Length > 0)
                    {
                        if (b.Lines.Count > 0 && (HeadingRx.IsMatch(lines[i]) || FenceRx.IsMatch(lines[i]) || lines[i].TrimStart().StartsWith(">") || IsListLine(lines[i]) || RuleRx.IsMatch(lines[i].Trim()))) break;
                        if (b.Lines.Count > 0 && lines[i].Contains("|") && i + 1 < lines.Length && TableSepRx.IsMatch(lines[i + 1])) break;
                        b.Lines.Add(lines[i].Trim()); i++;
                    }
                    b.Text = string.Join("\n", b.Lines.ToArray());
                    blocks.Add(b);
                }
            }
            return blocks;
        }

        private static bool IsListLine(string line)
        {
            Match m = ListRx.Match(line);
            return m.Success && m.Groups[1].Value.Replace("\t", "    ").Length < 8;
        }

        private static List<string> SplitTableRow(string line)
        {
            string s = line.Trim();
            if (s.StartsWith("|")) s = s.Substring(1);
            if (s.EndsWith("|")) s = s.Substring(0, s.Length - 1);
            List<string> cells = new List<string>();
            System.Text.StringBuilder cur = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length && s[i + 1] == '|') { cur.Append('|'); i++; continue; }
                if (s[i] == '|') { cells.Add(cur.ToString().Trim()); cur.Length = 0; }
                else cur.Append(s[i]);
            }
            cells.Add(cur.ToString().Trim());
            return cells;
        }

        /// <summary>Headings and their 1-based source line numbers, used by the Outline sidebar.</summary>
        public static List<OutlineItem> Outline(string text)
        {
            List<OutlineItem> list = new List<OutlineItem>();
            if (string.IsNullOrEmpty(text)) return list;
            bool fenced = false; string fence = null;
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                Match f = FenceRx.Match(lines[i]);
                if (f.Success)
                {
                    string m = f.Groups[1].Value;
                    if (!fenced) { fenced = true; fence = m.Substring(0, 3); }
                    else if (m.StartsWith(fence)) fenced = false;
                    continue;
                }
                if (fenced) continue;
                Match h = HeadingRx.Match(lines[i]);
                if (h.Success)
                {
                    string plain = StripInline(h.Groups[2].Value.Trim());
                    list.Add(new OutlineItem(plain, h.Groups[1].Value.Length, i + 1));
                }
            }
            return list;
        }

        /// <summary>Remove common inline markers for plain-text uses such as outlines and slide titles.</summary>
        public static string StripInline(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = Regex.Replace(text, @"!\[([^\]]*)\]\([^)]*\)", "$1");
            s = Regex.Replace(s, @"\[([^\]]+)\]\([^)]*\)", "$1");
            s = Regex.Replace(s, @"(`+)(.*?)\1", "$2");
            s = Regex.Replace(s, @"(\*\*|__|\*|_|~~)(.+?)\1", "$2");
            s = Regex.Replace(s, @"\\([\\`*{}\[\]()#+\-.!_>])", "$1");
            return s.Trim();
        }
    }
}
