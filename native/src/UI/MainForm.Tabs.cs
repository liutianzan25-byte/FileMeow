using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    public sealed partial class MainForm
    {
        private void OpenFiles(string[] paths, bool recordRecent) { OpenFiles(paths, recordRecent, true); }

        private void OpenFiles(string[] paths, bool recordRecent, bool activate)
        {
            if (paths == null) return;
            TabItem last = null; bool changed = false; string lastError = null;
            foreach (string raw in paths)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string full;
                try { full = Path.GetFullPath(raw.Trim().Trim('"')); } catch { continue; }
                if (Directory.Exists(full)) { SetWorkspaceRoot(full); changed = true; continue; }
                if (!File.Exists(full)) { lastError = "文件不存在：" + full; continue; }
                TabItem existing = tabs.FirstOrDefault(delegate(TabItem t) { return t.Path != null && PathsEqual(t.Path, full); });
                if (existing != null) { last = existing; continue; }
                FileKind kind;
                try { kind = FileClassifier.ClassifyWithSniff(full); } catch { kind = FileKind.Unsupported; }
                TabItem tab = new TabItem(); tab.Path = full; tab.Title = Path.GetFileName(full); tab.Kind = kind; tab.Key = "fs:" + full.ToLowerInvariant();
                tabs.Add(tab); StartWatcher(tab);
                if (recordRecent) Store.RecordRecent(full, AppStore.NowMs());
                if (string.IsNullOrEmpty(workspaceRoot) && Directory.Exists(Path.GetDirectoryName(full)))
                {
                    workspaceRoot = Path.GetDirectoryName(full); expandedDirs.Add(workspaceRoot);
                }
                last = tab; changed = true;
            }
            if (lastError != null) ShowStatusNote(lastError);
            if (last != null && activate) SelectTab(last);
            else if (changed)
            {
                if (activate == false && active == null && tabs.Count > 0) SelectTab(last ?? tabs[0]);
                else RefreshChrome();
            }
            if (changed)
            {
                SaveSessionState();
                if (sidebarVisible) RefreshSidebar();
            }
        }

        public void ActivateFromPipe(string[] paths)
        {
            if (paths != null && paths.Length > 0) OpenFiles(paths, true, true);
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            try { NativeMethods.SetForegroundWindow(Handle); } catch { }
            if (active != null && active.View != null) { try { active.View.FocusContent(); } catch { } }
        }

        private void SelectTab(TabItem tab)
        {
            if (tab == null || !tabs.Contains(tab)) return;
            if (active != null && active != tab)
            {
                if (active.View != null && IsEvictable(active) && !active.IsDirty) DisposeView(active);
                else if (active.View != null) active.View.Visible = false;
            }
            if (tab.View == null) EnsureView(tab);
            active = tab;
            foreach (TabItem t in tabs) if (t.View != null && t != active) t.View.Visible = false;
            welcome.Visible = false;
            if (active.View != null)
            {
                active.View.Bounds = contentHost.ClientRectangle;
                active.View.Visible = true;
                active.View.BringToFront();
            }
            if (sidebarVisible && sidebarMode == SidebarMode.Outline) RefreshSidebar();
            SaveSessionState();
            RefreshChrome();
            if (active.View != null) try { active.View.FocusContent(); } catch { }
        }

        private static bool IsEvictable(TabItem t)
        {
            if (t == null) return false;
            // Keep live WebView2 Office tabs: rebuilding them on every tab switch
            // would discard undo history, caret/scroll and possibly unsaved edits.
            if (t.View is OfficeWebDocumentView) return false;
            switch (t.Kind)
            {
                case FileKind.Image:
                case FileKind.Pdf:
                case FileKind.Word:
                case FileKind.Excel:
                case FileKind.PowerPoint:
                case FileKind.Archive:
                case FileKind.Binary:
                    return true;
                default: return false;
            }
        }

        private void EnsureView(TabItem tab)
        {
            if (tab.View != null) return;
            DocumentView view;
            try { view = CreateView(tab); }
            catch (Exception ex) { view = new ErrorView(ex.Message); }
            view.Tab = tab; view.Host = this; view.Visible = false; view.Bounds = contentHost.ClientRectangle;
            tab.View = view;
            view.ContentStateChanged += delegate { OnViewStateChanged(tab); };
            view.OutlineChanged += delegate { OnViewOutlineChanged(tab); };
            contentHost.Controls.Add(view);
            view.Visible = false;
        }

        private DocumentView CreateView(TabItem tab)
        {
            switch (tab.Kind)
            {
                case FileKind.Markdown:
                case FileKind.Text: return new TextDocumentView(tab, this);
                case FileKind.Csv: return new CsvDocumentView(tab, this);
                case FileKind.Image: return new ImageView(tab, this);
                case FileKind.Pdf: return new PdfDocumentView(tab, this);
                case FileKind.Word:
                case FileKind.Excel:
                case FileKind.PowerPoint:
                    return CreateOfficeView(tab);
                case FileKind.Archive: return new ArchiveView(tab, this);
                case FileKind.Binary:
                    if (FileClassifier.IsMedia(tab.Path)) return new MediaView(tab, this);
                    return new BinaryView(tab, this);
                default: return new ErrorView("原生版暂不支持预览这种格式。请使用上方「外部打开」按钮交给系统默认应用。");
            }
        }

        private DocumentView CreateOfficeView(TabItem tab)
        {
            bool autoWeb = !string.Equals(Environment.GetEnvironmentVariable("FILEMEOW_OFFICE_AUTO"), "0", StringComparison.Ordinal);
            if (autoWeb && !tab.PreferNativeOffice && OfficeWebDocumentView.Supports(tab) && OfficeWebHost.IsAvailable())
                return new OfficeWebDocumentView(tab, this);
            return CreateNativeOfficeView(tab);
        }

        private DocumentView CreateNativeOfficeView(TabItem tab)
        {
            switch (tab.Kind)
            {
                case FileKind.Word: return new WordView(tab, this);
                case FileKind.Excel: return new WorkbookView(tab, this);
                case FileKind.PowerPoint: return new SlidesView(tab, this);
                default: return new ErrorView("不支持这种 Office 格式。");
            }
        }

        internal void SwitchOfficeViewToNative(TabItem tab, string note)
        {
            if (tab == null || !tabs.Contains(tab)) return;
            bool wasActive = active == tab;
            DisposeView(tab);
            if (wasActive)
            {
                EnsureView(tab);
                if (tab.View != null)
                {
                    tab.View.Bounds = contentHost.ClientRectangle;
                    tab.View.Visible = true;
                    tab.View.BringToFront();
                    try { tab.View.FocusContent(); } catch { }
                }
            }
            RefreshChrome();
            ShowStatusNote(note);
        }

        internal void SwitchOfficeViewToWebView(TabItem tab, string note)
        {
            if (tab == null || !tabs.Contains(tab)) return;
            if (!OfficeWebDocumentView.Supports(tab) || !OfficeWebHost.IsAvailable())
            {
                ShowStatusNote("当前环境没有可用的系统 WebView2 Runtime");
                return;
            }
            tab.PreferNativeOffice = false;
            SwitchOfficeViewToNative(tab, note); // re-create the tab view with the preference cleared
        }

        internal void MarkSelfWrite(TabItem tab, int milliseconds)
        {
            if (tab != null) ignoreWatchUntil[tab] = DateTime.UtcNow.AddMilliseconds(milliseconds);
        }

        private void DisposeView(TabItem tab)
        {
            if (tab == null || tab.View == null) return;
            DocumentView v = tab.View; tab.View = null;
            try { contentHost.Controls.Remove(v); v.Dispose(); } catch { }
        }

        private void OnViewStateChanged(TabItem tab)
        {
            tabStrip.Rebuild(); tabStrip.Invalidate();
            if (tab == active) { BuildBarButtons(); UpdateStatus(); Text = (active.IsDirty ? "● " : "") + active.DisplayTitle + " — FileMeow"; }
        }

        private void OnViewOutlineChanged(TabItem tab)
        {
            if (tab == active && sidebarVisible && sidebarMode == SidebarMode.Outline) RefreshSidebar();
        }

        public void OnEditorActivity() { UpdateStatus(); }

        private void SaveSessionState()
        {
            try
            {
                List<string> paths = new List<string>();
                foreach (TabItem t in tabs) if (t.Path != null && !t.IsVirtual) paths.Add(t.Path);
                Store.SaveSession(paths, active == null ? null : active.Path, AppStore.NowMs());
            }
            catch { }
        }

        private void OnTabSelected(TabItem tab) { SelectTab(tab); }

        private void OnTabCloseRequested(TabItem tab) { CloseTab(tab); }

        private void CloseActiveTab() { if (active != null) CloseTab(active); }

        private void CloseTab(TabItem tab)
        {
            if (tab == null || !tabs.Contains(tab)) return;
            OfficeWebDocumentView officeWeb = tab.View as OfficeWebDocumentView;
            if (officeWeb != null) officeWeb.SyncDirtyFromPage();
            if (tab.IsDirty)
            {
                if (active != tab) SelectTab(tab);
                DialogResult dr = MessageBox.Show(this, "「" + tab.DisplayTitle + "」有未保存的修改。\n\n是否先保存？", "FileMeow", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
                if (dr == DialogResult.Cancel) return;
                if (dr == DialogResult.Yes && !SaveTab(tab)) return;
            }
            bool wasActive = active == tab; int idx = tabs.IndexOf(tab);
            if (wasActive) active = null;
            tabs.Remove(tab); StopWatcher(tab); DisposeView(tab);
            if (wasActive)
            {
                if (tabs.Count > 0) SelectTab(tabs[Math.Min(idx, tabs.Count - 1)]);
                else { RefreshChrome(); UpdateStatus(); }
            }
            else RefreshChrome();
            SaveSessionState();
            if (sidebarVisible) RefreshSidebar();
        }

        private void CloseOtherTabs(TabItem keep)
        {
            foreach (TabItem t in tabs.ToList())
            {
                if (t == keep || !tabs.Contains(t)) continue;
                SelectTab(t); CloseTab(t);
                if (tabs.Contains(t)) break; // user cancelled the save prompt
            }
            if (tabs.Contains(keep)) SelectTab(keep);
        }

        private void CloseTabsToRight(TabItem pivot)
        {
            int start = tabs.IndexOf(pivot); if (start < 0) return;
            foreach (TabItem t in tabs.GetRange(start + 1, tabs.Count - start - 1).ToList())
            {
                if (!tabs.Contains(t)) continue;
                SelectTab(t); CloseTab(t);
                if (tabs.Contains(t)) break;
            }
            if (tabs.Contains(pivot)) SelectTab(pivot);
        }

        private void OnNewRequested()
        {
            List<MenuEntry> entries = new List<MenuEntry>();
            entries.Add(new MenuEntry("新建文本文件", "new-text"));
            entries.Add(new MenuEntry("新建 Markdown 文件", "new-md"));
            entries.Add(new MenuEntry("打开文件…", "open-file"));
            entries.Add(new MenuEntry("选择工作区文件夹…", "open-folder"));
            Point screen = tabStrip.PointToScreen(new Point(tabStrip.Width - 46, 32));
            UiMenu.Show(this, screen, entries, OnPaletteCommand);
        }

        private void OnTabContextRequested(TabItem tab, Point screenPoint)
        {
            List<MenuEntry> entries = new List<MenuEntry>();
            entries.Add(new MenuEntry("关闭", "close"));
            entries.Add(new MenuEntry("关闭其他标签页", "close-others"));
            entries.Add(new MenuEntry("关闭右侧标签页", "close-right"));
            entries.Add(new MenuEntry("复制完整路径", "copy-path", false));
            entries.Add(new MenuEntry("在资源管理器中显示", "reveal"));
            entries.Add(new MenuEntry(tab.Path != null && Store.IsBookmark(tab.Path) ? "取消收藏" : "收藏此文件", "fav"));
            UiMenu.Show(this, screenPoint, entries, delegate(string key)
            {
                if (key == "close") CloseTab(tab);
                else if (key == "close-others") CloseOtherTabs(tab);
                else if (key == "close-right") CloseTabsToRight(tab);
                else if (key == "copy-path") { if (ClipboardUtil.TrySetText(tab.Path ?? "")) ShowStatusNote("已复制完整路径"); }
                else if (key == "reveal") NativeMethods.Reveal(tab.Path);
                else if (key == "fav" && tab.Path != null) { Store.ToggleBookmark(tab.Path, AppStore.NowMs()); RefreshChrome(); RefreshSidebar(); }
            });
        }

        private void NewUntitled(FileKind kind)
        {
            untitledCounter++;
            string ext = kind == FileKind.Markdown ? ".md" : ".txt";
            TabItem tab = new TabItem(); tab.Path = null; tab.Kind = kind; tab.Title = "未命名 " + untitledCounter + ext; tab.Key = "new:" + Guid.NewGuid().ToString("N");
            tabs.Add(tab); SelectTab(tab);
            if (kind == FileKind.Markdown && tab.View is TextDocumentView) { ((TextDocumentView)tab.View).SetMode("source"); BuildBarButtons(); }
            ShowStatusNote("新文件尚未保存 · 按 Ctrl+S 选择位置");
            RefreshChrome();
        }

        private void OnModeClicked(string key)
        {
            if (active == null || active.View == null) return;
            active.View.SetMode(key); BuildBarButtons(); NativeMethods.ApplyScrollbars(this); UpdateStatus();
        }

        private void ToggleSplitMode()
        {
            TextDocumentView tv = active == null ? null : active.View as TextDocumentView;
            if (tv == null || active.Kind != FileKind.Markdown) return;
            tv.SetMode(tv.ActiveMode == "split" ? "source" : "split"); BuildBarButtons(); UpdateStatus();
        }

        private void OnBarActionClicked(string key)
        {
            if (key == "save") SaveActive();
            else if (key == "find") ShowFind(false);
            else if (key == "refresh") RefreshActive();
            else if (key == "external") OpenExternalActive();
            else if (key == "favorite") ToggleFavoriteActive();
            else if (key == "zoomfit" && active != null && active.View is ImageView) { ((ImageView)active.View).ZoomToFit(); UpdateStatus(); }
            else if (key == "zoom1" && active != null && active.View is ImageView) { ((ImageView)active.View).ZoomActual(); UpdateStatus(); }
        }

        private void OnWelcomeCommand(string key)
        {
            if (key == "open") ShowOpenFileDialog();
            else if (key == "quick") OpenPalette("open");
            else if (key == "folder") ChooseWorkspaceFolder();
        }

        private void ToggleFavoriteActive()
        {
            if (active == null || active.Path == null) return;
            bool fav = Store.ToggleBookmark(active.Path, AppStore.NowMs());
            ShowStatusNote(fav ? "已加入收藏" : "已从收藏取消");
            RefreshChrome(); if (sidebarVisible) RefreshSidebar();
        }

        private void OpenExternalActive()
        {
            if (active == null || active.Path == null) return;
            if (!File.Exists(active.Path)) { ShowStatusNote("文件不存在，无法外部打开"); return; }
            NativeMethods.OpenWithShell(active.Path);
        }

        private void RefreshActive()
        {
            if (active == null) return;
            if (active.IsDirty) { ShowStatusNote("有未保存的修改 — 未重新载入"); return; }
            if (active.View == null) { SelectTab(active); return; }
            if (active.View is TextDocumentView || active.View is CsvDocumentView || active.View is WordView || active.View is WorkbookView)
            {
                try { active.View.ReloadFromDisk(); }
                catch (Exception ex) { ShowStatusNote("重新载入失败：" + ex.Message); }
                RefreshChrome();
            }
            else
            {
                DisposeView(active); EnsureView(active); active.View.Visible = true; active.View.Bounds = contentHost.ClientRectangle; active.View.BringToFront();
                RefreshChrome();
            }
            ShowStatusNote("已重新载入 · " + DateTime.Now.ToString("HH:mm:ss"));
        }

        private void SaveActive() { if (active != null) SaveTab(active); }
        private void SaveActiveAs() { if (active != null) SaveAsTab(active); }

        private bool SaveTab(TabItem tab)
        {
            if (tab == null) return false;
            if (tab.View == null) EnsureView(tab);
            if (tab.View == null) return false;
            if (tab.Path == null) return SaveAsTab(tab);
            if (!tab.View.CanSave) { MessageBox.Show(this, "此格式为只读预览，不能直接保存。\n可点击上方「外部打开」使用系统应用编辑。", "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Information); return false; }
            try
            {
                ignoreWatchUntil[tab] = DateTime.UtcNow.AddMilliseconds(8000);
                tab.View.SaveTo(tab.Path);
                ignoreWatchUntil[tab] = DateTime.UtcNow.AddMilliseconds(1800);
                Store.RecordRecent(tab.Path, AppStore.NowMs());
                ShowStatusNote("已保存 · " + DateTime.Now.ToString("HH:mm:ss"));
                RefreshChrome(); if (sidebarVisible) RefreshSidebar();
                return true;
            }
            catch (Exception ex) { MessageBox.Show(this, "保存失败：\n" + ex.Message, "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Error); return false; }
        }

        private bool SaveAsTab(TabItem tab)
        {
            if (tab == null) return false;
            if (tab.View == null) EnsureView(tab);
            if (tab.View == null) return false;
            if (!tab.View.CanSave) { MessageBox.Show(this, "此格式为只读预览，不能另存为。", "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Information); return false; }
            if (tab.View is OfficeWebDocumentView)
            {
                MessageBox.Show(this, "Word WebView 编辑器请在页面内使用保存/另存为；当前版本的原生快捷键保存回原文件。", "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "保存为"; dlg.OverwritePrompt = true; dlg.AddExtension = true;
                if (tab.Kind == FileKind.Markdown) { dlg.Filter = "Markdown (*.md)|*.md|文本 (*.txt)|*.txt|所有文件 (*.*)|*.*"; dlg.DefaultExt = "md"; }
                else if (tab.Kind == FileKind.Csv) { dlg.Filter = "CSV 表格 (*.csv)|*.csv|TSV 表格 (*.tsv)|*.tsv|所有文件 (*.*)|*.*"; dlg.DefaultExt = "csv"; }
                else { dlg.Filter = "文本与源代码|*.txt;*.md;*.js;*.ts;*.py;*.json;*.css;*.html;*.xml;*.yml;*.yaml;*.ini;*.log;*.cs;*.c;*.cpp;*.java;*.go;*.rs;*.sh;*.ps1;*.bat|所有文件 (*.*)|*.*"; dlg.DefaultExt = "txt"; }
                dlg.FileName = tab.Path != null ? Path.GetFileName(tab.Path) : tab.Title;
                dlg.InitialDirectory = tab.Path != null ? Path.GetDirectoryName(tab.Path) : (string.IsNullOrEmpty(workspaceRoot) ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : workspaceRoot);
                if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                string newPath = dlg.FileName;
                try
                {
                    tab.View.SaveTo(newPath);
                    TabItem old = tab;
                    if (tab.Path != null) { StopWatcher(tab); }
                    tab.Path = newPath; tab.Title = Path.GetFileName(newPath); tab.Key = "fs:" + newPath.ToLowerInvariant();
                    if (tab.Kind != FileKind.Markdown && tab.Kind != FileKind.Csv) tab.Kind = FileClassifier.ClassifyWithSniff(newPath) == FileKind.Text ? FileKind.Text : tab.Kind;
                    StartWatcher(tab);
                    ignoreWatchUntil[tab] = DateTime.UtcNow.AddMilliseconds(1400);
                    Store.RecordRecent(newPath, AppStore.NowMs());
                    if (string.IsNullOrEmpty(workspaceRoot)) workspaceRoot = Path.GetDirectoryName(newPath);
                    ShowStatusNote("已保存到 " + newPath);
                    SaveSessionState(); RefreshChrome(); if (sidebarVisible) RefreshSidebar();
                    return true;
                }
                catch (Exception ex) { MessageBox.Show(this, "保存失败：\n" + ex.Message, "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Error); return false; }
            }
        }

        public void ShowFindDialog(TextDocumentView view, bool replace)
        {
            if (view == null) return;
            using (FindDialog dlg = new FindDialog(view, replace)) dlg.ShowDialog(this);
            view.FocusContent();
        }

        private void ShowFind(bool replace)
        {
            TextDocumentView tv = active == null ? null : active.View as TextDocumentView;
            if (tv == null) { ShowStatusNote("当前文件不支持文本查找。"); return; }
            if (replace && active.Kind == FileKind.Markdown && tv.ActiveMode == "preview") { tv.SetMode("split"); BuildBarButtons(); }
            using (FindDialog dlg = new FindDialog(tv, replace)) dlg.ShowDialog(this);
            if (active != null && active.View != null) active.View.FocusContent();
        }
    }
}
