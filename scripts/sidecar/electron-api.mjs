// Electron API surface for the Node sidecar.
//
// Only what the GenOffice main bundles import: 18 bindings, discovered by
// scanning dist/main.js and dist/sheets-main.js. Unknown members resolve to
// recording proxies so a first run reports what is missing instead of crashing.
export const outbox = []
let ready = false
export function markReady() { ready = true }

const used = new Set()
function record(name) {
  used.add(name)
  if (process.env.SIDECAR_VERBOSE) console.error('[electron]', name)
}

function stub(name) {
  const fn = function () { return stub(name + '()') }
  return new Proxy(fn, {
    get(_t, prop) {
      if (prop === Symbol.toPrimitive) return () => ''
      if (prop === 'then') return undefined
      if (prop === 'toString') return () => name
      if (prop === 'prototype') return {}
      if (prop === 'isDestroyed') return () => false
      record(name + '.' + String(prop))
      return stub(name + '.' + String(prop))
    },
    apply() { return stub(name + '()') },
    construct() { return stub('new ' + name) },
  })
}

export const ipcMain = {
  handlers: new Map(),
  on(channel) { record('ipcMain.on:' + channel) },
  once() {},
  handle(channel, fn) { record('ipcMain.handle:' + channel); this.handlers.set(channel, fn) },
  removeHandler(channel) { this.handlers.delete(channel) },
  removeAllListeners() {},
}

export const app = {
  whenReady: () => Promise.resolve(),
  on() {}, once() {}, quit() {}, exit() {},
  getPath: (name) => { record('app.getPath:' + name); return process.env.TEMP || '.' },
  getLocale: () => 'zh-CN',
  getVersion: () => '0.0.0',
  getName: () => 'FileMeow-Sidecar',
  isPackaged: false,
  isReady: () => ready,
  requestSingleInstanceLock: () => true,
  commandLine: { appendSwitch() {}, appendArgument() {} },
  setAppUserModelId() {},
  focus() {},
}

// Spreading a Proxy copies nothing, so objects that need real members get a
// proxy whose get-trap answers those first.
function stubWith(name, overrides) {
  const fn = function () { return stub(name + '()') }
  return new Proxy(fn, {
    get(_t, prop) {
      if (prop in overrides) return overrides[prop]
      if (prop === Symbol.toPrimitive) return () => ''
      if (prop === 'then') return undefined
      if (prop === 'toString') return () => name
      if (prop === 'prototype') return {}
      record(name + '.' + String(prop))
      return stub(name + '.' + String(prop))
    },
    apply() { return stub(name + '()') },
    construct() { return stub('new ' + name) },
  })
}

function fakeSender(id) {
  return {
    id,
    send() {},
    getURL: () => 'about:blank',
    isDestroyed: () => false,
    on() {},
    once() {},
    setWindowOpenHandler() {},
    executeJavaScript: async () => null,
    postMessage() {},
  }
}

export const BrowserWindow = stubWith('BrowserWindow', {
  getAllWindows: () => [],
  getFocusedWindow: () => null,
  fromWebContents: () => null,
  fromId: () => null,
})
export const BrowserView = stub('BrowserView')
export const WebContentsView = stub('WebContentsView')
export const webContents = stubWith('webContents', {
  getAllWebContents: () => [],
  fromId: (id) => fakeSender(id),
  fromDevToolsTargetId: () => null,
})
export const dialog = {
  showOpenDialog: async () => ({ canceled: true, filePaths: [] }),
  showSaveDialog: async () => ({ canceled: true, filePath: undefined }),
  showMessageBox: async () => ({ response: 0 }),
  showErrorBox() {},
}
export const protocol = {
  handle() { record('protocol.handle') },
  isProtocolHandled: () => false,
  registerSchemesAsPrivileged() {},
}
export const session = { fromPartition: () => session, defaultSession: stub('session.defaultSession') }
export const shell = { openPath: async () => '', openExternal: async () => {}, showItemInFolder() {} }
export const Menu = { ...stub('Menu'), buildFromTemplate: () => stub('Menu'), setApplicationMenu() {} }
export const MenuItem = stub('MenuItem')
export const nativeTheme = { shouldUseDarkColors: true, on() {}, themeSource: 'dark' }
export const nativeImage = { createFromPath: () => stub('nativeImage'), createEmpty: () => stub('nativeImage') }
export const clipboard = { writeText() {}, readText: () => '' }
export const net = { fetch: globalThis.fetch }
export const utilityProcess = { fork: () => stub('utilityProcess') }
export const MessageChannelMain = stub('MessageChannelMain')
export const ipcRenderer = stub('ipcRenderer')
export const contextBridge = { exposeInMainWorld() {} }
export const screen = { getPrimaryDisplay: () => ({ workAreaSize: { width: 1280, height: 800 }, scaleFactor: 1 }) }
export const globalShortcut = { register() {}, unregisterAll() {} }
export const powerMonitor = { on() {} }
export const desktopCapturer = { getSources: async () => [] }
export const systemPreferences = { getAccentColor: () => '0078d4', isDarkMode: () => true, on() {} }
export const webUtils = { getPathForFile: () => '' }

export default {
  app, ipcMain, BrowserWindow, BrowserView, WebContentsView, webContents, dialog, protocol,
  session, shell, Menu, MenuItem, nativeTheme, nativeImage, clipboard, net, utilityProcess,
  MessageChannelMain, ipcRenderer, contextBridge, screen, globalShortcut, powerMonitor,
  desktopCapturer, systemPreferences, webUtils,
}
