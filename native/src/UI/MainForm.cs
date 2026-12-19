using System;
using System.Collections.Generic;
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
        private string statusNote = "";
        private DateTime statusNoteUntil = DateTime.MinValue;
        private int untitledCounter = 0;
        private bool initialized = false;
        private bool allowClose = false;
        private bool sidebarVisible = false;
        private SidebarMode sidebarMode = SidebarMode.Explorer;
        private int sidebarWidth = 280;
        private double splitRatio = 0.46;

        private DoubleBufferedPanel surface, contentHost;
        private TopBar topBar;
        private ActivityRail rail;
        private SidebarView sidebar;
        private PaneGrip sidebarGrip;
        private TabStrip tabStrip;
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
            Store.LoadLayoutState(out sidebarWidth, out splitRatio);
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
                UpdateStatus();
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
            Padding = new Padding(0);
            BackColor = Palette.Current.Bg;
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
            sidebarGrip = new PaneGrip();
            sidebarGrip.PanelTone = true;
            sidebarGrip.Visible = false;
            sidebarGrip.Moved += delegate(int delta) { SetSidebarWidth(sidebarWidth + delta); };
            sidebarGrip.DragCompleted += delegate { SaveSessionState(); };
            sidebarGrip.ResetRequested += delegate { SetSidebarWidth(280); SaveSessionState(); };
            surface.Controls.Add(sidebarGrip);
            tabStrip = new TabStrip(); tabStrip.TabSelected += OnTabSelected; tabStrip.TabCloseRequested += OnTabCloseRequested;
            tabStrip.ModeClicked += OnModeClicked; tabStrip.FavoriteClicked += ToggleFavoriteActive;
            tabStrip.PrintClicked += PrintActive;
            tabStrip.ContextRequested += OnTabContextRequested; surface.Controls.Add(tabStrip);
            contentHost = new DoubleBufferedPanel(); contentHost.BackColor = p.Bg; contentHost.Resize += delegate { FitContentViews(); }; surface.Controls.Add(contentHost);
            statusBar = new StatusBar(); surface.Controls.Add(statusBar);
            statusBar.PathClicked += delegate { if (active != null && active.Path != null && ClipboardUtil.TrySetText(active.Path)) ShowStatusNote("已复制完整路径"); };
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
            BackColor = p.Bg; surface.BackColor = p.Bg; contentHost.BackColor = p.Bg;
            ApplyWindowChrome(); NativeMethods.ApplyScrollbars(this); Invalidate(true); LayoutChildren(); UpdateStatus();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Padding.Left != 0) Padding = new Padding(0);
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
            const int topH = 44, railW = 46, statusH = 25;
            topBar.Bounds = new Rectangle(0, 0, w, topH);
            statusBar.Bounds = new Rectangle(0, h - statusH, w, statusH);
            int bodyH = Math.Max(0, h - topH - statusH);
            rail.Bounds = new Rectangle(0, topH, railW, bodyH);
            if (sidebarVisible)
            {
                sidebar.Visible = true;
                sidebar.Bounds = new Rectangle(railW, topH, sidebarWidth, bodyH);
                sidebarGrip.Visible = true;
                sidebarGrip.Bounds = new Rectangle(railW + sidebarWidth - 4, topH, 8, bodyH);
                sidebarGrip.BringToFront();
            }
            else { sidebar.Visible = false; sidebarGrip.Visible = false; }
            int cx = railW + (sidebarVisible ? sidebarWidth : 0); int cw = Math.Max(0, w - cx);
            int tabH = tabs.Count > 0 ? 33 : 0;
            tabStrip.Visible = tabH > 0; tabStrip.Bounds = new Rectangle(cx, topH, cw, tabH);
            contentHost.Bounds = new Rectangle(cx, topH + tabH, cw, Math.Max(0, bodyH - tabH));
            FitContentViews();
            if (paletteOpen)
            {
                int pw = Math.Min(720, Math.Max(320, surface.Width - 80));
                int ph = Math.Min(460, Math.Max(220, surface.Height - 110));
                palette.Bounds = new Rectangle((surface.Width - pw) / 2, Math.Max(68, surface.Height / 7), pw, ph);
            }
        }

        internal double SplitRatio
        {
            get { return splitRatio; }
            set { splitRatio = Math.Max(0.2, Math.Min(0.8, value)); }
        }
        private void SetSidebarWidth(int width)
        {
            int next = Math.Max(190, Math.Min(560, width));
            if (next == sidebarWidth) return;
            sidebarWidth = next;
            LayoutChildren();
        }
        internal int TestSidebarWidth { get { return sidebarWidth; } }
        internal double TestSplitRatio { get { return splitRatio; } }
        internal void TestDragSidebar(int delta) { SetSidebarWidth(sidebarWidth + delta); }
        internal void SavePaneLayout() { SaveSessionState(); }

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
            if (!paletteOpen && keyData == Keys.F5)
            {
                RefreshActive();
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
            UpdateStatus();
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

        private void UpdateStatus()
        {
            if (statusBar == null) return;
            Palette p = Palette.Current; string left; Color tone; string detail = ""; string cursor = "";
            if (active == null || active.View == null)
            {
                left = "FileMeow"; tone = p.TextDim; detail = "原生内核  ·  不内置 Chromium / Electron";
            }
            else
            {
                left = active.Path ?? active.DisplayTitle;
                tone = active.IsDirty ? p.Amber : p.Green;
                detail = active.View.StatusDetail; cursor = active.View.CursorDetail;
                if (active.IsDirty) detail = "未保存  ·  " + detail;
                else if (!active.View.CanSave) detail = "只读  ·  " + detail;
                string size = ActiveFileSizeText();
                if (size.Length > 0) detail = size + "  ·  " + detail;
            }
            if (statusNote.Length > 0 && DateTime.Now < statusNoteUntil) detail = statusNote + "  ·  " + detail;
            string right = tabs.Count + " 个标签  ·  " + AppInfo.Version + " Native";
            statusBar.Set(left, tone, detail, cursor, right);
        }

        /// <summary>Actual size of the active file (or the text in a new unsaved buffer), never process memory.</summary>
        private string ActiveFileSizeText()
        {
            if (active == null || active.View == null) return "";
            try
            {
                if (!string.IsNullOrEmpty(active.Path) && File.Exists(active.Path))
                    return UiDraw.FormatBytes(new FileInfo(active.Path).Length);
                TextDocumentView text = active.View as TextDocumentView;
                if (text != null) return UiDraw.FormatBytes(Encoding.UTF8.GetByteCount(text.PlainText ?? ""));
            }
            catch { }
            return "";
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
            TextDocumentView tv = active == null ? null : active.View as TextDocumentView;
            PdfDocumentView pdf = active == null ? null : active.View as PdfDocumentView;
            tabStrip.SetPdfView(pdf);
            if (tv != null && active.Kind == FileKind.Markdown)
            {
                List<ModeOption> mv = tv.GetModes();
                if (mv != null) foreach (ModeOption m in mv) modes.Add(new BarButton(m.Key, m.Label, "", m.Key == tv.ActiveMode, true));
            }
            tabStrip.ModeButtons = modes;
            tabStrip.Favorite = active != null && active.Path != null && Store.IsBookmark(active.Path);
            tabStrip.FavoriteEnabled = active != null && active.Path != null;
            tabStrip.PrintEnabled = CanPrintActive();
            tabStrip.Rebuild(); tabStrip.Invalidate();
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (!initialized || IsDisposed) return false;
            // The borderless shell has no padding. Controls such as Scintilla,
            // PDFium and WebView2 cover the outer pixels, so their WM_NCHITTEST
            // never reaches the form. Catch the mouse-down here (all of them
            // deliver posted mouse messages through this thread's message loop)
            // and hand it to Windows' native non-client resize loop.
            if (m.Msg == 0x0201 && !paletteOpen)
            {
                int resizeHit = NativeMethods.ResizeHitFromCursor(this);
                if (resizeHit != 0)
                {
                    NativeMethods.ReleaseCapture();
                    NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, (IntPtr)resizeHit, IntPtr.Zero);
                    return true;
                }
            }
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
            if (alt)
            {
                if (key == Keys.P && !shift) { PrintActive(); return true; }
                return false;
            }
            if (key == Keys.O && !shift) { ShowOpenFileDialog(); return true; }
            if (key == Keys.S && !shift) { SaveActive(); return true; }
            if (key == Keys.S && shift)
            {
                TextDocumentView source = active == null ? null : active.View as TextDocumentView;
                if (source != null) { source.SetMode("source"); BuildBarButtons(); UpdateStatus(); }
                return true;
            }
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
            if (key == Keys.N && !shift) { OnNewRequested(); return true; }
            if (key == Keys.Tab) { CycleTab(shift ? -1 : 1); return true; }
            if (key == Keys.D && shift) { ToggleSplitMode(); return true; }
            if (key == Keys.V && shift)
            {
                TextDocumentView tv = active == null ? null : active.View as TextDocumentView;
                if (tv != null && active.Kind == FileKind.Markdown) { tv.SetMode(tv.ActiveMode == "preview" ? "source" : "preview"); BuildBarButtons(); UpdateStatus(); }
                return true;
            }
            if (key == Keys.R && !shift) { RefreshActive(); return true; }
            if (key == Keys.C && shift)
            {
                if (active != null && active.Path != null && ClipboardUtil.TrySetText(active.Path)) ShowStatusNote("已复制完整路径");
                return true;
            }
            if (key == Keys.Oemtilde || key == Keys.Oem3) { return false; }
            int n = -1;
            if (key >= Keys.D1 && key <= Keys.D9) n = key - Keys.D1;
            else if (key >= Keys.D0 && key <= Keys.D9) n = key - Keys.D0 - 1;
            else if (key >= Keys.NumPad1 && key <= Keys.NumPad9) n = key - Keys.NumPad1;
            if (n >= 0 && !shift && !alt) { if (n < tabs.Count) SelectTab(tabs[n]); return true; }
            return false;
        }

        internal bool HandlePreviewShortcut(Keys key, bool shift)
        {
            return HandleShortcut(key, shift, false);
        }

        internal bool HandlePreviewShortcut(Keys key, bool shift, bool alt)
        {
            return HandleShortcut(key, shift, alt);
        }

        private void RestoreStartupDummy() { }
    }
}
