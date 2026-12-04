import { BrowserWindow, app, ipcMain, protocol, session } from 'electron'
import path from 'node:path'
import { createOpenDeskOfficeHost } from '@bitclub.ai/opendesk-office/office-host'
import { openDeskOfficeMediaSchemes } from '@bitclub.ai/opendesk-office/host-security'

const APP_ROOT = path.resolve(__dirname, '..')
const OFFICE_ROOT = path.join(APP_ROOT, 'office')
const PARTITION = 'persist:filemeow-office'
const AI_PANEL_PREFS = Object.freeze({
  side: 'left',
  fontSize: 'default',
  customFontSize: 14,
  spellcheck: true,
  openInNewDocs: false,
  showAiSidebar: false,
})

let schemesRegistered = false
function registerSchemes() {
  if (schemesRegistered) return
  schemesRegistered = true
  protocol.registerSchemesAsPrivileged(openDeskOfficeMediaSchemes)
}
// Must run before app is ready.
registerSchemes()

let initialized = false
let hosts = null

function registerPreferenceHandlers() {
  const handle = (channel, fn) => {
    try { ipcMain.removeHandler(channel) } catch {}
    ipcMain.handle(channel, fn)
  }
  handle('app:get-theme', () => globalThis.__peekOfficeTheme || 'system')
  handle('app:get-document-theme', () => globalThis.__peekOfficeDocTheme || 'follow')
  handle('app:get-auto-save-default', () => ({ on: false, updatedAt: 0 }))
  handle('app:get-ai-panel-prefs', () => AI_PANEL_PREFS)
  handle('app:set-ai-panel-prefs', () => AI_PANEL_PREFS)
  handle('app:get-author-name', () => 'FileMeow')
  handle('app:set-auto-save-default', (_e, value) => value)
  handle('app:set-document-theme', (_e, theme) => theme)
  handle('app:set-author-name', (_e, name) => name)
  handle('app:set-ai-panel-prefs', (_e, patch) => ({ ...AI_PANEL_PREFS, ...(patch || {}) }))
}

export async function setupOfficeHosts(win) {
  if (initialized) return hosts
  initialized = true
  registerPreferenceHandlers()

  const editorSession = session.fromPartition(PARTITION)
  const ironCalcWasmPath = path.join(OFFICE_ROOT, 'assets', 'ironcalc.wasm')
  const common = {
    mainOutputDir: path.join(OFFICE_ROOT, 'renderer'),
    editorSession,
    locale: 'zh-CN',
  }
  hosts = {
    slides: await createOpenDeskOfficeHost('slides', {
      ...common,
      preloadPath: path.join(OFFICE_ROOT, 'preload', 'slides.cjs'),
      rendererFilePath: path.join(OFFICE_ROOT, 'renderer', 'slides.html'),
    }),
    word: await createOpenDeskOfficeHost('word', {
      ...common,
      preloadPath: path.join(OFFICE_ROOT, 'preload', 'word.cjs'),
      rendererFilePath: path.join(OFFICE_ROOT, 'renderer', 'word.html'),
    }),
    sheets: await createOpenDeskOfficeHost('sheets', {
      ...common,
      preloadPath: path.join(OFFICE_ROOT, 'preload', 'sheets.cjs'),
      rendererFilePath: path.join(OFFICE_ROOT, 'renderer', 'sheets.html'),
      ironCalcWasmPath,
    }),
  }
  for (const h of Object.values(hosts)) h.register()
  for (const h of Object.values(hosts)) h.attachWindow(win)

  win.webContents.on('did-attach-webview', (_event, wc) => {
    const activate = () => {
      for (const h of Object.values(hosts)) h.activateContents(wc)
    }
    wc.on('dom-ready', activate)
    wc.on('did-navigate', activate)
    wc.on('did-navigate-in-page', activate)
    activate()
  })
  return hosts
}

export function getOfficeRoot() {
  return OFFICE_ROOT
}
