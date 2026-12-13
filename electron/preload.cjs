const { contextBridge, ipcRenderer, webUtils } = require('electron');
const fs = require('node:fs');
const path = require('node:path');

// The prebuilt Office runtime is distributed as a separate Release asset, so a
// plain source checkout may not have it yet.
const APP_ROOT = path.resolve(__dirname, '..');
const OFFICE_RUNTIME = fs.existsSync(path.join(APP_ROOT, 'office', 'renderer', 'word.html'))
  && fs.existsSync(path.join(APP_ROOT, 'electron', 'office-hosts.cjs'));

// Open-path events can arrive while the renderer is still booting (a second
// instance forwarding the file it was launched with). Buffer them until the
// app registers its handler instead of dropping the event.
const queuedOpenPaths = [];
const openPathHandlers = [];
ipcRenderer.on('peek:open-path', (_event, filePath) => {
  if (!filePath) return;
  if (openPathHandlers.length) openPathHandlers.forEach((fn) => fn(filePath));
  else queuedOpenPaths.push(filePath);
});

contextBridge.exposeInMainWorld('peekDesktop', {
  platform: process.platform,
  compactChrome: process.env.PEEK_COMPACT === '1',
  officeRoot: (process.argv.find((arg) => arg.startsWith('--peek-office-root=')) || '').slice('--peek-office-root='.length),
  officeRuntime: OFFICE_RUNTIME,
  versions: { electron: process.versions.electron, chrome: process.versions.chrome },
  // Package version passed by the main process; the settings page shows it
  // without an extra round-trip (and keeps working while offline).
  appVersion: (process.argv.find((arg) => arg.startsWith('--peek-app-version=')) || '').slice('--peek-app-version='.length),
  // Settings → 更新. The main process owns the GitHub request, the download and
  // the installer launch; the renderer only asks and reports state.
  updateCheck: () => ipcRenderer.invoke('peek:update-check'),
  updateDownload: () => ipcRenderer.invoke('peek:update-download'),
  updateInstall: () => ipcRenderer.invoke('peek:update-install'),
  onUpdateProgress: (fn) => ipcRenderer.on('peek:update-progress', (_e, info) => fn(info)),
  win: (action) => ipcRenderer.invoke('peek:win', action),
  // Settings → 内存: real per-process footprint of the running app, and a
  // collection cycle in the main process to go with the renderer's own.
  memory: () => ipcRenderer.invoke('peek:memory'),
  collectGarbage: () => ipcRenderer.invoke('peek:gc'),
  pickFolder: () => ipcRenderer.invoke('peek:pick-folder'),
  pickFile: () => ipcRenderer.invoke('peek:pick-file'),
  takeOpenFile: () => ipcRenderer.invoke('peek:take-open-file'),
  // Run a .bat/.cmd with the OS shell (Explorer double-click semantics).
  runFile: (p) => ipcRenderer.invoke('peek:run-file', p),
  // Tear a tab out into its own window; `point` is the screen position the tab
  // was dropped at (used to grow the new window out of the dragged tab).
  detachTab: (payload) => ipcRenderer.invoke('peek:detach-tab', payload),
  // A torn-off window calls this once its file is loaded so the main process
  // can reveal it (and animate its bounds/opacity) without a white flash.
  detachedReady: () => ipcRenderer.send('peek:detached-ready'),
  pathForFile: (file) => {
    try { return webUtils.getPathForFile(file); } catch { return ''; }
  },
  // New blank file: opens the native save dialog, writes the matching blank
  // template and resolves { ok, path } (or { ok:false, canceled:true }).
  newFile: (type) => ipcRenderer.invoke('peek:new-file', type),
  // Printing. Office documents print through the embedded editor's own print
  // dialog; plain text/markdown/tables and PDFs use FileMeow's preview window.
  printOffice: (payload) => ipcRenderer.invoke('peek:print-office', payload),
  printContent: (payload) => ipcRenderer.invoke('peek:print-content', payload),
  printPdf: (payload) => ipcRenderer.invoke('peek:print-pdf', payload),
  printFile: (payload) => ipcRenderer.invoke('peek:print-file', payload),
  onCommand: (fn) => ipcRenderer.on('peek:command', (_e, cmd) => fn(cmd)),
  onOpenPath: (fn) => {
    openPathHandlers.push(fn);
    if (queuedOpenPaths.length) {
      for (const filePath of queuedOpenPaths.splice(0)) fn(filePath);
    }
  },
  onMaximized: (fn) => ipcRenderer.on('peek:maximized', (_e, v) => fn(v)),
  setOfficeTheme: (theme) => ipcRenderer.send('peek:set-office-theme', theme),
  // Graceful window close: the main process asks the renderer to settle any
  // unsaved text tabs first, then replies with peek:close-result.
  onCloseRequest: (fn) => ipcRenderer.on('peek:close-request', () => fn()),
  closeResult: (ok) => ipcRenderer.send('peek:close-result', ok === true),
  // Ask the embedded Office editor whether a tab may be closed (save / discard
  // / cancel). The main process shows the native prompt and performs the save.
  closeOfficeGuest: (guestId) => ipcRenderer.invoke('peek:close-office-guest', Number(guestId)),
  // Called after the editor's own save bridge (window.__fpSave) ran, so the
  // main process can drop the sticky sheet-dirty flag and re-check.
  ackOfficeSave: (guestId) => ipcRenderer.invoke('peek:office-save-ack', Number(guestId)),
  // Live dirty state reported by the embedded Office editors (main process
  // polls the guest; this keeps the tab strip's unsaved dot in sync).
  onOfficeDirty: (fn) => ipcRenderer.on('peek:office-dirty', (_e, info) => fn(info)),
});
