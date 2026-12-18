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
    public sealed partial class MainForm : Form, IMessageFilter
    {
        public readonly AppStore Store;
        private readonly string[] startupArgs;
        private readonly List<TabItem> tabs = new List<TabItem>();
        private TabItem active;
        private readonly HashSet<string> expandedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string workspaceRoot;
        private string memoryText = "";
        private string statusNote = "";
        private DateTime statusNoteUntil = DateTime.MinValue;
        private int untitledCounter = 0;
        private bool initialized = false;
        private bool allowClose = false;
        private bool sidebarVisible = false;
        private SidebarMode sidebarMode = SidebarMode.Explorer;

        private DoubleBufferedPanel surface, contentHost;
        private TopBar topBar;
        private ActivityRail rail;
        private SidebarView sidebar;
        private TabStrip tabStrip;
        private PathToolbar pathBar;
        private StatusBar statusBar;
        private WelcomeView welcome;
        private PalettePanel palette;
        private bool paletteOpen = false;
        private string paletteMode = "open";

        private readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer watchTimer = new System.Windows.Forms.Timer();
        private readonly Dictionary<TabItem, FileSystemWatcher> watchers = new Dictionary<TabItem, FileSystemWatcher>();
        private readonly HashSet<TabItem> pendingWatch = new HashSet<TabItem>();
        private readonly Dictionary<TabItem, DateTime> ignoreWatchUntil = new Dictionary<TabItem, DateTime>();
        private bool watchingFormClosed = false;

        private sealed class DoubleBufferedPanel : DpiPanel
        {
            public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        public MainForm(string[] args)
        {
            startupArgs = args ?? new string[0];
            Store = new AppStore(AppStore.DefaultHome());
            Palette.SetTheme(Store.Settings.Theme);
            BuildForm();
            BuildControls();
            Palette.Changed += OnPaletteChanged;
            HandleCreated += delegate { ApplyWindowChrome(); };
            FormClosing += OnMainFormClosing;
            FormClosed += OnMainFormClosed;
            Shown += OnMainFormShown;
            clock.Interval = 700;
            clock.Tick += delegate
            {
                // Defensive fallback for the overlay: if a click on a WebView2 /
                // another native HWND moved focus outside the palette without
                // our message filter seeing it, close the palette instead of
                // leaving it stuck with no keyboard focus.
                if (paletteOpen && palette != null && !palette.ContainsFocus) HidePalette();
                UpdateMemory(); UpdateStatus();
            };
            watchTimer.Interval = 450;
            watchTimer.Tick += WatchTimerTick;
        }

        private void BuildForm()
        {
            Text = "FileMeow";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int initialW = Math.Min(1380, Math.Max(760, UiDpi.Lp(wa.Width) - 16));
            int initialH = Math.Min(880, Math.Max(480, UiDpi.Lp(wa.Height) - 16));
            Size = UiDpi.P(new Size(initialW, initialH));
            MinimumSize = UiDpi.P(new Size(Math.Min(900, initialW), Math.Min(560, initialH)));
            Padding = UiDpi.P(new Padding(6));
            BackColor = Palette.Current.BorderStrong;
            Font = UiFonts.Body;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;
            AllowDrop = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        private void BuildControls()
        {
            Palette p = Palette.Current;
            surface = new DoubleBufferedPanel(); surface.Dock = DockStyle.Fill; surface.BackColor = p.Bg; Controls.Add(surface);

            topBar = new TopBar(); topBar.Command += OnTopBarCommand; surface.Controls.Add(topBar);
            rail = new ActivityRail(); rail.Selected += OnRailSelected; surface.Controls.Add(rail);
            sidebar = new SidebarView(); sidebar.Visible = false;
            sidebar.RowClicked += OnSidebarRowClicked; sidebar.RowRightClicked += OnSidebarRowRightClicked;
            sidebar.SearchRequested += OnSidebarSearchRequested; sidebar.HeaderAction += OnSidebarHeaderAction;
            sidebar.SettingChanged += OnSettingChanged; sidebar.SettingsAction += OnSettingsAction;
            surface.Controls.Add(sidebar);
            tabStrip = new TabStrip(); tabStrip.TabSelected += OnTabSelected; tabStrip.TabCloseRequested += OnTabCloseRequested;
            tabStrip.NewRequested += OnNewRequested; tabStrip.ContextRequested += OnTabContextRequested; surface.Controls.Add(tabStrip);
            pathBar = new PathToolbar(); pathBar.ModeClicked += OnModeClicked; pathBar.ActionClicked += OnBarActionClicked; surface.Controls.Add(pathBar);
            contentHost = new DoubleBufferedPanel(); contentHost.BackColor = p.Bg; contentHost.Resize += delegate { FitContentViews(); }; surface.Controls.Add(contentHost);
            statusBar = new StatusBar(); surface.Controls.Add(statusBar);
            welcome = new WelcomeView(); welcome.Store = Store; welcome.Visible = false; welcome.OpenPath += delegate(string path) { OpenFiles(new string[] { path }, true); };
            welcome.Command += OnWelcomeCommand; contentHost.Controls.Add(welcome);
            palette = new PalettePanel(); palette.Visible = false; palette.Chosen += OnPaletteChosen; palette.Cancelled += HidePalette; surface.Controls.Add(palette);

            EnableDrop(this); EnableDrop(surface); EnableDrop(contentHost); EnableDrop(welcome);
            clock.Start();
        }

        private void EnableDrop(Control c)
        {
            c.AllowDrop = true;
            c.DragEnter += delegate(object s, DragEventArgs e) { if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; else e.Effect = DragDropEffects.None; };
            c.DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] files = e.Data == null ? null : e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) OpenFiles(files, true);
            };
        }

        private void ApplyWindowChrome()
        {
            try { NativeMethods.ApplyWindowTheme(Handle, !Palette.Current.IsLight, Palette.Current.Border); } catch { }
        }

        private void OnPaletteChanged(object sender, EventArgs e)
        {
            if (surface == null) return;
            Palette p = Palette.Current;
            BackColor = p.BorderStrong; surface.BackColor = p.Bg; contentHost.BackColor = p.Bg;
            ApplyWindowChrome(); NativeMethods.ApplyScrollbars(this); Invalidate(true); LayoutChildren(); UpdateMemory(); UpdateStatus();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int pad = WindowState == FormWindowState.Maximized ? 0 : UiDpi.Px(6);
            if (Padding.Left != pad) Padding = new Padding(pad);
            LayoutChildren();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            LayoutChildren();
        }

        private void LayoutChildren()
        {
            if (surface == null || topBar == null) return;
            int w = surface.ClientSize.Width, h = surface.ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            const int topH = 42, railW = 46, sidebarW = 286, statusH = 26;
            topBar.Bounds = new Rectangle(0, 0, w, topH);
            statusBar.Bounds = new Rectangle(0, h - statusH, w, statusH);
            int bodyH = Math.Max(0, h - topH - statusH);
            rail.Bounds = new Rectangle(0, topH, railW, bodyH);
            if (sidebarVisible) { sidebar.Visible = true; sidebar.Bounds = new Rectangle(railW, topH, sidebarW, bodyH); }
            else sidebar.Visible = false;
            int cx = railW + (sidebarVisible ? sidebarW : 0); int cw = Math.Max(0, w - cx);
            int tabH = tabs.Count > 0 ? 36 : 0;
            int pathH = active != null ? 38 : 0;
            tabStrip.Visible = tabH > 0; tabStrip.Bounds = new Rectangle(cx, topH, cw, tabH);
            pathBar.Visible = pathH > 0; pathBar.Bounds = new Rectangle(cx, topH + tabH, cw, pathH);
            contentHost.Bounds = new Rectangle(cx, topH + tabH + pathH, cw, Math.Max(0, bodyH - tabH - pathH));
            FitContentViews();
            if (paletteOpen)
            {
                int pw = Math.Min(720, Math.Max(320, surface.Width - 80));
                int ph = Math.Min(460, Math.Max(220, surface.Height - 110));
                palette.Bounds = new Rectangle((surface.Width - pw) / 2, Math.Max(68, surface.Height / 7), pw, ph);
            }
        }

        private void FitContentViews()
        {
            if (contentHost == null) return;
            Rectangle r = contentHost.ClientRectangle;
            foreach (Control c in contentHost.Controls) if (c.Visible) c.Bounds = UiDpi.P(r);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84 && WindowState == FormWindowState.Normal) // WM_NCHITTEST
            {
                long lp = m.LParam.ToInt64();
                int sx = (short)(lp & 0xFFFF), sy = (short)((lp >> 16) & 0xFFFF);
                Point pt = PointToClient(new Point(sx, sy));
                int edge = UiDpi.Px(6);
                bool left = pt.X < edge, right = pt.X >= ClientSize.Width - edge, top = pt.Y < edge, bottom = pt.Y >= ClientSize.Height - edge;
                if (left || right || top || bottom)
                {
                    int hit = top ? (left ? 13 : (right ? 14 : 12)) : bottom ? (left ? 16 : (right ? 17 : 15)) : (left ? 10 : 11);
                    m.Result = (IntPtr)hit; return;
                }
            }
            base.WndProc(ref m);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (paletteOpen && keyData == Keys.Escape)
            {
                HidePalette();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!allowClose)
            {
                foreach (TabItem t in tabs.ToList())
                {
                    OfficeWebDocumentView ow = t.View as OfficeWebDocumentView;
                    if (ow != null) ow.SyncDirtyFromPage();
                }
                foreach (TabItem t in tabs.ToList())
                {
                    if (!t.IsDirty) continue;
                    SelectTab(t);
                    DialogResult dr = MessageBox.Show(this, "「" + t.DisplayTitle + "」有未保存的修改。\n\n是否先保存？", "FileMeow", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
                    if (dr == DialogResult.Cancel) { e.Cancel = true; return; }
                    if (dr == DialogResult.Yes && !SaveTab(t)) { e.Cancel = true; return; }
                }
            }
            base.OnFormClosing(e);
        }

        private void OnMainFormClosing(object sender, FormClosingEventArgs e) { if (!e.Cancel) SaveSessionState(); }
        private void OnMainFormClosed(object sender, FormClosedEventArgs e)
        {
            if (watchingFormClosed) return;
            watchingFormClosed = true;
            clock.Stop(); watchTimer.Stop();
            try { Application.RemoveMessageFilter(this); } catch { }
            Palette.Changed -= OnPaletteChanged;
            if (searchCts != null) { try { searchCts.Cancel(); } catch { } }
            foreach (FileSystemWatcher w in watchers.Values) { try { w.EnableRaisingEvents = false; w.Dispose(); } catch { } }
            watchers.Clear();
            try { OfficeEditHost.Shutdown(); } catch { }
            try { OfficeWebHost.Shutdown(); } catch { }
        }

        private void OnMainFormShown(object sender, EventArgs e)
        {
            if (initialized) return; initialized = true;
            try { Application.AddMessageFilter(this); } catch { }
            RestoreStartup();
            UpdateMemory(); UpdateStatus();
        }

        private void RestoreStartup()
        {
            string activeSaved;
            List<string> restored = Store.LoadRestorableSession(AppStore.NowMs(), out activeSaved);
            bool opened = false;
            foreach (string p in restored)
            {
                if (!File.Exists(p)) continue;
                OpenFiles(new string[] { p }, false, false);
                opened = true;
            }
            if (opened && !string.IsNullOrEmpty(activeSaved))
            {
                TabItem t = tabs.FirstOrDefault(delegate(TabItem x) { return PathsEqual(x.Path, activeSaved); });
                if (t != null) SelectTab(t);
            }
            // Explicit command-line files (e.g. Open With) take precedence.
            List<string> args = new List<string>();
            foreach (string a in startupArgs) { if (!string.IsNullOrEmpty(a) && (File.Exists(a) || Directory.Exists(a))) args.Add(a); }
            if (args.Count > 0) OpenFiles(args.ToArray(), true, true);
            if (tabs.Count == 0) RefreshChrome();
            return;
        }

        private static bool PathsEqual(string a, string b)
        {
            if (a == null || b == null) return false;
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }

        private void UpdateMemory()
        {
            try
            {
                Process proc = Process.GetCurrentProcess(); proc.Refresh();
                long ws = proc.WorkingSet64;
                memoryText = (ws / 1048576.0).ToString("0.0") + " MB";
                if (sidebar != null && sidebarVisible && sidebarMode == SidebarMode.Settings)
                {
                    sidebar.HostingSettings = Store.Settings.Clone();
                    sidebar.SetSettingsMemory(memoryText);
                }
            }
            catch { }
        }

        private void UpdateStatus()
        {
            if (statusBar == null) return;
            Palette p = Palette.Current; string left; Color tone; string detail = ""; string cursor = "";
            if (active == null || active.View == null)
            {
                left = "就绪"; tone = p.Green; detail = "原生内核  ·  不内置 Chromium / Electron  ·  Office 标签按需使用系统 WebView2";
            }
            else if (active.IsDirty) { left = "未保存"; tone = p.Amber; detail = active.View.StatusDetail; cursor = active.View.CursorDetail; }
            else if (!active.View.CanSave) { left = "只读"; tone = p.TextMuted; detail = active.View.StatusDetail; cursor = active.View.CursorDetail; }
            else { left = "已保存"; tone = p.Green; detail = active.View.StatusDetail; cursor = active.View.CursorDetail; }
            if (statusNote.Length > 0 && DateTime.Now < statusNoteUntil) detail = statusNote + "  ·  " + detail;
            string right = (memoryText.Length > 0 ? memoryText + "  ·  " : "") + tabs.Count + " 个标签  ·  " + AppInfo.Version + " Native";
            statusBar.Set(left, tone, detail, cursor, right);
        }

        private void ShowStatusNote(string text)
        {
            statusNote = text ?? ""; statusNoteUntil = DateTime.Now.AddSeconds(5); UpdateStatus();
        }

        private void RefreshChrome()
        {
            if (topBar == null) return;
            rail.ActiveMode = sidebarMode; rail.SidebarVisible = sidebarVisible; rail.Invalidate();
            tabStrip.Tabs = new List<TabItem>(tabs); tabStrip.ActiveTab = active; tabStrip.Rebuild(); tabStrip.Invalidate();
            BuildBarButtons();
            welcome.Visible = tabs.Count == 0;
            if (welcome.Visible) welcome.RefreshData();
            if (active != null && active.View != null) active.View.Visible = true;
            Text = (active != null && active.IsDirty ? "● " : "") + (active != null ? active.DisplayTitle + " — " : "") + "FileMeow";
            LayoutChildren(); NativeMethods.ApplyScrollbars(this); UpdateStatus();
        }

        private void BuildBarButtons()
        {
            List<BarButton> modes = new List<BarButton>();
            List<BarButton> actions = new List<BarButton>();
            pathBar.PathText = active == null ? "" : (active.Path ?? "未保存的文档 · 按 Ctrl+S 选择保存位置");
            if (active != null && active.View != null)
            {
                DocumentView v = active.View;
                List<ModeOption> mv = v.GetModes();
                if (mv != null) foreach (ModeOption m in mv) modes.Add(new BarButton(m.Key, m.Label, "", m.Key == v.ActiveMode, true));
                if (v is TextDocumentView && v.SupportsFindReplace) actions.Add(new BarButton("find", "查找", "find", false, true));
                if (v is ImageView)
                {
                    actions.Add(new BarButton("zoomfit", "适应", "zoomfit", false, true));
                    actions.Add(new BarButton("zoom1", "原始", "zoom1", false, true));
                }
                bool fav = active.Path != null && Store.IsBookmark(active.Path);
                actions.Add(new BarButton("external", "外部打开", "external", false, active.Path != null && File.Exists(active.Path)));
                actions.Add(new BarButton("favorite", fav ? "已收藏" : "收藏", fav ? "favorite-on" : "favorite", fav, active.Path != null));
                actions.Add(new BarButton("refresh", "刷新", "refresh", false, active.Path != null));
                actions.Add(new BarButton("save", "保存", "save", false, v.CanSave && (v.IsDirty || active.Path == null)));
            }
            pathBar.ModeButtons = modes; pathBar.ActionButtons = actions; pathBar.Invalidate();
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (!initialized || IsDisposed) return false;
            // A palette is a modal-feeling overlay. Esc must close it no matter
            // which child currently owns focus, and a click on the underlying
            // native UI should dismiss it instead of leaving it stuck on screen.
            if (paletteOpen && (m.Msg == 0x0100 || m.Msg == 0x0104))
            {
                Keys paletteKey = (Keys)((int)m.WParam & (int)Keys.KeyCode);
                if (paletteKey == Keys.Escape) { HidePalette(); return true; }
            }
            if (paletteOpen && (m.Msg == 0x0201 || m.Msg == 0x0204 || m.Msg == 0x0207))
            {
                Control target = Control.FromHandle(m.HWnd);
                Control p = target;
                while (p != null && p != palette) p = p.Parent;
                if (p == null) HidePalette();
                return false;
            }
            if (m.Msg != 0x100 && m.Msg != 0x104) return false;
            if (Form.ActiveForm != this) return false;
            Keys key = (Keys)((int)m.WParam & (int)Keys.KeyCode);
            Keys mod = Control.ModifierKeys;
            bool ctrl = (mod & Keys.Control) == Keys.Control;
            bool shift = (mod & Keys.Shift) == Keys.Shift;
            bool alt = (mod & Keys.Alt) == Keys.Alt;
            if (!ctrl) return false;
            if (HandleShortcut(key, shift, alt)) return true;
            return false;
        }

        private bool HandleShortcut(Keys key, bool shift, bool alt)
        {
            if (alt) return false;
            if (key == Keys.O && !shift) { ShowOpenFileDialog(); return true; }
            if (key == Keys.S && !shift) { SaveActive(); return true; }
            if (key == Keys.S && shift) { SaveActiveAs(); return true; }
            if (key == Keys.W) { CloseActiveTab(); return true; }
            if (key == Keys.P && !shift) { OpenPalette("open"); return true; }
            if (key == Keys.P && shift) { OpenPalette("commands"); return true; }
            if (key == Keys.B && !shift) { ToggleSidebar(SidebarMode.Explorer); return true; }
            if (key == Keys.E && shift) { ShowSidebar(SidebarMode.Explorer); return true; }
            if (key == Keys.F && shift) { ShowSidebar(SidebarMode.Search); return true; }
            if (key == Keys.F && !shift) { ShowFind(false); return true; }
            if (key == Keys.H) { ShowFind(true); return true; }
            if (key == Keys.O && shift) { ShowSidebar(SidebarMode.Outline); return true; }
            if (key == Keys.L && shift) { ToggleTheme(); return true; }
            if (key == Keys.N && !shift) { NewUntitled(FileKind.Text); return true; }
            if (key == Keys.Tab) { CycleTab(shift ? -1 : 1); return true; }
            if (key == Keys.D && shift) { ToggleSplitMode(); return true; }
            if (key == Keys.Oemtilde || key == Keys.Oem3) { return false; }
            int n = -1;
            if (key >= Keys.D1 && key <= Keys.D9) n = key - Keys.D1;
            else if (key >= Keys.D0 && key <= Keys.D9) n = key - Keys.D0 - 1;
            else if (key >= Keys.NumPad1 && key <= Keys.NumPad9) n = key - Keys.NumPad1;
            if (n >= 0 && !shift && !alt) { if (n < tabs.Count) SelectTab(tabs[n]); return true; }
            return false;
        }

        private void RestoreStartupDummy() { }
    }
}
