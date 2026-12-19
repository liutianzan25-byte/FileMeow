using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    public sealed partial class MainForm
    {
        private string searchQuery = "";
        private List<CanvasRow> searchRows = new List<CanvasRow>();
        private string searchInfo = "";
        private CancellationTokenSource searchCts;

        private sealed class SearchHit { public string Path; public int Line; }

        [DllImport("psapi.dll")] private static extern bool EmptyWorkingSet(IntPtr hProcess);

        private void OnTopBarCommand(string cmd)
        {
            if (cmd == "search") OpenPalette("open");
            else if (cmd == "theme") ToggleTheme();
            else if (cmd == "new") OnNewRequested();
            else if (cmd == "shortcuts") ShowShortcutsDialog();
            else if (cmd == "settings") ShowSidebar(SidebarMode.Settings);
            else if (cmd == "min") { WindowState = FormWindowState.Minimized; }
            else if (cmd == "max") ToggleMaximize();
            else if (cmd == "close") Close();
        }

        private void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            else { MaximizedBounds = Screen.FromControl(this).WorkingArea; WindowState = FormWindowState.Maximized; }
            if (topBar != null) topBar.Invalidate();
        }

        private void ShowShortcutsDialog()
        {
            using (KeyboardShortcutsDialog dlg = new KeyboardShortcutsDialog())
            {
                try { dlg.ShowDialog(this); }
                catch { }
            }
            if (active != null && active.View != null) { try { active.View.FocusContent(); } catch { } }
        }

        private void OnRailSelected(SidebarMode mode) { ToggleSidebar(mode); }

        private void ToggleSidebar(SidebarMode mode)
        {
            if (sidebarVisible && sidebarMode == mode) sidebarVisible = false;
            else { sidebarVisible = true; sidebarMode = mode; }
            UpdateMemory();
            if (sidebarVisible) RefreshSidebar();
            rail.ActiveMode = sidebarMode; rail.SidebarVisible = sidebarVisible; rail.Invalidate();
            LayoutChildren();
            if (sidebarVisible && sidebarMode == SidebarMode.Search) BeginInvoke((Action)(delegate { sidebar.FocusSearch(); }));
        }

        private void ShowSidebar(SidebarMode mode)
        {
            sidebarVisible = true; sidebarMode = mode; UpdateMemory();
            RefreshSidebar();
            rail.ActiveMode = sidebarMode; rail.SidebarVisible = true; rail.Invalidate();
            LayoutChildren();
            if (mode == SidebarMode.Search) BeginInvoke((Action)(delegate { sidebar.FocusSearch(); }));
        }

        private void RefreshSidebar()
        {
            if (!sidebarVisible || sidebar == null) return;
            List<CanvasRow> rows;
            switch (sidebarMode)
            {
                case SidebarMode.Explorer:
                {
                    bool truncated;
                    rows = BuildExplorerRows(out truncated);
                    string sub = string.IsNullOrEmpty(workspaceRoot) ? "未选择工作区" : Path.GetFileName(Path.GetFullPath(workspaceRoot).TrimEnd('\\', '/'));
                    sidebar.SetMode(SidebarMode.Explorer, "资源管理器", sub, new string[] { "folder", "refresh" });
                    sidebar.SetRows(rows, "还没有工作区。\n点击右上角文件夹图标，或按 Ctrl+O 打开文件后自动定位所在文件夹。");
                    break;
                }
                case SidebarMode.Search:
                {
                    sidebar.SetMode(SidebarMode.Search, "搜索", searchQuery.Length == 0 ? "当前工作区的全文搜索" : searchInfo, null);
                    sidebar.SetSearchText(searchQuery);
                    string hint = searchQuery.Length == 0 ? "输入关键词后按 Enter，搜索当前工作区中的文本。\n最多返回 200 条匹配。" : (searchRows.Count == 0 && searchInfo.StartsWith("没有") ? searchInfo : "按 Enter 更新搜索…");
                    sidebar.SetRows(new List<CanvasRow>(searchRows), hint);
                    break;
                }
                case SidebarMode.Recent:
                {
                    rows = BuildRecentRows();
                    int days = RangeSpec.Normalize(Store.Settings.RecentDays, 3);
                    sidebar.SetMode(SidebarMode.Recent, "最近打开", days <= 0 ? "已关闭记录" : RangeSpec.RecentHint(days), days <= 0 ? null : new string[] { "clear" });
                    sidebar.SetRows(rows, days <= 0 ? "历史记录已关闭。\n在 设置 → 历史记录查看范围 中开启。" : "还没有最近打开的文件。\n按 Ctrl+O 打开第一个文件吧。");
                    break;
                }
                case SidebarMode.Favorites:
                {
                    rows = BuildFavoriteRows();
                    sidebar.SetMode(SidebarMode.Favorites, "收藏夹", Store.Bookmarks.Count + " 个文件", null);
                    sidebar.SetRows(rows, "还没有收藏文件。\n按 Ctrl+Shift+P，搜索「收藏」即可添加当前文件。");
                    break;
                }
                case SidebarMode.Outline:
                {
                    rows = BuildOutlineRows();
                    sidebar.SetMode(SidebarMode.Outline, "大纲", active == null ? "未打开文件" : active.DisplayTitle, new string[] { "refresh" });
                    sidebar.SetRows(rows, active == null || active.View == null ? "打开一个 Markdown 文件后，这里会显示标题大纲。" : "当前文件没有可显示的标题大纲。");
                    break;
                }
                case SidebarMode.Settings:
                default:
                {
                    sidebar.HostingSettings = Store.Settings.Clone();
                    sidebar.SetMode(SidebarMode.Settings, "设置", "更改即时生效并自动保存", null);
                    sidebar.SetSettings(Store.Settings, memoryText);
                    break;
                }
            }
        }

        private void OnSidebarHeaderAction(string key)
        {
            if (key == "folder") ChooseWorkspaceFolder();
            else if (key == "refresh") RefreshSidebar();
            else if (key == "clear" && sidebarMode == SidebarMode.Recent) { Store.ClearRecents(); RefreshChrome(); RefreshSidebar(); ShowStatusNote("已清空最近打开记录"); }
        }

        private void OnSidebarSearchRequested(string query) { StartSearch(query); }

        private void OnSidebarRowClicked(CanvasRow row, MouseEventArgs e)
        {
            if (row == null) return;
            if (sidebarMode == SidebarMode.Explorer)
            {
                string path = row.Data as string; if (path == null) return;
                if (row.IsFolder) { if (expandedDirs.Contains(path)) expandedDirs.Remove(path); else expandedDirs.Add(path); RefreshSidebar(); }
                else OpenFiles(new string[] { path }, true);
            }
            else if (sidebarMode == SidebarMode.Recent || sidebarMode == SidebarMode.Favorites)
            {
                RecentEntry entry = row.Data as RecentEntry; if (entry == null) return;
                if (!File.Exists(entry.Path))
                {
                    ShowStatusNote("文件已不存在，记录已移除");
                    if (sidebarMode == SidebarMode.Recent) Store.RemoveRecent(entry.Path); else Store.RemoveBookmark(entry.Path);
                    RefreshChrome(); RefreshSidebar(); return;
                }
                OpenFiles(new string[] { entry.Path }, true);
            }
            else if (sidebarMode == SidebarMode.Outline)
            {
                int line = row.Data is int ? (int)row.Data : 0;
                if (active != null && active.View != null) active.View.GoToLine(line);
            }
            else if (sidebarMode == SidebarMode.Search)
            {
                SearchHit hit = row.Data as SearchHit; if (hit == null) return;
                if (!File.Exists(hit.Path)) { ShowStatusNote("文件已不存在"); return; }
                OpenFiles(new string[] { hit.Path }, true);
                TextDocumentView tv = active == null ? null : active.View as TextDocumentView;
                if (tv != null) { if (active.Kind == FileKind.Markdown && tv.ActiveMode == "preview") tv.SetMode("split"); tv.GoToLine(hit.Line); BuildBarButtons(); }
            }
        }

        private void OnSidebarRowRightClicked(CanvasRow row, MouseEventArgs e)
        {
            if (row == null) return;
            Point screen = sidebar.List.PointToScreen(e.Location);
            List<MenuEntry> entries = new List<MenuEntry>();
            RecentEntry entry = row.Data as RecentEntry;
            if (sidebarMode == SidebarMode.Recent || sidebarMode == SidebarMode.Favorites)
            {
                if (entry == null) return;
                entries.Add(new MenuEntry("打开", "open"));
                entries.Add(new MenuEntry(sidebarMode == SidebarMode.Recent ? "从最近记录移除" : "取消收藏", "remove"));
                entries.Add(new MenuEntry("在资源管理器中显示", "reveal"));
                UiMenu.Show(this, screen, entries, delegate(string key)
                {
                    if (key == "open") OpenFiles(new string[] { entry.Path }, true);
                    else if (key == "remove") { if (sidebarMode == SidebarMode.Recent) Store.RemoveRecent(entry.Path); else Store.RemoveBookmark(entry.Path); RefreshChrome(); RefreshSidebar(); }
                    else if (key == "reveal") NativeMethods.Reveal(entry.Path);
                });
            }
            else if (sidebarMode == SidebarMode.Explorer)
            {
                string path = row.Data as string; if (path == null) return;
                bool exists = row.IsFolder ? Directory.Exists(path) : File.Exists(path);
                if (!exists) return;
                entries.Add(new MenuEntry(row.IsFolder ? "设为工作区根目录" : "打开", "open"));
                entries.Add(new MenuEntry("在资源管理器中显示", "reveal"));
                entries.Add(new MenuEntry("复制完整路径", "copy"));
                UiMenu.Show(this, screen, entries, delegate(string key)
                {
                    if (key == "open") { if (row.IsFolder) SetWorkspaceRoot(path); else OpenFiles(new string[] { path }, true); }
                    else if (key == "reveal") NativeMethods.Reveal(path);
                    else if (key == "copy") { if (ClipboardUtil.TrySetText(path)) ShowStatusNote("已复制完整路径"); }
                });
            }
            else if (sidebarMode == SidebarMode.Search)
            {
                SearchHit hit = row.Data as SearchHit; if (hit == null) return;
                entries.Add(new MenuEntry("打开并跳转到该行", "open"));
                entries.Add(new MenuEntry("在资源管理器中显示", "reveal"));
                UiMenu.Show(this, screen, entries, delegate(string key)
                {
                    if (key == "open") OnSidebarRowClicked(row, e);
                    else if (key == "reveal") NativeMethods.Reveal(hit.Path);
                });
            }
        }

        private List<CanvasRow> BuildRecentRows()
        {
            List<CanvasRow> rows = new List<CanvasRow>();
            foreach (RecentEntry re in Store.VisibleRecents(AppStore.NowMs()))
            {
                CanvasRow row = new CanvasRow(); row.Data = re; row.Text = re.Name; row.Tag = File.Exists(re.Path) ? UiDraw.TimeAgo(re.At, AppStore.NowMs()) : "已删除";
                row.IconKey = FileVisual.IconForPath(re.Path); row.Accent = File.Exists(re.Path) ? FileVisual.ColorForPath(re.Path) : Palette.Current.TextDim;
                rows.Add(row);
            }
            return rows;
        }

        private List<CanvasRow> BuildFavoriteRows()
        {
            List<CanvasRow> rows = new List<CanvasRow>();
            foreach (RecentEntry re in Store.Bookmarks)
            {
                CanvasRow row = new CanvasRow(); row.Data = re; row.Text = re.Name; row.Tag = File.Exists(re.Path) ? "" : "已删除";
                row.IconKey = FileVisual.IconForPath(re.Path); row.Accent = FileVisual.ColorForPath(re.Path);
                rows.Add(row);
            }
            return rows;
        }

        private List<CanvasRow> BuildOutlineRows()
        {
            List<CanvasRow> rows = new List<CanvasRow>();
            if (active == null || active.View == null) return rows;
            List<OutlineItem> outline = active.View.GetOutline();
            if (outline == null) return rows;
            foreach (OutlineItem o in outline)
            {
                CanvasRow row = new CanvasRow(); row.Data = o.Line; row.Text = o.Text; row.Tag = "H" + o.Level; row.Indent = Math.Max(0, o.Level - 1); row.Bold = o.Level <= 2;
                row.Glyph = ""; row.Badge = ""; row.IconKey = ""; row.Accent = o.Level <= 2 ? Palette.Current.Accent : Palette.Current.TextDim;
                rows.Add(row);
            }
            return rows;
        }

        private static readonly HashSet<string> IgnoredDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".git", "node_modules", "dist", "build", "out", "target", "__pycache__", ".next", ".nuxt", ".cache", ".venv", "venv", ".gradle", ".idea", ".vs" };

        private List<CanvasRow> BuildExplorerRows(out bool truncated)
        {
            List<CanvasRow> rows = new List<CanvasRow>(); truncated = false;
            if (string.IsNullOrEmpty(workspaceRoot) || !Directory.Exists(workspaceRoot)) return rows;
            int count = 0;
            AddExplorerDirectory(workspaceRoot, 0, rows, ref count, ref truncated, 0);
            return rows;
        }

        private void AddExplorerDirectory(string dir, int depth, List<CanvasRow> rows, ref int count, ref bool truncated, int guard)
        {
            if (guard > 18 || count >= 2500) { truncated = true; return; }
            List<string> dirs = new List<string>(); List<string> files = new List<string>();
            try
            {
                foreach (FileSystemInfo info in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                {
                    string name = info.Name; bool hidden = name.StartsWith(".") || (info.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0;
                    if (!Store.Settings.ShowHidden && hidden) continue;
                    if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    DirectoryInfo di = info as DirectoryInfo;
                    if (di != null) { if (!IgnoredDirs.Contains(name)) dirs.Add(di.FullName); }
                    else files.Add(info.FullName);
                }
            }
            catch { }
            dirs.Sort(StringComparer.OrdinalIgnoreCase); files.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string d in dirs)
            {
                if (count >= 2500) { truncated = true; break; }
                CanvasRow row = new CanvasRow(); row.Text = Path.GetFileName(d); row.IsFolder = true; row.Expanded = expandedDirs.Contains(d); row.Data = d; row.Indent = depth; rows.Add(row); count++;
                if (row.Expanded) AddExplorerDirectory(d, depth + 1, rows, ref count, ref truncated, guard + 1);
            }
            foreach (string f in files)
            {
                if (count >= 2500) { truncated = true; break; }
                CanvasRow row = new CanvasRow(); row.Text = Path.GetFileName(f); row.Data = f; row.Indent = depth;
                row.IconKey = FileVisual.IconForPath(f); row.Accent = FileVisual.ColorForPath(f); rows.Add(row); count++;
            }
        }

        private void SetWorkspaceRoot(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                workspaceRoot = Path.GetFullPath(dir); expandedDirs.Clear(); expandedDirs.Add(workspaceRoot);
                ShowStatusNote("工作区：" + workspaceRoot);
                RefreshChrome(); if (sidebarVisible) RefreshSidebar();
            }
            catch { }
        }

        private string EffectiveRoot()
        {
            if (!string.IsNullOrEmpty(workspaceRoot) && Directory.Exists(workspaceRoot)) return workspaceRoot;
            if (active != null && active.Path != null) { string d = Path.GetDirectoryName(active.Path); if (Directory.Exists(d)) return d; }
            return null;
        }

        private static bool IsHiddenPath(string path, string name, FileAttributes attrs) { return name.StartsWith(".") || (attrs & (FileAttributes.Hidden | FileAttributes.System)) != 0; }

        private List<string> EnumerateFilesSnapshot(string root, bool showHidden, int max)
        {
            List<string> files = new List<string>(); if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return files;
            Stack<string> stack = new Stack<string>(); stack.Push(root);
            while (stack.Count > 0 && files.Count < max)
            {
                string dir = stack.Pop();
                try
                {
                    foreach (string sub in Directory.EnumerateDirectories(dir))
                    {
                        string name = Path.GetFileName(sub);
                        if (IgnoredDirs.Contains(name)) continue;
                        try { FileAttributes at = File.GetAttributes(sub); if ((at & FileAttributes.ReparsePoint) != 0) continue; if (!showHidden && IsHiddenPath(sub, name, at)) continue; stack.Push(sub); } catch { }
                    }
                    foreach (string file in Directory.EnumerateFiles(dir))
                    {
                        if (files.Count >= max) break;
                        string name = Path.GetFileName(file);
                        try { FileAttributes at = File.GetAttributes(file); if (!showHidden && IsHiddenPath(file, name, at)) continue; } catch { }
                        files.Add(file);
                    }
                }
                catch { }
            }
            return files;
        }

        private List<PaletteItem> BuildQuickOpenItems()
        {
            List<PaletteItem> items = new List<PaletteItem>(); HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long now = AppStore.NowMs();
            foreach (RecentEntry re in Store.VisibleRecents(now))
            {
                PaletteItem it = new PaletteItem(); it.Title = re.Name; it.Subtitle = re.Path; it.Tag = UiDraw.TimeAgo(re.At, now); it.Key = re.Path;
                it.IconKey = FileVisual.IconForPath(re.Path); it.Accent = FileVisual.ColorForPath(re.Path);
                items.Add(it); seen.Add(re.Path);
            }
            string root = EffectiveRoot();
            if (!string.IsNullOrEmpty(root))
            {
                foreach (string file in EnumerateFilesSnapshot(root, Store.Settings.ShowHidden, 3500))
                {
                    if (seen.Contains(file)) continue;
                    PaletteItem it = new PaletteItem(); it.Title = Path.GetFileName(file); it.Subtitle = file; it.Tag = Path.GetFileName(Path.GetDirectoryName(file)); it.Key = file;
                    it.IconKey = FileVisual.IconForPath(file); it.Accent = FileVisual.ColorForPath(file);
                    items.Add(it); seen.Add(file);
                }
            }
            return items;
        }

        private void AddCommandItem(List<PaletteItem> list, string key, string title, string subtitle, string shortcut, string badge)
        {
            PaletteItem it = new PaletteItem(); it.Key = key; it.Title = title; it.Subtitle = subtitle; it.Tag = shortcut; it.Badge = badge; it.IconKey = CommandIcon(key); it.Accent = Palette.Current.Accent; list.Add(it);
        }

        private static string CommandIcon(string key)
        {
            switch (key)
            {
                case "open-file": return "files";
                case "open-folder": return "folder";
                case "quick-open": return "search";
                case "new-text": return "plus";
                case "new-md": return "markdown";
                case "save": case "save-as": return "save";
                case "print": return "printer";
                case "find": return "search";
                case "replace": return "edit";
                case "toggle-theme": return "moon";
                case "toggle-sidebar": return "files";
                case "search-text": return "search";
                case "outline": return "outline";
                case "close-tab": return "close";
                case "refresh": return "refresh";
                case "release-memory": return "sparkle";
                case "settings": return "settings";
                case "update": return "download";
                case "github": return "link";
                case "about": return "info";
                default: return "";
            }
        }

        private List<PaletteItem> BuildCommandItems()
        {
            List<PaletteItem> list = new List<PaletteItem>();
            AddCommandItem(list, "open-file", "打开文件…", "从任意磁盘位置打开文件", "Ctrl+O", "开");
            AddCommandItem(list, "open-folder", "选择工作区文件夹…", "为资源管理器与全文搜索设置根目录", "", "夹");
            AddCommandItem(list, "quick-open", "快速打开…", "按文件名与路径搜索最近及工作区文件", "Ctrl+P", "搜");
            AddCommandItem(list, "new-text", "新建文本文件", "新建一个未保存的文本标签", "Ctrl+N", "新");
            AddCommandItem(list, "new-md", "新建 Markdown 文件", "新建并进入 Markdown 源码编辑", "", "MD");
            AddCommandItem(list, "save", "保存当前文件", "使用原子写入并保留原编码", "Ctrl+S", "存");
            AddCommandItem(list, "print", "打印当前文件…", "打开原版打印预览并选择打印机", "Ctrl+Alt+P", "印");
            AddCommandItem(list, "save-as", "另存为…", "保存到新的位置", "", "存");
            AddCommandItem(list, "find", "查找…", "在当前文本中查找", "Ctrl+F", "找");
            AddCommandItem(list, "replace", "查找和替换…", "替换全部匹配项", "Ctrl+H", "换");
            AddCommandItem(list, "toggle-theme", "切换深色 / 浅色主题", "即时切换整个界面与编辑器配色", "Ctrl+Shift+L", "色");
            AddCommandItem(list, "toggle-sidebar", "显示 / 隐藏侧边栏", "切换资源管理器侧栏", "Ctrl+B", "栏");
            AddCommandItem(list, "search-text", "全文搜索…", "在当前工作区中搜索文本内容", "Ctrl+Shift+F", "搜");
            AddCommandItem(list, "outline", "显示大纲", "显示 Markdown 标题大纲", "Ctrl+Shift+O", "纲");
            AddCommandItem(list, "close-tab", "关闭当前标签页", "有未保存修改时会先询问", "Ctrl+W", "关");
            AddCommandItem(list, "refresh", "重新载入当前文件", "从磁盘刷新预览内容", "", "刷");
            AddCommandItem(list, "release-memory", "释放内存", "回收非活动预览缓存并整理工作集", "", "省");
            if (active != null && active.View is ImageView)
            {
                AddCommandItem(list, "image-fit", "图片：适应窗口", "将当前图片缩放至适合窗口", "", "图");
                AddCommandItem(list, "image-actual", "图片：原始大小", "按原始像素大小查看当前图片", "", "图");
            }
            AddCommandItem(list, "settings", "打开设置", "历史记录范围、恢复范围与外观", "", "设");
            AddCommandItem(list, "update", "检查更新（打开 Releases）", AppInfo.ReleasesUrl, "", "更");
            AddCommandItem(list, "github", "打开 GitHub 仓库", AppInfo.RepoUrl, "", "Git");
            AddCommandItem(list, "about", "关于 FileMeow", "原生内核版本与备份说明", "", "i");
            return list;
        }

        private void OpenPalette(string mode)
        {
            if (palette == null) return;
            paletteMode = mode; paletteOpen = true;
            List<PaletteItem> items = mode == "open" ? BuildQuickOpenItems() : BuildCommandItems();
            string placeholder = mode == "open" ? "搜索文件、路径或最近打开…" : "输入命令，例如：主题、保存、设置…";
            LayoutChildren(); palette.Visible = true; palette.BringToFront(); palette.Open(mode, items, placeholder);
            // The previously focused WebView2/editor can claim focus back while
            // this same message is still being dispatched. Re-assert focus once
            // the overlay is actually visible so Esc/typing never go to the page
            // behind it.
            BeginInvoke((Action)delegate { if (paletteOpen && palette != null) palette.FocusInput(); });
        }

        private void HidePalette()
        {
            if (palette == null) return;
            paletteOpen = false; palette.Visible = false;
            if (active != null && active.View != null) { try { active.View.FocusContent(); } catch { } }
            else welcome.Focus();
        }

        private void OnPaletteChosen(PaletteItem item)
        {
            if (item == null) return;
            string mode = paletteMode; string key = item.Key;
            HidePalette();
            if (mode == "open") { if (File.Exists(key)) OpenFiles(new string[] { key }, true); else ShowStatusNote("文件不存在：" + key); }
            else OnPaletteCommand(key);
        }

        private void OnPaletteCommand(string key)
        {
            switch (key)
            {
                case "open": case "open-file": ShowOpenFileDialog(); break;
                case "open-folder": ChooseWorkspaceFolder(); break;
                case "quick": case "quick-open": OpenPalette("open"); break;
                case "new-text": NewUntitled(FileKind.Text); break;
                case "new-md": NewUntitled(FileKind.Markdown); break;
                case "save": SaveActive(); break;
                case "save-as": SaveActiveAs(); break;
                case "print": PrintActive(); break;
                case "find": ShowFind(false); break;
                case "replace": ShowFind(true); break;
                case "toggle-theme": ToggleTheme(); break;
                case "toggle-sidebar": ToggleSidebar(SidebarMode.Explorer); break;
                case "search-text": ShowSidebar(SidebarMode.Search); break;
                case "outline": ShowSidebar(SidebarMode.Outline); break;
                case "close-tab": CloseActiveTab(); break;
                case "refresh": RefreshActive(); break;
                case "release-memory": ReleaseMemory(); break;
                case "image-fit": { ImageView iv = active == null ? null : active.View as ImageView; if (iv != null) { iv.ZoomToFit(); UpdateStatus(); } break; }
                case "image-actual": { ImageView iv = active == null ? null : active.View as ImageView; if (iv != null) { iv.ZoomActual(); UpdateStatus(); } break; }
                case "settings": ShowSidebar(SidebarMode.Settings); break;
                case "update": NativeMethods.OpenUrl(AppInfo.ReleasesUrl); break;
                case "github": NativeMethods.OpenUrl(AppInfo.RepoUrl); break;
                case "about":
                    MessageBox.Show(this, "FileMeow " + AppInfo.Version + " · Native\n\n" + AppInfo.TagLine + "\n\n原生 WinForms 主窗口 + Scintilla 编辑器 + PDFium；Markdown 预览复用 Electron 1.1.2 的原版渲染器。Word / Excel / PowerPoint 统一在标签内使用系统 WebView2 桥接（不捆绑 Chromium），不再提供原生 Office 渲染回退。\n代码、纯文本、PDF、图片与归档保持原生渲染；不启动 Office 编辑宿主。\n\nElectron 1.1.2 备份：GitHub tag v1.1.2-electron-backup\n仓库：" + AppInfo.RepoUrl + "\n\n配置文件：~/.qoder-file-meow/config.json", "关于 FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    break;
            }
        }

        private void ShowOpenFileDialog()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "打开文件"; dlg.Multiselect = true;
                dlg.Filter = "所有支持的文件|*.md;*.markdown;*.mdx;*.txt;*.log;*.csv;*.tsv;*.json;*.jsonc;*.json5;*.html;*.htm;*.xml;*.css;*.js;*.mjs;*.ts;*.tsx;*.py;*.rb;*.php;*.java;*.cs;*.c;*.h;*.cpp;*.hpp;*.go;*.rs;*.sql;*.yaml;*.yml;*.toml;*.ini;*.bat;*.cmd;*.ps1;*.sh;*.pdf;*.docx;*.xlsx;*.xlsm;*.pptx;*.zip;*.jar;*.tar;*.gz;*.tgz;*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.ico;*.tif;*.tiff;*.webp|所有文件 (*.*)|*.*|Markdown (*.md)|*.md|文本与代码|*.txt;*.json;*.js;*.ts;*.py;*.cs;*.java;*.html;*.css;*.xml|Office 文档|*.docx;*.xlsx;*.xlsm;*.pptx|PDF 文档|*.pdf|图片|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp|压缩包|*.zip;*.jar;*.tar;*.gz;*.tgz";
                dlg.RestoreDirectory = true;
                if (!string.IsNullOrEmpty(workspaceRoot) && Directory.Exists(workspaceRoot)) dlg.InitialDirectory = workspaceRoot;
                else if (active != null && active.Path != null) dlg.InitialDirectory = Path.GetDirectoryName(active.Path);
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.FileNames.Length > 0) OpenFiles(dlg.FileNames, true);
            }
        }

        private void ChooseWorkspaceFolder()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择 FileMeow 工作区文件夹（用于资源管理器、快速打开与全文搜索）";
                dlg.ShowNewFolderButton = false;
                if (!string.IsNullOrEmpty(workspaceRoot) && Directory.Exists(workspaceRoot)) dlg.SelectedPath = workspaceRoot;
                else dlg.SelectedPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (dlg.ShowDialog(this) == DialogResult.OK) { SetWorkspaceRoot(dlg.SelectedPath); ShowSidebar(SidebarMode.Explorer); }
            }
        }

        private void ToggleTheme() { ApplySetting("theme", Palette.Current.IsLight ? "dark" : "light"); }

        private void ApplySetting(string key, string raw)
        {
            AppSettings old = Store.Settings.Clone(); AppSettings s = Store.Settings.Clone();
            if (key == "theme") s.Theme = raw == "light" ? "light" : "dark";
            else if (key == "wordWrap") s.WordWrap = raw == "true";
            else if (key == "showHidden") s.ShowHidden = raw == "true";
            else if (key == "editorFontSize") { int n; if (int.TryParse(raw, out n)) s.EditorFontSize = Math.Max(10, Math.Min(28, n)); }
            else if (key == "fontSize") { int n; if (int.TryParse(raw, out n)) s.FontSize = Math.Max(11, Math.Min(26, n)); }
            else if (key == "recentDays") { int n; if (int.TryParse(raw, out n)) s.RecentDays = RangeSpec.Normalize(n, old.RecentDays); }
            else if (key == "restoreDays") { int n; if (int.TryParse(raw, out n)) s.RestoreDays = RangeSpec.Normalize(n, old.RestoreDays); }
            else if (key == "tabSize") { int n; if (int.TryParse(raw, out n)) s.TabSize = Math.Max(1, Math.Min(8, n)); }
            else return;
            Store.ApplySettings(s);
            if (old.Theme != s.Theme) Palette.SetTheme(s.Theme);
            foreach (TabItem t in tabs) if (t.View != null) { try { t.View.ApplySettings(); } catch { } }
            if (old.ShowHidden != s.ShowHidden && sidebarMode == SidebarMode.Search) searchRows.Clear();
            RefreshChrome(); if (sidebarVisible) RefreshSidebar(); UpdateMemory();
            if (old.RecentDays != s.RecentDays) ShowStatusNote(s.RecentDays <= 0 ? "历史记录已关闭并清空" : "历史记录查看范围：" + RangeSpec.RecentLabel(s.RecentDays));
        }

        private void OnSettingChanged(string key, string value) { ApplySetting(key, value); }

        private void OnSettingsAction(string key)
        {
            if (key == "release") ReleaseMemory();
            else if (key == "update") { NativeMethods.OpenUrl(AppInfo.ReleasesUrl); ShowStatusNote("已在浏览器打开 GitHub Releases"); }
            else if (key == "github") NativeMethods.OpenUrl(AppInfo.RepoUrl);
        }

        private void ReleaseMemory()
        {
            int disposed = 0;
            foreach (TabItem t in tabs)
            {
                if (t == active) continue;
                if (t.View != null && IsEvictable(t) && !t.IsDirty) { DisposeView(t); disposed++; }
            }
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            try { EmptyWorkingSet(Process.GetCurrentProcess().Handle); } catch { }
            UpdateMemory(); UpdateStatus();
            ShowStatusNote("已释放 " + disposed + " 个非活动预览缓存，并整理工作集");
            if (sidebarVisible && sidebarMode == SidebarMode.Settings) RefreshSidebar();
        }

        private void CycleTab(int delta)
        {
            if (tabs.Count < 2) return;
            int idx = tabs.IndexOf(active); int next = (idx + delta) % tabs.Count; if (next < 0) next += tabs.Count;
            SelectTab(tabs[next]);
        }

        public void OpenMarkdownLink(TabItem tab, string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            string u = url.Trim();
            if (u.StartsWith("<") && u.EndsWith(">")) u = u.Substring(1, u.Length - 2).Trim();
            if (u.StartsWith("#")) { if (tab != null && tab.View != null) tab.View.FocusContent(); return; }
            if (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            { NativeMethods.OpenUrl(u); return; }
            try
            {
                string noAnchor = u; int hash = noAnchor.IndexOf('#'); if (hash >= 0) noAnchor = noAnchor.Substring(0, hash);
                if (noAnchor.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) noAnchor = new Uri(noAnchor).LocalPath;
                else if (!Path.IsPathRooted(noAnchor) && tab != null && tab.Path != null) noAnchor = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(tab.Path), Uri.UnescapeDataString(noAnchor)));
                if (File.Exists(noAnchor)) OpenFiles(new string[] { noAnchor }, true);
                else if (Directory.Exists(noAnchor)) { SetWorkspaceRoot(noAnchor); ShowSidebar(SidebarMode.Explorer); }
                else ShowStatusNote("链接目标不存在：" + noAnchor);
            }
            catch (Exception ex) { ShowStatusNote("无法打开链接：" + ex.Message); }
        }

        /* ------------------------------------------------------------ watchers */

        private void StartWatcher(TabItem tab)
        {
            StopWatcher(tab);
            if (tab == null || tab.Path == null || !File.Exists(tab.Path)) return;
            try
            {
                string dir = Path.GetDirectoryName(tab.Path), name = Path.GetFileName(tab.Path);
                FileSystemWatcher w = new FileSystemWatcher(dir, name);
                w.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.CreationTime;
                w.Changed += delegate { OnWatcherSignal(tab); };
                w.Created += delegate { OnWatcherSignal(tab); };
                w.Deleted += delegate { OnWatcherSignal(tab); };
                w.Renamed += delegate { OnWatcherSignal(tab); };
                w.EnableRaisingEvents = true; watchers[tab] = w;
            }
            catch { }
        }

        private void StopWatcher(TabItem tab)
        {
            if (tab == null) return;
            FileSystemWatcher w;
            if (watchers.TryGetValue(tab, out w)) { watchers.Remove(tab); try { w.EnableRaisingEvents = false; w.Dispose(); } catch { } }
            ignoreWatchUntil.Remove(tab); pendingWatch.Remove(tab);
        }

        private void OnWatcherSignal(TabItem tab)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(delegate { pendingWatch.Add(tab); watchTimer.Stop(); watchTimer.Start(); })); } catch { }
        }

        private void WatchTimerTick(object sender, EventArgs e)
        {
            watchTimer.Stop();
            List<TabItem> pending = pendingWatch.ToList(); pendingWatch.Clear();
            foreach (TabItem t in pending)
            {
                if (!tabs.Contains(t)) continue;
                DateTime ignore; if (ignoreWatchUntil.TryGetValue(t, out ignore) && DateTime.UtcNow < ignore) continue;
                OfficeWebDocumentView officeWeb = t.View as OfficeWebDocumentView;
                if (officeWeb != null) officeWeb.SyncDirtyFromPage();
                HandleExternalChange(t);
            }
        }

        private void HandleExternalChange(TabItem tab)
        {
            if (tab == null || tab.Path == null) return;
            if (!File.Exists(tab.Path)) { ShowStatusNote("文件已被外部删除 · 保留当前内容"); return; }
            if (tab.IsDirty) { ShowStatusNote("检测到外部修改 · 当前有未保存修改，未自动重载"); return; }
            try
            {
                if (tab.View is TextDocumentView || tab.View is CsvDocumentView || tab.View is OfficeWebDocumentView) tab.View.ReloadFromDisk();
                else { bool wasActive = active == tab; DisposeView(tab); if (wasActive) { EnsureView(tab); tab.View.Visible = true; tab.View.Bounds = contentHost.ClientRectangle; tab.View.BringToFront(); } }
                ShowStatusNote("已同步外部修改 · " + DateTime.Now.ToString("HH:mm:ss"));
                RefreshChrome();
            }
            catch (Exception ex) { ShowStatusNote("外部文件同步失败：" + ex.Message); }
        }

        /* ------------------------------------------------------------ full-text search */

        private void StartSearch(string query)
        {
            query = (query ?? "").Trim(); searchQuery = query;
            if (searchCts != null) { try { searchCts.Cancel(); } catch { } searchCts = null; }
            searchRows = new List<CanvasRow>();
            if (query.Length == 0) { searchInfo = ""; RefreshSidebar(); return; }
            string root = EffectiveRoot();
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) { searchInfo = "没有可搜索的工作区"; searchRows.Clear(); RefreshSidebar(); return; }
            searchInfo = "正在搜索…"; RefreshSidebar();
            CancellationTokenSource cts = new CancellationTokenSource(); searchCts = cts;
            string q = query; string rootSnapshot = root; bool showHidden = Store.Settings.ShowHidden;
            Task.Run(delegate
            {
                SearchOutcome outcome;
                try { outcome = RunSearch(rootSnapshot, q, showHidden, cts.Token); }
                catch (OperationCanceledException) { return; }
                catch (Exception ex) { outcome = new SearchOutcome(); outcome.Rows = new List<CanvasRow>(); outcome.Info = "搜索失败：" + ex.Message; }
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke((Action)(delegate
                    {
                        if (cts.Token.IsCancellationRequested || !string.Equals(searchQuery, q, StringComparison.Ordinal)) return;
                        searchRows = outcome.Rows; searchInfo = outcome.Info; RefreshSidebar();
                        ShowStatusNote("全文搜索：" + searchInfo);
                    }));
                }
                catch { }
            });
        }

        private sealed class SearchOutcome { public List<CanvasRow> Rows = new List<CanvasRow>(); public string Info = ""; }

        private SearchOutcome RunSearch(string root, string query, bool showHidden, CancellationToken token)
        {
            SearchOutcome outcome = new SearchOutcome();
            const int maxResults = 200; const int maxScannedFiles = 2200; const long maxFileSize = 2 * 1024 * 1024;
            List<string> files = EnumerateFilesSnapshot(root, showHidden, maxScannedFiles);
            int scanned = 0;
            foreach (string file in files)
            {
                if (token.IsCancellationRequested) throw new OperationCanceledException(token);
                FileKind kind = FileClassifier.ClassifyByExtension(file);
                if (kind == FileKind.Image || kind == FileKind.Pdf || kind == FileKind.Word || kind == FileKind.Excel || kind == FileKind.PowerPoint || kind == FileKind.Archive || kind == FileKind.Binary) continue;
                string ext = FileClassifier.ExtOf(file); if (ext == "webp" || ext == "avif" || ext == "mp3" || ext == "mp4" || ext == "wav" || ext == "mov" || ext == "mkv") continue;
                try
                {
                    FileInfo fi = new FileInfo(file); if (fi.Length > maxFileSize) continue;
                    scanned++;
                    using (StreamReader sr = new StreamReader(file, Encoding.UTF8, true))
                    {
                        string line; int lineNo = 0;
                        while ((line = sr.ReadLine()) != null)
                        {
                            lineNo++;
                            if (line.Length == 0) continue;
                            if (line.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                string text = line.Trim(); if (text.Length > 150) text = text.Substring(0, 149) + "…";
                                CanvasRow row = new CanvasRow(); SearchHit hit = new SearchHit(); hit.Path = file; hit.Line = lineNo; row.Data = hit; row.Text = text;
                                row.Tag = Path.GetFileName(file) + ":" + lineNo; row.Accent = FileVisual.ColorForPath(file); row.IconKey = FileVisual.IconForPath(file);
                                outcome.Rows.Add(row);
                                if (outcome.Rows.Count >= maxResults) break;
                            }
                        }
                    }
                    if (outcome.Rows.Count >= maxResults) break;
                }
                catch { }
            }
            outcome.Info = outcome.Rows.Count == 0 ? "没有找到匹配项 · 扫描 " + scanned + " 个文本文件" : "找到 " + outcome.Rows.Count + " 条匹配" + (outcome.Rows.Count >= maxResults ? "（已达 200 条上限）" : "") + " · 扫描 " + scanned + " 个文本文件";
            return outcome;
        }
    }
}
