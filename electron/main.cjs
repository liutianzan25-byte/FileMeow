const { app, BrowserWindow, ipcMain, Menu, shell, dialog, screen, webContents, net, protocol } = require('electron');
// The bundled Office hosts are a large prebuilt Apache-2.0 runtime that is not
// checked into the source repository (see README). Keep the rest of the app
// usable when it has not been downloaded yet.
let officeHosts = null;
try { officeHosts = require('./office-hosts.cjs'); } catch (err) {
  console.warn('[filemeow] Office runtime missing:', (err && err.message) || err);
}
const path = require('node:path');
const fs = require('node:fs');
const fsp = require('node:fs/promises');
const { spawn } = require('node:child_process');
const { pathToFileURL } = require('node:url');

const ROOT = path.resolve(__dirname, '..');
const USER_DATA = process.env.PEEK_USER_DATA_DIR || path.join(ROOT, 'userdata');
app.setPath('userData', USER_DATA);
app.setPath('sessionData', USER_DATA);
app.setName('FileMeow');

// Settings → 内存 can ask the main and renderer processes for a real collection
// cycle; without this flag `gc` is undefined and releasing memory would only be
// a hint to Chromium. Must be set before the app is ready.
app.commandLine.appendSwitch('js-flags', '--expose-gc');

// A slide show's audience window is opened by the Office host on
// genoffice-app://slides/index.html?mode=audience. FileMeow loads the editor
// renderers straight from disk, so nothing answers that scheme until
// registerOfficeRendererScheme() maps it back onto office/renderer. The
// privileges must be declared before the app is ready.
protocol.registerSchemesAsPrivileged([
  { scheme: 'genoffice-app', privileges: { standard: true, secure: true, supportFetchAPI: true, corsEnabled: true } },
]);

// ---------------------------------------------------------------- app state
// FileMeow used to own a single `win` global. Tearing a tab out creates extra
// BrowserWindows, so every window lives in this set and commands always target
// the focused window (or the IPC sender) instead of "the" window.
const windows = new Set();
const detachedWindows = new WeakSet();
const officeGuests = new Set();
// webContents.id -> geometry used to grow a freshly torn-off window.
const detachedReveals = new Map();
let mainWindowCreation = null;
let lastFocusedWindow = null;
let serverHandle = null;
let backendUrlPromise = null;
let officeHostsInitialized = false;
let officeTheme = 'dark';
const officeDocTheme = 'follow';

// ---------------------------------------------------------------- quiet office
// Native dialogs the embedded editors raise that FileMeow deliberately answers
// itself.  Recovery copies are created by the editors' auto-save; FileMeow's
// contract is "unsaved edits stay in the editor until the app is closed", so a
// stale recovery copy is simply discarded.  An explicit save wins over an
// external modification (the user pressed Ctrl+S / 保存), so the external-change
// confirmation is skipped and the normal save proceeds.
const RECOVERY_DIALOG_MESSAGES = new Set([
  '发现自动恢复版本', '發現自動復原版本', '自動回復バージョンがあります',
  'Recovered version found', 'Version récupérée trouvée', 'Wiederhergestellte Version gefunden',
]);
const EXTERNAL_MODIFIED_DIALOG_MESSAGES = new Set([
  '文件已被其他程序修改。', '檔案已被其他程式修改。', 'このファイルは別のプログラムによって変更されています。',
  'The file has been modified by another program.',
]);

function isRecoveryDialog(options) {
  const message = String(options && options.message ? options.message : '');
  if (!message) return false;
  if (RECOVERY_DIALOG_MESSAGES.has(message)) return true;
  return /自动恢复|自動回復|自動復原|Recovered version|récupérée|Wiederhergestellte Version/i.test(message);
}

function isExternalModifiedDialog(options) {
  const message = String(options && options.message ? options.message : '');
  if (!message) return false;
  if (EXTERNAL_MODIFIED_DIALOG_MESSAGES.has(message)) return true;
  return /其他程序修改|其他程式修改|modified by another program|別のプログラムによって変更/i.test(message);
}

function installNoPopupDialogs() {
  if (dialog.__filemeowGuarded) return;
  const originalAsync = dialog.showMessageBox.bind(dialog);
  const originalSync = typeof dialog.showMessageBoxSync === 'function' ? dialog.showMessageBoxSync.bind(dialog) : null;
  const optionsOf = (args) => (args.length >= 2 && args[1] && typeof args[1] === 'object' ? args[1] : args[0]);
  const patched = async (...args) => {
    const options = optionsOf(args);
    if (options && typeof options === 'object') {
      if (isRecoveryDialog(options)) { closeLog('dialog:recovery-suppressed', JSON.stringify(options.message)); return { response: 1, checkboxChecked: false }; }
      if (isExternalModifiedDialog(options)) { closeLog('dialog:external-suppressed', JSON.stringify(options.message)); return { response: 0, checkboxChecked: false }; }
      closeLog('dialog:pass', JSON.stringify(options.message));
    }
    return originalAsync(...args);
  };
  try {
    dialog.showMessageBox = patched;
    dialog.__filemeowGuarded = true;
  } catch { /* very old Electron: fall through to the sync patch only */ }
  closeLog('dialog:patched', dialog.showMessageBox === patched, dialog.__filemeowGuarded === true);
  if (originalSync) {
    try {
      dialog.showMessageBoxSync = (...args) => {
        const options = optionsOf(args);
        if (options && typeof options === 'object') {
          if (isRecoveryDialog(options)) return 1;
          if (isExternalModifiedDialog(options)) return 0;
        }
        return originalSync(...args);
      };
    } catch { /* ignore */ }
  }
}

function purgeStaleRecoveryCopies() {
  for (const name of ['docs-autosave', 'slides-autosave', 'sheets-autosave']) {
    try { fs.rmSync(path.join(USER_DATA, name), { recursive: true, force: true }); } catch { /* locked/missing */ }
  }
}

// The editors' auto-save currently writes crash-recovery copies.  FileMeow's
// policy is: unsaved edits stay in memory, the close prompt decides their fate,
// and a crash never produces a restore dialog on the next start.  Disable the
// recovery writers after the office hosts registered their IPC handlers.
let officeQuietHandlersInstalled = false;
function installOfficeQuietHandlers() {
  if (officeQuietHandlersInstalled) return;
  officeQuietHandlersInstalled = true;
  for (const channel of ['docs:write-recovery', 'workbook:write-recovery']) {
    try { ipcMain.removeHandler(channel); } catch { /* not registered yet */ }
    try { ipcMain.handle(channel, () => ({ ok: true })); } catch { /* ignore */ }
  }
}

// Run before any window/editor exists (module load happens well before ready).
installNoPopupDialogs();
purgeStaleRecoveryCopies();

// Torn-off window size: 1100x760 constrained to the display work area.
const DETACH_WIDTH = 1100;
const DETACH_HEIGHT = 760;
const DETACH_ANIM_MS = 260;

// Smallest usable FileMeow window. The titlebar adapts down to this width
// (brand tag removed, search box flexible/shortened), so the app can be docked
// beside another window instead of being stuck at a wide minimum.
const MAIN_MIN_WIDTH = 600;
const MAIN_MIN_HEIGHT = 520;

// New blank files: the same templates Explorer's "New" menu copies. The Office
// ones are real minimal documents; Markdown/text are created empty.
const NEW_FILE_SPECS = {
  docx: { label: 'Word 文档', ext: 'docx', template: 'blank.docx', filter: 'Word 文档', defaultName: '未命名.docx' },
  xlsx: { label: 'Excel 表格', ext: 'xlsx', template: 'blank.xlsx', filter: 'Excel 表格', defaultName: '未命名.xlsx' },
  pptx: { label: 'PowerPoint 演示文稿', ext: 'pptx', template: 'blank.pptx', filter: 'PowerPoint 演示文稿', defaultName: '未命名.pptx' },
  md: { label: 'Markdown 文件', ext: 'md', template: null, filter: 'Markdown 文件', defaultName: '未命名.md' },
  txt: { label: '文本文件', ext: 'txt', template: null, filter: '文本文件', defaultName: '未命名.txt' },
};
let lastNewFileDir = null;

// Print preview window: a small visible window that loads /print.html (or the
// HTML preview URL), waits until the renderer reports ready, then shows the
// native print dialog. A visible parent is required, otherwise Windows opens
// the dialog behind the app's windows.
const PRINT_MAX_HTML_CHARS = 80 * 1024 * 1024;

// ---------------------------------------------------------------- close flow
// Closing the app (or one tab) must never silently drop document edits.  The
// main process drives the whole flow: the shell saves/abandons its own text
// tabs first, then each live Office editor is asked whether it is dirty and —
// if so — gets the native 保存 / 不保存 / 取消 prompt.
const closeReplyWaiters = new Map();
const pendingOfficeEdits = new Map(); // sheets guest id -> pending edit count

function closeLog(...args) {
  if (!process.env.PEEK_CLOSE_DEBUG) return;
  try {
    fs.appendFileSync(path.join(ROOT, 'artifacts', 'close-debug.log'), `${new Date().toISOString()} ${args.join(' ')}\n`);
  } catch { /* ignore */ }
}

function waitForCloseReply(key, timeoutMs) {
  return new Promise((resolve) => {
    const timer = setTimeout(() => {
      const waiter = closeReplyWaiters.get(key);
      if (waiter && waiter.timer === timer) closeReplyWaiters.delete(key);
      resolve(null);
    }, timeoutMs);
    closeReplyWaiters.set(key, {
      timer,
      resolve: (value) => { clearTimeout(timer); closeReplyWaiters.delete(key); resolve(value); },
    });
  });
}

function settleCloseReply(key, value) {
  closeLog('reply', key, JSON.stringify(value));
  const waiter = closeReplyWaiters.get(key);
  if (waiter) waiter.resolve(value);
}

ipcMain.on('peek:close-result', (event, ok) => settleCloseReply(`renderer:${event.sender.id}`, ok === true));
ipcMain.on('docs:close-check-result', (event, state) => settleCloseReply(`word-check:${event.sender.id}`, state));
ipcMain.on('docs:close-save-result', (event, ok) => settleCloseReply(`word-save:${event.sender.id}`, ok === true));
ipcMain.on('slides:close-save-result', (event, ok) => settleCloseReply(`slides-save:${event.sender.id}`, ok === true));
ipcMain.on('workbook:close-save-result', (event, ok) => settleCloseReply(`sheets-save:${event.sender.id}`, ok === true));
ipcMain.on('workbook:pending-edits', (event, count) => {
  const n = Number(count);
  pendingOfficeEdits.set(event.sender.id, Number.isFinite(n) && n > 0 ? n : 0);
});

function officeGuestKind(guest) {
  const url = guest.getURL() || '';
  if (url.includes('/word.html')) return 'word';
  if (url.includes('/slides.html')) return 'slides';
  if (url.includes('/sheets.html')) return 'sheets';
  return null;
}

function officeGuestPath(guest) {
  try { return new URL(guest.getURL()).searchParams.get('file') || ''; } catch { return ''; }
}

function officeGuestTabId(guest) {
  try { return new URL(guest.getURL()).searchParams.get('peekTab') || ''; } catch { return ''; }
}

// Word only exposes its dirty flag through the same request/response channel the
// close prompt uses.  Keep one probe in flight per guest so a background poll
// can never swallow the reply the close flow is waiting for.
//
// The editor's own "modified" flag is monotonic: Ctrl+Z back to the saved text
// never clears it, which left the amber tab dot on after an undo.  The guest
// also publishes a document signature (`__fpDocHash`); whenever the engine says
// "clean" we remember that signature, and a later "dirty" that matches it is
// really clean (undo back to the saved version).
function wordGuestHash(guest) {
  try {
    return guest.executeJavaScript('window.__fpDocHash ? window.__fpDocHash() : null', true).catch(() => null);
  } catch {
    return Promise.resolve(null);
  }
}

function wordGuestDirty(guest) {
  if (guest.__peekWordDirty) return guest.__peekWordDirty;
  const reply = waitForCloseReply(`word-check:${guest.id}`, 3000);
  const hashPromise = wordGuestHash(guest);
  guest.__peekWordDirty = (async () => {
    try { guest.send('docs:close-check'); } catch { return false; }
    const [state, hash] = await Promise.all([reply, hashPromise]);
    closeLog('dirty:word-result', guest.id, JSON.stringify(state), String(hash));
    const engineDirty = !!(state && state.dirty);
    if (hash) {
      if (!engineDirty) guest.__fpWordSavedHash = hash;
      else if (guest.__fpWordSavedHash && guest.__fpWordSavedHash === hash) return false;
    }
    return engineDirty;
  })().finally(() => { guest.__peekWordDirty = null; });
  return guest.__peekWordDirty;
}

function slidesGuestDirty(guest) {
  if (guest.__peekSlidesDirty) return guest.__peekSlidesDirty;
  guest.__peekSlidesDirty = (async () => {
    try {
      const result = await Promise.race([
        guest.executeJavaScript('(window.slidesApi && window.slidesApi.isDirty) ? window.slidesApi.isDirty() : false', true),
        new Promise((resolve) => setTimeout(() => resolve(false), 2500)),
      ]);
      return result === true;
    } catch { return false; }
  })().finally(() => { guest.__peekSlidesDirty = null; });
  return guest.__peekSlidesDirty;
}

function guestDocHash(guest) {
  try {
    return guest.executeJavaScript('window.__fpDocHash ? window.__fpDocHash() : null', true).catch(() => null);
  } catch {
    return Promise.resolve(null);
  }
}

// Sheets: the edit journal counter is sticky (it never drops back when an edit
// is undone), so the unsaved dot used to stay on after Ctrl+Z. The guest keeps
// a revision counter (bumped by every Univer command) and a workbook signature
// that ignores conditional-formatting resources (those are injected by FileMeow
// at load and must not count as an edit). Dirty = signature differs from the
// last saved one.
function sheetsGuestDirty(guest) {
  if (guest.__peekSheetsDirty) return guest.__peekSheetsDirty;
  guest.__peekSheetsDirty = (async () => {
    const pending = (pendingOfficeEdits.get(guest.id) || 0) > 0;
    let rev = null;
    try {
      rev = await guest.executeJavaScript('window.__fpRev ? window.__fpRev() : null', true);
    } catch { rev = null; }
    if (!guest.__fpSheetsSavedHash) {
      // Wait for the signature to settle: the first poll can run before the
      // workbook has finished importing (a blank snapshot), and committing that
      // as "saved" would mark the freshly opened file dirty.
      const hash = await guestDocHash(guest);
      if (hash && hash === guest.__fpSheetsCandidateHash) {
        guest.__fpSheetsSavedHash = hash;
        guest.__fpSheetsRev = rev;
      } else {
        guest.__fpSheetsCandidateHash = hash;
      }
      return false;
    }
    if (!pending && rev !== null && rev === guest.__fpSheetsRev) return guest.__fpLastSheetsDirty === true;
    const hash = await guestDocHash(guest);
    guest.__fpSheetsRev = rev;
    const dirty = !!hash && hash !== guest.__fpSheetsSavedHash;
    guest.__fpLastSheetsDirty = dirty;
    return dirty;
  })().finally(() => { guest.__peekSheetsDirty = null; });
  return guest.__peekSheetsDirty;
}

async function officeGuestDirty(guest) {
  const kind = officeGuestKind(guest);
  closeLog('dirty:start', guest.id, kind);
  if (!kind || guest.isDestroyed()) return false;
  if (kind === 'word') return wordGuestDirty(guest);
  if (kind === 'slides') return slidesGuestDirty(guest);
  if (kind === 'sheets') return sheetsGuestDirty(guest);
  return false;
}

// Polling keeps the tab strip's unsaved dot correct for the embedded editors.
// The editors do not emit a "document changed" event we can subscribe to, and
// their dirty checks are cheap (Word IPC / Slides JS call / Sheets counter), so
// a light poll per live guest is the least invasive way to mirror their state.
function watchOfficeGuestDirty(win, guest) {
  let stopped = false;
  let last = null;
  guest.once('destroyed', () => { stopped = true; });
  const tick = async () => {
    if (stopped || win.isDestroyed() || guest.isDestroyed()) return;
    if (!officeGuestKind(guest)) {
      setTimeout(tick, 1600);
      return;
    }
    let dirty = false;
    try { dirty = await officeGuestDirty(guest); } catch { dirty = false; }
    if (stopped || win.isDestroyed() || guest.isDestroyed()) return;
    if (dirty !== last) {
      last = dirty;
      const tabId = officeGuestTabId(guest);
      if (tabId) {
        try { win.webContents.send('peek:office-dirty', { tabId, dirty }); } catch { /* window gone */ }
      }
    }
    if (!stopped) setTimeout(tick, 900);
  };
  guest.once('dom-ready', () => setTimeout(tick, 1400));
}

async function officeGuestSave(guest) {
  const kind = officeGuestKind(guest);
  const spec = {
    word: ['docs:close-save-request', 'word-save'],
    slides: ['slides:close-save-request', 'slides-save'],
    sheets: ['workbook:close-save-request', 'sheets-save'],
  }[kind];
  if (!spec) return false;
  const reply = waitForCloseReply(`${spec[1]}:${guest.id}`, 180000);
  closeLog('save:send', guest.id, spec[0]);
  try { guest.send(spec[0]); } catch (err) { closeLog('save:send-failed', String(err)); return false; }
  const ok = await reply;
  closeLog('save:result', guest.id, String(ok));
  if (kind === 'sheets') {
    pendingOfficeEdits.set(guest.id, 0);
    // The next poll re-reads the saved signature, so undoing back to this state
    // is recognised as clean.
    guest.__fpSheetsSavedHash = null;
    guest.__fpLastSheetsDirty = false;
  }
  return ok === true;
}

async function promptOfficeGuestClose(win, guest) {
  if (!guest || guest.isDestroyed()) return true;
  let dirty = false;
  try { dirty = await officeGuestDirty(guest); } catch { dirty = false; }
  closeLog('prompt', guest.id, 'dirty=' + dirty);
  if (!dirty) return true;
  const file = officeGuestPath(guest);
  const name = file ? path.basename(file) : (guest.getTitle() || '文档');
  let response = 1;
  // Automation hook: the native dialog cannot be clicked from the CDP-driven
  // test harness, so focused verification sets the choice through the env.
  const testChoice = String(process.env.PEEK_CLOSE_TEST_CHOICE || '').toLowerCase();
  closeLog('prompt-choice', JSON.stringify(testChoice));
  if (testChoice) {
    response = testChoice === 'save' ? 0 : testChoice === 'cancel' ? 2 : 1;
  } else {
    try {
      const res = await dialog.showMessageBox(win, {
        type: 'warning',
        title: 'FileMeow',
        message: `“${name}”有未保存的更改。`,
        detail: '关闭前是否保存？',
        buttons: ['保存', '不保存', '取消'],
        defaultId: 0,
        cancelId: 2,
        noLink: true,
      });
      response = res.response;
    } catch { /* fall back to "don't save" */ }
  }
  if (response === 2) return false;
  if (response === 1) return true;
  closeLog('prompt:save-start');
  try {
    const saved = await officeGuestSave(guest);
    closeLog('prompt:save-done', String(saved));
    return saved;
  } catch (err) {
    closeLog('prompt:save-error', String(err && err.stack ? err.stack : err));
    return false;
  }
}

function officeGuestsForWindow(win) {
  const set = win.__peekOfficeGuests;
  if (!set) return [];
  return [...set].filter((guest) => !guest.isDestroyed());
}

async function requestRendererClose(win) {
  const wc = win.webContents;
  if (!wc || wc.isDestroyed() || wc.isLoading()) return true;
  closeLog('renderer-close:send', wc.id);
  const reply = waitForCloseReply(`renderer:${wc.id}`, 120000);
  try { wc.send('peek:close-request'); } catch { return true; }
  const result = await reply;
  closeLog('renderer-close:result', JSON.stringify(result));
  return result !== false;
}

async function runWindowCloseFlow(win) {
  if (win.isDestroyed()) return true;
  closeLog('close-flow:start', win.id);
  if (!(await requestRendererClose(win))) { closeLog('close-flow:renderer-cancelled'); return false; }
  for (const guest of officeGuestsForWindow(win)) {
    closeLog('close-flow:guest', guest.id, officeGuestKind(guest));
    if (!(await promptOfficeGuestClose(win, guest))) { closeLog('close-flow:guest-cancelled'); return false; }
  }
  closeLog('close-flow:allow');
  return true;
}

// Closing a single Office tab from the tab strip asks the same question without
// taking the window down.
ipcMain.handle('peek:close-office-guest', async (event, guestId) => {
  const win = windowForEvent(event);
  const guest = webContents.fromId(Number(guestId));
  if (!win || !guest || guest.isDestroyed() || !officeGuests.has(guest)) return true;
  if (guest.hostWebContents !== win.webContents) return false;
  return await promptOfficeGuestClose(win, guest);
});

function fileSignature(file) {
  try { const s = fs.statSync(file); return `${s.mtimeMs}:${s.size}`; } catch { return ''; }
}

// The renderer saves Office documents through the editor's own fire-and-forget
// save bridge. Watch the file after the save request: only a real write clears
// the sheet pending edits, so a failed save keeps the amber dot visible.
function watchOfficeSaveWrite(guest, file) {
  if (!file) return;
  const before = fileSignature(file);
  const started = Date.now();
  const tick = () => {
    if (guest.isDestroyed()) return;
    if (fileSignature(file) !== before) {
      pendingOfficeEdits.set(guest.id, 0);
      guest.__fpSheetsSavedHash = null;
      guest.__fpLastSheetsDirty = false;
      return;
    }
    if (Date.now() - started > 15000) return;
    setTimeout(tick, 200);
  };
  setTimeout(tick, 200);
}

ipcMain.handle('peek:office-save-ack', async (event, guestId) => {
  const guest = webContents.fromId(Number(guestId));
  if (!guest || guest.isDestroyed()) return false;
  watchOfficeSaveWrite(guest, officeGuestPath(guest));
  return true;
});


// A file path passed on the command line (file association / drag onto icon).
function fileFromArgv(argv) {
  if (!Array.isArray(argv)) return null;
  for (const raw of argv.slice(1)) {
    if (!raw || raw.startsWith('-')) continue;
    const candidate = path.resolve(raw);
    if (candidate === process.execPath) continue;
    try {
      if (fs.statSync(candidate).isFile()) return candidate;
    } catch { /* not a path */ }
  }
  return null;
}

let initialFile = fileFromArgv(process.argv) || process.env.PEEK_OPEN_FILE || null;
let pendingOpenFile = initialFile;

const hasSingleInstanceLock = app.requestSingleInstanceLock();
if (!hasSingleInstanceLock) {
  // Another FileMeow owns the session. Hand the file path to it through the
  // second-instance event and leave without creating a window/backend.
  app.quit();
} else {
  app.on('second-instance', (_event, argv) => {
    const file = fileFromArgv(argv);
    const target = focusedWindow();
    if (!target) {
      // Startup race: the first window is still being created. Remember the
      // file so its renderer picks it up through peek:take-open-file.
      if (file) pendingOpenFile = file;
      ensureMainWindow();
      return;
    }
    if (target.isMinimized()) target.restore();
    target.focus();
    if (file) {
      if (target.webContents && !target.webContents.isLoading()) {
        target.webContents.send('peek:open-path', file);
      } else {
        pendingOpenFile = file;
      }
    }
  });
}

// ---------------------------------------------------------------- windows
function trackWindow(win, { detached }) {
  windows.add(win);
  if (detached) detachedWindows.add(win);
  win.on('focus', () => { lastFocusedWindow = win; });
  win.on('closed', () => {
    windows.delete(win);
    if (lastFocusedWindow === win) lastFocusedWindow = [...windows].pop() || null;
  });
}

function focusedWindow() {
  const focused = BrowserWindow.getFocusedWindow();
  if (focused && windows.has(focused)) return focused;
  if (lastFocusedWindow && !lastFocusedWindow.isDestroyed()) return lastFocusedWindow;
  return windows.values().next().value || null;
}

// IPC handlers must act on the window that sent the message; menu commands act
// on whichever window has focus.
function windowForEvent(event) {
  const fromSender = event && event.sender ? BrowserWindow.fromWebContents(event.sender) : null;
  if (fromSender && windows.has(fromSender)) return fromSender;
  return focusedWindow();
}

function ensureBackend() {
  if (!backendUrlPromise) {
    backendUrlPromise = startBackend().catch((err) => {
      backendUrlPromise = null;
      throw err;
    });
  }
  return backendUrlPromise;
}

async function startBackend() {
  const mod = await import(pathToFileURL(path.join(ROOT, 'server', 'index.js')).href);
  serverHandle = await mod.startServer({ port: Number(process.env.PEEK_PORT) || 4799 });
  return serverHandle.url;
}

function commonWindowOptions() {
  return {
    backgroundColor: '#101317',
    show: false,
    frame: false,
    title: 'FileMeow',
    icon: path.join(ROOT, 'public', 'icon.png'),
    webPreferences: {
      preload: path.join(__dirname, 'preload.cjs'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: false,
      spellcheck: false,
      webviewTag: true,
      additionalArguments: ['--peek-office-root=' + ROOT, '--peek-app-version=' + app.getVersion()],
    },
  };
}

// Per-window wiring shared by the main window and torn-off windows.
function configureWindow(win, { detached = false } = {}) {
  trackWindow(win, { detached });
  win.__peekOfficeGuests = new Set();

  win.webContents.on('did-attach-webview', (_event, guest) => {
    officeGuests.add(guest);
    win.__peekOfficeGuests.add(guest);
    const sendTheme = () => {
      try {
        guest.send('app:theme-changed', officeTheme);
        guest.send('app:document-theme-changed', officeDocTheme);
      } catch { /* webview already gone */ }
    };
    guest.on('dom-ready', () => setTimeout(sendTheme, 80));
    guest.once('destroyed', () => {
      officeGuests.delete(guest);
      win.__peekOfficeGuests.delete(guest);
      pendingOfficeEdits.delete(guest.id);
    });
    watchOfficeGuestDirty(win, guest);
    guest.on('before-input-event', (event, input) => {
      if (!(input.control || input.meta) || input.alt || input.shift) return;
      if (String(input.key || '').toLowerCase() !== 's') return;
      event.preventDefault();
      if (!win.isDestroyed()) win.webContents.send('peek:command', 'save');
    });
  });

  win.webContents.setWindowOpenHandler(({ url: target }) => {
    if (/^https?:\/\//i.test(target) && !target.startsWith(win.webContents.getURL())) shell.openExternal(target);
    return { action: 'deny' };
  });

  win.on('maximize', () => { if (!win.isDestroyed()) win.webContents.send('peek:maximized', true); });
  win.on('unmaximize', () => { if (!win.isDestroyed()) win.webContents.send('peek:maximized', false); });

  // Every close goes through the save prompt flow unless the flow itself
  // decided to let it through (win.__peekAllowClose) — including the custom
  // titlebar button, Alt+F4 and the application menu's 退出.
  win.on('close', (event) => {
    if (win.__peekAllowClose) return;
    event.preventDefault();
    closeLog('win-close:intercept', win.id, 'closing=' + !!win.__peekClosing);
    if (win.__peekClosing) return;
    win.__peekClosing = true;
    runWindowCloseFlow(win).then((ok) => {
      win.__peekClosing = false;
      if (!ok || win.isDestroyed()) return;
      win.__peekAllowClose = true;
      win.close();
    }).catch((err) => {
      win.__peekClosing = false;
      console.error('[peek] close flow failed', err);
    });
  });

  if (!detached) win.once('ready-to-show', () => { if (!win.isDestroyed()) win.show(); });
}

// The Office host serves its renderers from genoffice-app://<kind>/…, while
// FileMeow opens the editors with a file:// URL of office/renderer/<kind>.html.
// The audience window of a slide show is created by the host itself, so it
// still asks for the scheme: answer it from the same directory.
const OFFICE_RENDERER_DIR = path.join(ROOT, 'office', 'renderer');
const OFFICE_RENDERER_KINDS = new Set(['slides', 'word', 'sheets']);

function registerOfficeRendererScheme() {
  protocol.handle('genoffice-app', async (request) => {
    if (request.method !== 'GET' && request.method !== 'HEAD') return new Response(null, { status: 405 });
    let url;
    try { url = new URL(request.url); } catch { return new Response(null, { status: 400 }); }
    if (!OFFICE_RENDERER_KINDS.has(url.hostname)) return new Response(null, { status: 404 });
    let rel;
    try {
      rel = url.pathname === '/index.html'
        ? `${url.hostname}.html`
        : decodeURIComponent(url.pathname).replace(/^\/+/, '');
    } catch { return new Response(null, { status: 400 }); }
    const file = path.resolve(OFFICE_RENDERER_DIR, rel);
    if (!file.startsWith(OFFICE_RENDERER_DIR + path.sep)) return new Response(null, { status: 403 });
    if (!fs.existsSync(file) || !fs.statSync(file).isFile()) return new Response(null, { status: 404 });
    return net.fetch(pathToFileURL(file).href);
  });
}

// The bundled office host setup only wires the first window (it short-circuits
// after initialization), so every later window needs its own webview
// activation listener and shell-window attachment.
async function attachOfficeHosts(win) {
  if (!officeHosts || typeof officeHosts.setupOfficeHosts !== 'function') return null;
  const firstWindow = !officeHostsInitialized;
  officeHostsInitialized = true;
  try {
    const hosts = await officeHosts.setupOfficeHosts(win);
    installOfficeQuietHandlers();
    if (!hosts || firstWindow) return hosts;
    for (const host of Object.values(hosts)) host.attachWindow?.(win);
    win.webContents.on('did-attach-webview', (_event, guest) => {
      const activate = () => {
        for (const host of Object.values(hosts)) host.activateContents?.(guest);
      };
      guest.on('dom-ready', activate);
      guest.on('did-navigate', activate);
      guest.on('did-navigate-in-page', activate);
      activate();
    });
    return hosts;
  } catch (err) {
    console.error('office hosts setup failed', err);
    return null;
  }
}

async function loadAppWithRetry(win, url) {
  let lastError = null;
  for (let attempt = 0; attempt < 4; attempt++) {
    try {
      await win.loadURL(url);
      return;
    } catch (err) {
      lastError = err;
      console.error(`[peek] load attempt ${attempt + 1} failed`, err);
      if (attempt < 3) await new Promise((resolve) => setTimeout(resolve, 250 * (attempt + 1)));
    }
  }
  throw lastError;
}

function wireInjectScript(win) {
  if (!process.env.PEEK_INJECT_JS) return;
  win.webContents.on('did-attach-webview', (_event, guest) => {
    const runInject = async () => {
      try {
        await new Promise((resolve) => setTimeout(resolve, 9000));
        const code = fs.readFileSync(process.env.PEEK_INJECT_JS, 'utf8');
        const result = await guest.executeJavaScript(code, true);
        console.log('[inject] result:', JSON.stringify(result));
      } catch (err) {
        console.error('[inject] failed', err);
      }
    };
    guest.on('dom-ready', runInject);
  });
}

async function createMainWindow() {
  const appUrl = await ensureBackend();
  const win = new BrowserWindow({ width: 1440, height: 900, minWidth: MAIN_MIN_WIDTH, minHeight: MAIN_MIN_HEIGHT, ...commonWindowOptions() });
  configureWindow(win);
  wireInjectScript(win);
  await attachOfficeHosts(win);
  await loadAppWithRetry(win, appUrl);
  return win;
}

function ensureMainWindow() {
  if (windows.size) return Promise.resolve(focusedWindow() || [...windows][0]);
  if (!mainWindowCreation) {
    mainWindowCreation = createMainWindow().finally(() => { mainWindowCreation = null; });
  }
  return mainWindowCreation;
}

// ---------------------------------------------------------------- tear-off
function clamp(v, lo, hi) {
  return Math.min(hi, Math.max(lo, v));
}

// Final window bounds put the drop point near the new window's titlebar; the
// start bounds are a small window centred on the drop point so the reveal
// animation visibly grows out of the dragged tab.
function detachedGeometry(point) {
  const display = screen.getDisplayNearestPoint({ x: Math.round(point.x), y: Math.round(point.y) });
  const wa = display.workArea;
  const width = Math.max(720, Math.min(DETACH_WIDTH, wa.width - 48));
  const height = Math.max(520, Math.min(DETACH_HEIGHT, wa.height - 48));
  const target = {
    x: Math.round(clamp(point.x - 150, wa.x + 12, wa.x + wa.width - width - 12)),
    y: Math.round(clamp(point.y - 18, wa.y + 12, wa.y + wa.height - height - 12)),
    width,
    height,
  };
  const startWidth = 300;
  const startHeight = 190;
  const start = {
    x: Math.round(clamp(point.x - 46, wa.x + 8, wa.x + wa.width - startWidth - 8)),
    y: Math.round(clamp(point.y - 26, wa.y + 8, wa.y + wa.height - startHeight - 8)),
    width: startWidth,
    height: startHeight,
  };
  return { target, start };
}

// Grow from the drop point to the final bounds while fading in. The renderer
// calls peekDesktop.detachedReady() once its file is open, so the window is
// never shown white/empty.
function revealDetachedWindow(win) {
  if (!win || win.isDestroyed()) return;
  const meta = detachedReveals.get(win.webContents.id);
  if (!meta || meta.revealing || meta.revealed) return;
  meta.revealing = true;
  const { start, target } = meta;
  const easeOut = (t) => 1 - (1 - t) ** 3;
  const lerp = (a, b, t) => Math.round(a + (b - a) * t);

  win.setBounds(start);
  win.setOpacity(0);
  win.show();
  win.focus();

  const startedAt = Date.now();
  const timer = setInterval(() => {
    if (win.isDestroyed()) { clearInterval(timer); return; }
    const t = Math.min(1, (Date.now() - startedAt) / DETACH_ANIM_MS);
    const e = easeOut(t);
    win.setBounds({
      x: lerp(start.x, target.x, e),
      y: lerp(start.y, target.y, e),
      width: lerp(start.width, target.width, e),
      height: lerp(start.height, target.height, e),
    });
    win.setOpacity(e);
    if (t >= 1) {
      clearInterval(timer);
      meta.revealed = true;
      win.setOpacity(1);
      // The small animation bounds were allowed to fall below the normal
      // minimum; restore the standard minimum once the window is grown.
      win.setMinimumSize(Math.min(MAIN_MIN_WIDTH, target.width), Math.min(MAIN_MIN_HEIGHT, target.height));
    }
  }, 16);
  win.once('closed', () => clearInterval(timer));
}

async function createDetachedWindow(file, point) {
  const appUrl = await ensureBackend();
  const { target, start } = detachedGeometry(point);
  const win = new BrowserWindow({
    x: target.x,
    y: target.y,
    width: target.width,
    height: target.height,
    minWidth: 200,
    minHeight: 120,
    opacity: 0,
    ...commonWindowOptions(),
  });
  detachedWindows.add(win);
  const webContentsId = win.webContents.id;
  detachedReveals.set(webContentsId, { start, target, revealing: false, revealed: false });
  win.once('closed', () => detachedReveals.delete(webContentsId));
  configureWindow(win, { detached: true });
  wireInjectScript(win);
  await attachOfficeHosts(win);

  const url = new URL(appUrl);
  url.searchParams.set('detach', '1');
  url.searchParams.set('file', file);

  // Safety net: if the renderer never reports ready (crash, blocked boot) still
  // surface the window instead of leaving an invisible process behind.
  const fallback = setTimeout(() => revealDetachedWindow(win), 12000);
  win.once('closed', () => clearTimeout(fallback));

  loadAppWithRetry(win, url.href).catch((err) => {
    console.error('[peek] detached window load failed', err);
    if (win.isDestroyed()) return;
    win.setBounds(target);
    win.setOpacity(1);
    win.show();
  });
  return win;
}

ipcMain.handle('peek:detach-tab', async (event, payload) => {
  const source = windowForEvent(event);
  const file = payload && typeof payload.file === 'string' ? path.resolve(payload.file) : '';
  if (!source || !file) return { ok: false, error: 'invalid-request' };
  const px = Number(payload?.point?.x);
  const py = Number(payload?.point?.y);
  const point = { x: Number.isFinite(px) ? px : 320, y: Number.isFinite(py) ? py : 320 };
  try {
    if (!fs.statSync(file).isFile()) return { ok: false, error: 'not-a-file' };
  } catch {
    return { ok: false, error: 'missing-file' };
  }
  try {
    const win = await createDetachedWindow(file, point);
    return { ok: true, id: win.id };
  } catch (err) {
    console.error('[peek] detach failed', err);
    return { ok: false, error: String((err && err.message) || err) };
  }
});

ipcMain.on('peek:detached-ready', (event) => {
  const win = BrowserWindow.fromWebContents(event.sender);
  if (win) revealDetachedWindow(win);
});

// ---------------------------------------------------------------- menu
function buildMenu() {
  const send = (command) => () => {
    const target = focusedWindow();
    target?.webContents.send('peek:command', command);
  };
  const withFocused = (fn) => () => {
    const target = focusedWindow();
    if (target && !target.isDestroyed()) fn(target);
  };
  const template = [
    {
      label: '文件',
      submenu: [
        { label: '打开文件…\tCtrl+P', click: send('open') },
        { label: '从磁盘打开文件…\tCtrl+O', click: send('open-file') },
        { label: '打开文件夹…', click: send('folder') },
        {
          label: '新建',
          submenu: [
            { label: 'Word 文档', click: send('new:docx') },
            { label: 'Excel 表格', click: send('new:xlsx') },
            { label: 'PowerPoint 演示文稿', click: send('new:pptx') },
            { type: 'separator' },
            { label: 'Markdown 文件', click: send('new:md') },
            { label: '文本文件', click: send('new:txt') },
          ],
        },
        { type: 'separator' },
        { label: '保存\tCtrl+S', click: send('save') },
        { label: '打印…', accelerator: 'Ctrl+Alt+P', click: send('print') },
        { label: '重新加载\tCtrl+R', click: send('reload') },
        { type: 'separator' },
        { label: '关闭标签\tCtrl+W', click: send('close') },
        { label: '退出', accelerator: 'Alt+F4', role: 'quit' },
      ],
    },
    {
      label: '视图',
      submenu: [
        { label: '预览 / 源码\tCtrl+Shift+V', click: send('toggle-mode') },
        { label: '分屏编辑\tCtrl+Shift+D', click: send('split') },
        { label: '查找替换\tCtrl+H', click: send('replace') },
        { type: 'separator' },
        { label: '深色 / 浅色\tCtrl+Shift+L', click: send('theme') },
        { label: '显示 / 隐藏侧边栏\tCtrl+B', click: send('toggle-sidebar') },
        { label: '资源管理器\tCtrl+Shift+E', click: send('explorer') },
        { label: '全文搜索\tCtrl+Shift+F', click: send('search') },
        { type: 'separator' },
        { label: '开发者工具', accelerator: 'F12', click: withFocused((win) => win.webContents.toggleDevTools()) },
        { label: '实际大小', accelerator: 'CmdOrCtrl+0', click: withFocused((win) => win.webContents.setZoomLevel(0)) },
        { label: '放大', accelerator: 'CmdOrCtrl+Plus', click: withFocused((win) => win.webContents.setZoomLevel(Math.min(3, win.webContents.getZoomLevel() + 0.5))) },
        { label: '缩小', accelerator: 'CmdOrCtrl+-', click: withFocused((win) => win.webContents.setZoomLevel(Math.max(-3, win.webContents.getZoomLevel() - 0.5))) },
      ],
    },
    {
      label: '帮助',
      submenu: [
        { label: '键盘快捷键', click: send('shortcuts') },
        { label: '浏览示例文件', click: send('samples') },
        { label: '打开配置目录', click: () => shell.openPath(path.join(app.getPath('home'), '.qoder-file-meow')) },
      ],
    },
  ];
  Menu.setApplicationMenu(Menu.buildFromTemplate(template));
}

// ---------------------------------------------------------------- office theme
ipcMain.on('peek:set-office-theme', (_event, theme) => {
  if (theme !== 'light' && theme !== 'dark') return;
  applyOfficeTheme(theme);
});

function applyOfficeTheme(theme) {
  officeTheme = theme;
  globalThis.__peekOfficeTheme = officeTheme;
  globalThis.__peekOfficeDocTheme = officeDocTheme;
  for (const guest of officeGuests) {
    try {
      guest.send('app:theme-changed', officeTheme);
      guest.send('app:document-theme-changed', officeDocTheme);
    } catch { /* webview already gone */ }
  }
}
globalThis.__peekOfficeTheme = officeTheme;
globalThis.__peekOfficeDocTheme = officeDocTheme;

// Windows scripts that are executed through the OS shell instead of being
// opened as text. Keep in sync with isRunnableFile() in public/js/icons.js; this
// list is authoritative because the main process validates every request.
const RUN_FILE_EXTS = new Set(['.bat', '.cmd']);

// ---------------------------------------------------------------- IPC
ipcMain.handle('peek:win', (event, action) => {
  const win = windowForEvent(event);
  if (!win) return null;
  if (action === 'min') win.minimize();
  else if (action === 'max') win.isMaximized() ? win.unmaximize() : win.maximize();
  else if (action === 'close') win.close();
  else if (action === 'isMax') return win.isMaximized();
  return null;
});

ipcMain.handle('peek:pick-folder', async (event) => {
  const win = windowForEvent(event);
  const options = { properties: ['openDirectory'] };
  const res = win ? await dialog.showOpenDialog(win, options) : await dialog.showOpenDialog(options);
  return res.canceled ? null : res.filePaths[0];
});

ipcMain.handle('peek:pick-file', async (event) => {
  const win = windowForEvent(event);
  const options = {
    title: '打开文件',
    properties: ['openFile', 'multiSelections'],
    filters: [
      { name: '支持的文件', extensions: ['xlsx', 'xlsm', 'csv', 'docx', 'pptx', 'pdf', 'md', 'markdown', 'txt', 'json', 'js', 'mjs', 'ts', 'tsx', 'jsx', 'html', 'htm', 'css', 'py', 'java', 'c', 'cpp', 'cs', 'go', 'rs', 'rb', 'php', 'sh', 'ps1', 'bat', 'sql', 'xml', 'yaml', 'yml', 'toml', 'ini', 'log', 'diff', 'ipynb', 'zip', 'tar', 'gz'] },
      { name: '所有文件', extensions: ['*'] },
    ],
  };
  const res = win ? await dialog.showOpenDialog(win, options) : await dialog.showOpenDialog(options);
  return res.canceled ? [] : res.filePaths;
});

ipcMain.handle('peek:take-open-file', (event) => {
  // Torn-off windows boot with their own file from the query string and must
  // never steal a pending "open with" path from the main window.
  const win = BrowserWindow.fromWebContents(event.sender);
  if (win && detachedWindows.has(win)) return null;
  const file = pendingOpenFile;
  pendingOpenFile = null;
  initialFile = null;
  return file;
});

// Run a .bat/.cmd the way Explorer does on double click. The renderer decides
// when a plain open means "run", but the path and extension are re-validated
// here so this bridge can never execute an arbitrary file.
ipcMain.handle('peek:run-file', async (_event, filePath) => {
  try {
    const requested = String(filePath || '').trim();
    if (!requested || !path.isAbsolute(requested)) return { ok: false, error: 'invalid-path' };
    const fullPath = path.resolve(requested);
    if (!RUN_FILE_EXTS.has(path.extname(fullPath).toLowerCase())) return { ok: false, error: 'unsupported-type' };
    const stat = await fs.promises.stat(fullPath);
    if (!stat.isFile()) return { ok: false, error: 'not-a-file' };
    // `shell.openPath` (ShellExecute) is not usable for .bat/.cmd in this
    // Electron build: its promise never settles and the script never starts.
    // Running the script through cmd.exe is what the batfile association does
    // on a double click. `shell: true` makes Node build the properly quoted
    // `cmd /d /s /c ""<path>""` command line, so paths with spaces or `&` work;
    // detached gives the script its own console and keeps it running if
    // FileMeow is closed.
    return await new Promise((resolve) => {
      const child = spawn(`"${fullPath}"`, {
        shell: true,
        cwd: path.dirname(fullPath),
        detached: true,
        stdio: 'ignore',
        windowsHide: false,
      });
      child.once('error', (err) => resolve({ ok: false, error: String((err && err.message) || err) }));
      child.once('spawn', () => { child.unref(); resolve({ ok: true }); });
    });
  } catch (err) {
    return { ok: false, error: String((err && err.message) || err) };
  }
});

// ---------------------------------------------------------------- new file
function uniquePath(dir, fileName) {
  const ext = path.extname(fileName);
  const stem = fileName.slice(0, fileName.length - ext.length);
  let target = path.join(dir, fileName);
  for (let i = 2; fs.existsSync(target); i++) target = path.join(dir, `${stem} (${i})${ext}`);
  return target;
}

async function createNewFile(win, type) {
  const spec = NEW_FILE_SPECS[type];
  if (!spec) return { ok: false, error: 'unsupported-type' };
  const templatePath = spec.template ? path.join(ROOT, 'templates', spec.template) : null;
  if (templatePath && !fs.existsSync(templatePath)) return { ok: false, error: 'missing-template' };

  let target;
  // Test hook: PEEK_NEWFILE_DIR skips the native save dialog so the blank-file
  // pipeline can be exercised from automation (no end user sets this).
  const testDir = process.env.PEEK_NEWFILE_DIR;
  if (testDir) {
    fs.mkdirSync(testDir, { recursive: true });
    target = uniquePath(testDir, spec.defaultName);
  } else {
    const defaultDir = lastNewFileDir || app.getPath('desktop');
    const options = {
      title: `新建${spec.label}`,
      defaultPath: path.join(defaultDir, spec.defaultName),
      filters: [{ name: `${spec.filter} (*.${spec.ext})`, extensions: [spec.ext] }],
    };
    const res = win ? await dialog.showSaveDialog(win, options) : await dialog.showSaveDialog(options);
    if (res.canceled || !res.filePath) return { ok: false, canceled: true };
    target = res.filePath;
    if (path.extname(target).toLowerCase() !== `.${spec.ext}`) target += `.${spec.ext}`;
    lastNewFileDir = path.dirname(target);
  }

  try {
    if (templatePath) await fs.promises.copyFile(templatePath, target);
    else await fs.promises.writeFile(target, '', 'utf8');
  } catch (err) {
    return { ok: false, error: String((err && err.message) || err) };
  }
  return { ok: true, path: target, ext: spec.ext };
}

ipcMain.handle('peek:new-file', (event, type) => createNewFile(windowForEvent(event), type));

// ---------------------------------------------------------------- printing
function waitForJs(win, expression, timeoutMs = 60000) {
  return new Promise((resolve, reject) => {
    const startedAt = Date.now();
    const timer = setInterval(async () => {
      if (win.isDestroyed()) {
        clearInterval(timer);
        reject(new Error('print-window-closed'));
        return;
      }
      try {
        const ok = await win.webContents.executeJavaScript(`Boolean(${expression})`, true);
        if (ok) {
          clearInterval(timer);
          resolve();
          return;
        }
      } catch { /* page still busy loading */ }
      if (Date.now() - startedAt > timeoutMs) {
        clearInterval(timer);
        reject(new Error('print-content-timeout'));
      }
    }, 120);
  });
}

function printPreviewBounds() {
  const target = focusedWindow();
  const display = target ? screen.getDisplayMatching(target.getBounds()) : screen.getPrimaryDisplay();
  const wa = display.workArea;
  const width = Math.max(520, Math.min(920, wa.width - 80));
  const height = Math.max(420, Math.min(1160, wa.height - 80));
  return {
    x: Math.round(wa.x + (wa.width - width) / 2),
    y: Math.round(wa.y + (wa.height - height) / 2),
    width,
    height,
  };
}

async function openPrintPreview({ url, title, payload, landscape = false }) {
  const parent = focusedWindow();
  const win = new BrowserWindow({
    ...printPreviewBounds(),
    title,
    show: false,
    backgroundColor: '#ffffff',
    autoHideMenuBar: true,
    parent: parent && !parent.isDestroyed() ? parent : undefined,
    webPreferences: {
      sandbox: true,
      contextIsolation: true,
      nodeIntegration: false,
      spellcheck: false,
      partition: 'persist:filemeow-print',
    },
  });
  try { win.removeMenu(); } catch { /* menu may already be gone */ }
  win.webContents.setWindowOpenHandler(() => ({ action: 'deny' }));
  let closed = false;
  win.once('closed', () => { closed = true; });
  try {
    await win.loadURL(url);
    win.show();
    win.focus();
    if (payload) {
      await win.webContents.executeJavaScript(`window.__peekPrintStart(${JSON.stringify(payload)});`, true);
      await waitForJs(win, 'window.__peekPrintReady === true');
    } else {
      // Raw HTML files render themselves; give them a moment to finish.
      await new Promise((resolve) => setTimeout(resolve, 900));
    }
    const renderError = await win.webContents.executeJavaScript('window.__peekPrintError || null', true).catch(() => null);
    if (renderError) throw new Error(renderError);

    // Automation hook: render the exact print job to a PDF instead of opening
    // the native dialog, so the printed output can be verified offline.
    const pdfDir = process.env.PEEK_PRINT_PDF_DIR;
    if (pdfDir) {
      const pdf = await win.webContents.printToPDF({ printBackground: true, landscape: !!landscape });
      fs.mkdirSync(pdfDir, { recursive: true });
      const out = path.join(pdfDir, `print-${Date.now()}.pdf`);
      fs.writeFileSync(out, pdf);
      return { ok: true, pdfPath: out };
    }

    const result = await new Promise((resolve) => {
      win.webContents.print(
        { silent: false, printBackground: true, landscape: !!landscape, title },
        (success, failureReason) => resolve({ success, failureReason }),
      );
    });
    return result.success ? { ok: true } : { ok: false, error: result.failureReason || 'cancelled' };
  } finally {
    if (!closed && !win.isDestroyed()) win.close();
  }
}

// Office documents print through the embedded editor's own print dialog: each
// GenOffice app listens for the same menu command its native File > Print item
// sends, so the output is the real document, not the editor chrome.
ipcMain.handle('peek:print-office', async (event, payload) => {
  const guest = webContents.fromId(Number(payload && payload.guestId));
  if (!guest || guest.isDestroyed() || !officeGuests.has(guest)) return { ok: false, error: 'office-not-ready' };
  const channel = payload.kind === 'word' ? 'menu:command'
    : payload.kind === 'slides' ? 'slides:menu'
      : payload.kind === 'sheets' ? 'menu:action'
        : null;
  if (!channel) return { ok: false, error: 'unsupported-office-kind' };
  try {
    guest.send(channel, 'print');
    return { ok: true };
  } catch (err) {
    return { ok: false, error: String((err && err.message) || err) };
  }
});

ipcMain.handle('peek:print-content', async (_event, payload) => {
  const kind = payload && payload.kind;
  if (!['text', 'markdown', 'table'].includes(kind)) return { ok: false, error: 'unsupported-print-kind' };
  const html = typeof payload.html === 'string' ? payload.html : '';
  if (!html || html.length > PRINT_MAX_HTML_CHARS) return { ok: false, error: 'invalid-print-content' };
  await ensureBackend();
  const url = new URL('/print.html', serverHandle.url);
  url.searchParams.set('type', 'html');
  url.searchParams.set('title', String(payload.title || '打印预览'));
  return openPrintPreview({
    url: url.href,
    title: `打印预览 · ${String(payload.title || '')}`,
    payload: { html },
    landscape: !!payload.landscape,
  });
});

ipcMain.handle('peek:print-pdf', async (_event, payload) => {
  const file = payload && typeof payload.path === 'string' ? path.resolve(payload.path) : '';
  if (!file || path.extname(file).toLowerCase() !== '.pdf' || !fs.existsSync(file)) {
    return { ok: false, error: 'invalid-pdf' };
  }
  await ensureBackend();
  const url = new URL('/print.html', serverHandle.url);
  url.searchParams.set('type', 'pdf');
  url.searchParams.set('title', String(payload.name || path.basename(file)));
  return openPrintPreview({
    url: url.href,
    title: `打印预览 · ${String(payload.name || path.basename(file))}`,
    payload: { path: file },
  });
});

ipcMain.handle('peek:print-file', async (_event, payload) => {
  const file = payload && typeof payload.path === 'string' ? path.resolve(payload.path) : '';
  const ext = path.extname(file).toLowerCase();
  if (!file || !['.html', '.htm'].includes(ext) || !fs.existsSync(file)) {
    return { ok: false, error: 'invalid-file' };
  }
  await ensureBackend();
  const url = new URL(`/preview/${encodeURIComponent(file.replace(/\\/g, '/'))}`, serverHandle.url);
  return openPrintPreview({
    url: url.href,
    title: `打印预览 · ${String(payload.name || path.basename(file))}`,
  });
});

// ---------------------------------------------------------------- updates
// Settings → 更新 talks to the public GitHub releases API. The renderer never
// supplies a URL: the main process asks GitHub itself, remembers the answer,
// and only downloads / launches the asset it verified. FILEMEOW_UPDATE_API is
// an escape hatch for local end-to-end tests (a JSON file served from disk).
const UPDATE_REPO = 'liutianzan25-byte/FileMeow';
const UPDATE_API = process.env.FILEMEOW_UPDATE_API
  || `https://api.github.com/repos/${UPDATE_REPO}/releases/latest`;
const UPDATE_UA = `FileMeow/${app.getVersion()} (+https://github.com/${UPDATE_REPO})`;
let lastRelease = null;
let downloadedUpdate = null;
let pendingInstaller = '';
let pendingInstallerTimer = 0;

function versionParts(value) {
  return String(value || '').replace(/^v/i, '').split('.').map((part) => parseInt(part, 10) || 0);
}

function compareVersions(a, b) {
  const pa = versionParts(a);
  const pb = versionParts(b);
  for (let i = 0; i < Math.max(pa.length, pb.length); i++) {
    const diff = (pa[i] || 0) - (pb[i] || 0);
    if (diff) return diff;
  }
  return 0;
}

// Never keep the setup inside the install directory: the portable launcher
// points TEMP at <install>\temp, and the setup deletes that whole directory
// while it runs from there. %LOCALAPPDATA%\FileMeow\updates is outside the app
// and survives upgrades. FILEMEOW_UPDATE_DIR is a test hook.
function updateFolder() {
  if (process.env.FILEMEOW_UPDATE_DIR) return process.env.FILEMEOW_UPDATE_DIR;
  const base = process.platform === 'win32' && process.env.LOCALAPPDATA
    ? process.env.LOCALAPPDATA
    : app.getPath('appData');
  return path.join(base, 'FileMeow', 'updates');
}

async function fetchLatestRelease() {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), 15000);
  try {
    const res = await net.fetch(UPDATE_API, {
      headers: { 'User-Agent': UPDATE_UA, Accept: 'application/vnd.github+json' },
      signal: controller.signal,
    });
    if (res.status === 404) {
      return { ok: false, reason: 'no-release', message: 'GitHub 上还没有已发布的版本。' };
    }
    if (res.status === 403) {
      return { ok: false, reason: 'rate-limit', message: 'GitHub 暂时限制了请求频率，请稍后再试。' };
    }
    if (!res.ok) return { ok: false, reason: 'http', message: `GitHub 返回 HTTP ${res.status}。` };
    const data = await res.json();
    // GitHub tags keep a leading "v"; the UI shows plain numbers everywhere
    const latest = String(data.tag_name || data.name || '').trim().replace(/^v/i, '');
    if (!latest) return { ok: false, reason: 'bad-data', message: 'GitHub 返回的版本信息不完整。' };
    const assets = Array.isArray(data.assets) ? data.assets : [];
    const asset = assets.find((a) => /^FileMeow-.*\.exe$/i.test(a.name || ''))
      || assets.find((a) => /\.exe$/i.test(a.name || '') && !/deploy|uninstall/i.test(a.name || ''));
    const current = app.getVersion();
    return {
      ok: true,
      current,
      latest,
      newer: compareVersions(latest, current) > 0,
      notes: typeof data.body === 'string' ? data.body : '',
      page: data.html_url || `https://github.com/${UPDATE_REPO}/releases`,
      publishedAt: data.published_at || '',
      asset: asset ? {
        name: asset.name,
        size: Number(asset.size) || 0,
        url: asset.browser_download_url,
        digest: typeof asset.digest === 'string' ? asset.digest : '',
      } : null,
    };
  } catch (err) {
    const aborted = err && (err.name === 'AbortError' || err.name === 'TimeoutError');
    return {
      ok: false,
      reason: aborted ? 'timeout' : 'network',
      message: aborted ? '连接 GitHub 超时，请稍后重试。' : '无法连接 GitHub，请检查网络。',
    };
  } finally {
    clearTimeout(timer);
  }
}

ipcMain.handle('peek:app-version', () => ({
  version: app.getVersion(),
  name: app.getName(),
  electron: process.versions.electron,
  platform: process.platform,
}));

// ---------------------------------------------------------------- memory
// One place that reports what the whole app costs. Task Manager groups these
// processes, but only per-window numbers tell you whether the renderer, an
// embedded Office editor or the GPU process is the one growing.
function memorySnapshot() {
  const processes = app.getAppMetrics().map((metric) => {
    const mem = metric.memory || {};
    return {
      pid: metric.pid,
      type: metric.type,
      name: metric.name || '',
      workingSetMB: Math.round((mem.workingSetSize || 0) / 1024),
      privateMB: Math.round((mem.privateBytes || 0) / 1024),
      cpuPercent: Math.round((metric.cpu?.percentCPUUsage || 0) * 10) / 10,
    };
  });
  return {
    totalMB: processes.reduce((sum, entry) => sum + entry.workingSetMB, 0),
    // Working set counts shared pages (and shrinks when Windows trims an idle
    // process), so it reads far lower than what the app really holds. Private
    // bytes is the number that only goes down when memory is actually returned.
    totalPrivateMB: processes.reduce((sum, entry) => sum + entry.privateMB, 0),
    // Whether the window is composited by the GPU or in software: it explains
    // the GPU process row, and it is what 省内存模式 changes.
    gpuCompositing: (() => {
      try { return String(app.getGPUFeatureStatus()['gpu_compositing'] || ''); } catch { return ''; }
    })(),
    processes,
    mainHeapMB: Math.round(process.memoryUsage().heapUsed / 1048576),
    uptimeSec: Math.round(process.uptime()),
  };
}

ipcMain.handle('peek:memory', () => memorySnapshot());

ipcMain.handle('peek:gc', async () => {
  try { globalThis.gc?.(); } catch { /* --expose-gc unavailable */ }
  await new Promise((resolve) => setTimeout(resolve, 40));
  try { globalThis.gc?.(); } catch { /* --expose-gc unavailable */ }
  return memorySnapshot();
});

ipcMain.handle('peek:update-check', async () => {
  const info = await fetchLatestRelease();
  if (info.ok) lastRelease = info;
  return info;
});

ipcMain.handle('peek:update-download', async (event) => {
  const info = lastRelease;
  if (!info || !info.ok || !info.newer) return { ok: false, message: '当前没有可下载的新版本。' };
  if (!info.asset) return { ok: false, message: `${info.latest} 没有发布 Windows 安装包。` };
  if (downloadedUpdate && downloadedUpdate.version === info.latest && fs.existsSync(downloadedUpdate.path)) {
    return { ok: true, ...downloadedUpdate };
  }
  const folder = updateFolder();
  try {
    await fsp.mkdir(folder, { recursive: true });
  } catch (err) {
    return { ok: false, message: `无法创建下载目录：${(err && err.message) || err}` };
  }
  const name = path.basename(info.asset.name).replace(/[^\w.-]+/g, '_');
  const target = path.join(folder, name);
  const partial = `${target}.part`;
  // an older version's installer is dead weight once a newer one is downloading
  try {
    for (const entry of fs.readdirSync(folder)) {
      if (/\.(exe|part)$/i.test(entry) && entry !== name && entry !== path.basename(partial)) {
        fs.rmSync(path.join(folder, entry), { force: true });
      }
    }
  } catch { /* ignore */ }
  const sender = event.sender;
  const sendProgress = (received, total) => {
    if (!sender || sender.isDestroyed()) return;
    try {
      sender.send('peek:update-progress', {
        received,
        total,
        percent: total ? Math.min(100, Math.round((received / total) * 100)) : 0,
      });
    } catch { /* the window is gone */ }
  };
  const controller = new AbortController();
  let timer = 0;
  try {
    // a slow link must fail eventually, not hang the settings panel forever
    timer = setTimeout(() => controller.abort(), 15 * 60 * 1000);
    const res = await net.fetch(info.asset.url, {
      headers: { 'User-Agent': UPDATE_UA },
      signal: controller.signal,
      redirect: 'follow',
    });
    clearTimeout(timer);
    if (!res.ok || !res.body) return { ok: false, message: `下载失败：HTTP ${res.status}` };
    const total = Number(res.headers.get('content-length')) || info.asset.size || 0;
    const crypto = require('node:crypto');
    const hash = crypto.createHash('sha256');
    // write through a file handle: a stream's async 'error' event would surface
    // as an uncaught main-process exception instead of a retryable message
    const handle = await fsp.open(partial, 'w');
    const reader = res.body.getReader();
    let received = 0;
    let lastTick = 0;
    try {
      for (;;) {
        const { done, value } = await reader.read();
        if (done) break;
        const chunk = Buffer.from(value);
        received += chunk.length;
        hash.update(chunk);
        await handle.write(chunk);
        const now = Date.now();
        if (now - lastTick > 200) { lastTick = now; sendProgress(received, total); }
      }
    } finally {
      await handle.close().catch(() => { /* already closed */ });
    }
    sendProgress(received, total);
    if (total && received !== total) {
      try { fs.rmSync(partial, { force: true }); } catch { /* ignore */ }
      return { ok: false, message: `下载不完整（${received}/${total} 字节），请重试。` };
    }
    const digest = String(info.asset.digest || '').toLowerCase();
    if (digest.startsWith('sha256:')) {
      const actual = hash.digest('hex');
      if (actual !== digest.slice(7)) {
        try { fs.rmSync(partial, { force: true }); } catch { /* ignore */ }
        return { ok: false, message: '安装包校验失败（SHA-256 不匹配），请重试。' };
      }
    }
    try { fs.rmSync(target, { force: true }); } catch { /* ignore */ }
    fs.renameSync(partial, target);
    downloadedUpdate = { path: target, version: info.latest, size: received };
    return { ok: true, ...downloadedUpdate };
  } catch (err) {
    if (timer) clearTimeout(timer);
    try { fs.rmSync(partial, { force: true }); } catch { /* ignore */ }
    const aborted = err && err.name === 'AbortError';
    return {
      ok: false,
      message: aborted ? '下载超时，请重试。' : `下载失败：${(err && err.message) || err}`,
    };
  }
});

ipcMain.handle('peek:update-install', async () => {
  // only the file this process downloaded and verified may be launched
  const folder = path.resolve(updateFolder());
  const update = downloadedUpdate;
  if (!update || !fs.existsSync(update.path) || path.dirname(path.resolve(update.path)) !== folder) {
    return { ok: false, message: '请先下载新版本安装包。' };
  }
  pendingInstaller = update.path;
  clearTimeout(pendingInstallerTimer);
  // quitting runs the normal close prompt (unsaved documents get their save
  // dialog). If the user cancels, will-quit never fires -- drop the request
  // instead of launching an installer on some later, unrelated quit.
  pendingInstallerTimer = setTimeout(() => { pendingInstaller = ''; }, 3 * 60 * 1000);
  setTimeout(() => app.quit(), 250);
  return { ok: true, version: update.version };
});

app.on('will-quit', () => {
  if (!pendingInstaller) return;
  const installer = pendingInstaller;
  pendingInstaller = '';
  clearTimeout(pendingInstallerTimer);
  try {
    // The installed launcher points TEMP at <install>\temp. The IExpress setup
    // extracts itself into TEMP and then deletes the install directory, so it
    // would try to delete its own running files. Give the child a TEMP outside
    // the app; the setup then runs exactly like a manual double-click.
    const setupTemp = path.join(updateFolder(), 'setup-temp');
    try { fs.mkdirSync(setupTemp, { recursive: true }); } catch { /* ignore */ }
    const env = { ...process.env, TEMP: setupTemp, TMP: setupTemp };
    spawn('cmd.exe', ['/c', 'start', '', installer], {
      detached: true, stdio: 'ignore', windowsHide: true, env,
    }).unref();
  } catch (err) {
    console.error('[peek] could not start installer', err);
  }
});

// ---------------------------------------------------------------- lifecycle
if (hasSingleInstanceLock) {
  app.whenReady().then(async () => {
    registerOfficeRendererScheme();
    if (!process.env.PEEK_DISABLE_MENU) buildMenu();
    await ensureMainWindow();
  }).catch((err) => {
    console.error('[peek] startup failed', err);
    dialog.showErrorBox('FileMeow 启动失败', String((err && err.message) || err));
    app.quit();
  });
}

app.on('window-all-closed', () => {
  serverHandle?.server?.close();
  serverHandle = null;
  backendUrlPromise = null;
  app.quit();
});

app.on('activate', () => {
  if (hasSingleInstanceLock && !windows.size) ensureMainWindow();
});
