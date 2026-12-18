using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FileMeow.Native
{
    public sealed class MenuEntry
    {
        public string Label;
        public string Key;
        public bool Checked;
        public bool Enabled = true;
        public MenuEntry(string label, string key) { Label = label; Key = key; }
        public MenuEntry(string label, string key, bool check) { Label = label; Key = key; Checked = check; }
    }

    internal static class UiMenu
    {
        public static void Show(Control owner, Point screenPoint, IEnumerable<MenuEntry> entries, Action<string> picked)
        {
            Palette p = Palette.Current;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = p.BgElev; menu.ForeColor = p.Text;
            menu.ShowImageMargin = false; menu.ShowCheckMargin = true;
            menu.Padding = new Padding(4, 4, 4, 4);
            menu.Renderer = new NativeToolStripRenderer(p);
            menu.Font = UiFonts.Body;
            foreach (MenuEntry e in entries)
            {
                MenuEntry item = e;
                ToolStripMenuItem mi = new ToolStripMenuItem((item.Checked ? "✓  " : "   ") + item.Label);
                mi.ForeColor = item.Enabled ? p.Text : p.TextDim;
                mi.BackColor = p.BgElev;
                mi.Enabled = item.Enabled;
                mi.AutoSize = true;
                mi.Padding = new Padding(2, 4, 8, 4);
                mi.Click += delegate { menu.Close(); if (picked != null) picked(item.Key); };
                menu.Items.Add(mi);
            }
            menu.Closed += delegate { try { menu.Dispose(); } catch { } };
            menu.Show(screenPoint);
            menu.Focus();
        }

        public static void ShowChoices(Control owner, Point screenPoint, string[] labels, string[] values, string currentValue, Action<string> picked)
        {
            List<MenuEntry> entries = new List<MenuEntry>();
            for (int i = 0; i < labels.Length; i++) entries.Add(new MenuEntry(labels[i], values[i], values[i] == currentValue));
            Show(owner, screenPoint, entries, picked);
        }
    }
}
