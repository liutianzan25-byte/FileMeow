// Contract test for the WebView2 `wordDesktop` shim.
//
// Runs the real generated shim in a Node VM with a minimal window/location/fetch
// environment and drives the same calls the GenOffice bootstrap and the editor
// make. This is the closest thing to an end-to-end test without a browser.
//
//   node scripts/office-bridge/test-shim.mjs <baseUrl> <docxPath>
//
// The host must be started with FILEMEOW_SAVE_DIR set: saveDocxAs otherwise asks
// for a real SaveFileDialog, whose STA thread blocks forever without a desktop.
import fs from 'node:fs'
import vm from 'node:vm'
import path from 'node:path'

const base = process.argv[2]
const docx = process.argv[3]
const shimPath = process.argv[4] || 'webview2/bridge/word-desktop-shim.js'

if (!base || !docx) {
  console.error('usage: node test-shim.mjs <baseUrl> <docxPath>')
  process.exit(2)
}

let failures = 0
const check = (name, ok, detail) => {
  console.log(`${ok ? 'ok  ' : 'FAIL'}  ${name}${detail ? '  (' + detail + ')' : ''}`)
  if (!ok) failures++
}

// Minimal EventSource: the shim only needs the constructor and onmessage.
class FakeEventSource {
  constructor(url) { this.url = url; this.onmessage = null }
  close() {}
}

const win = {
  chrome: { webview: { postMessage() {} } },
  addEventListener() {},
}
const sandbox = {
  window: win,
  location: { origin: base, search: '' },
  fetch,
  btoa,
  EventSource: FakeEventSource,
  URLSearchParams,
  setTimeout,
  clearTimeout,
  console,
  Math,
  String,
  JSON,
  Promise,
}
sandbox.globalThis = sandbox
vm.createContext(sandbox)
vm.runInContext(fs.readFileSync(shimPath, 'utf8'), sandbox, { filename: 'word-desktop-shim.js' })

const desktop = win.wordDesktop
const bridge = win.openDeskOfficeWordHostBridge
check('shim defines window.wordDesktop', !!desktop)
check('shim defines openDeskOfficeWordHostBridge', !!bridge)
check('shim sets __filemeowOfficeRoot', win.__filemeowOfficeRoot === '/office')

const theme = await desktop.getTheme()
check('getTheme', theme === 'dark', String(theme))

const lang = await desktop.getLanguage()
check('getLanguage is an enum value', lang === 'zh', String(lang))

const fonts = await desktop.listFontFamilies()
check('listFontFamilies returns names', Array.isArray(fonts) && fonts.length > 0, `${fonts?.length} families`)

const tabs = await desktop.listDocsTabs()
check('listDocsTabs returns an array', Array.isArray(tabs))

const close = await desktop.confirmDocumentReplace()
check('confirmDocumentReplace allows replacing', close === true, String(close))

// The bootstrap's exact sequence: prepare, then consume in the editor.
await bridge.prepareDocxPath(docx)
const opened = await desktop.consumePendingOpenDocx()
check('consumePendingOpenDocx returns a document', !!opened && opened.name === path.basename(docx), opened?.name)
check('open result has dataUrl + hash', typeof opened?.dataUrl === 'string' && typeof opened?.hash === 'string')

if (opened?.dataUrl) {
  const res = await fetch(opened.dataUrl)
  const bytes = Buffer.from(await res.arrayBuffer())
  const original = fs.readFileSync(docx)
  check('handoff bytes match the file', bytes.equals(original), `${bytes.length} vs ${original.length}`)
  const again = await fetch(opened.dataUrl).catch(() => null)
  check('handoff is one-shot', !again || again.status === 404, again ? String(again.status) : 'error')
}

// Save through the same channel the editor uses (ArrayBuffer arg -> $b64).
const out = path.join(path.dirname(docx), '..', 'artifacts', 'shim-save-test.docx')
fs.rmSync(out, { force: true })
const payload = new TextEncoder().encode('shim-save').buffer
const saved = await desktop.saveDocx(out, payload, false)
check('saveDocx writes the file', saved?.ok === true && fs.existsSync(out), saved?.error || out)

const missing = await desktop.consumePendingOpenDocx()
check('second consume returns null', missing === null, JSON.stringify(missing))

// ---- save-as / save-to semantics -----------------------------------------
// saveDocxAs takes (defaultName, ArrayBuffer, sourcePath) and asks the host for a
// dialog; the server honours FILEMEOW_SAVE_DIR so this runs headless.
const asName = 'shim-save-as.docx'
const asResult = await desktop.saveDocxAs(asName, payload, out)
const asDir = process.env.FILEMEOW_SAVE_DIR
check('saveDocxAs returns a path', asResult?.ok === true && typeof asResult.path === 'string', asResult?.error || asResult?.path)
if (asDir && asResult?.path) {
  check('saveDocxAs wrote inside FILEMEOW_SAVE_DIR', path.resolve(asResult.path).startsWith(path.resolve(asDir)), asResult.path)
}

// saveDocxTo refuses to clobber unless overwrite is true.
const toPath = path.join(path.dirname(docx), '..', 'artifacts', 'shim-save-to.docx')
fs.rmSync(toPath, { force: true })
const created = await desktop.saveDocxTo(toPath, payload, false)
check('saveDocxTo creates a new file', created?.ok === true && fs.existsSync(toPath), created?.error)
const refused = await desktop.saveDocxTo(toPath, payload, false)
check('saveDocxTo refuses to overwrite without the flag', refused?.ok === false && refused?.error === 'exists', JSON.stringify(refused))

// openDocxPath opens directly (drag/drop path in the editor).
const direct = await desktop.openDocxPath(docx)
check('openDocxPath returns the same document', direct?.name === path.basename(docx) && !!direct?.dataUrl)

// Password / recovery channels answer with sane stubs instead of null.
const pwd = await desktop.setDocPassword(null, null)
check('setDocPassword answers ok', pwd?.ok === true)
const rec = await desktop.writeRecoveryCopy(docx, payload)
check('writeRecoveryCopy answers an object', rec && typeof rec.ok === 'boolean')

console.log(failures ? `\n${failures} failure(s)` : '\nall shim checks passed')

// ---- the other app shims load and expose their globals --------------------
const others = [
  ['slides-shim.js', ['slidesApi', 'desktop', 'projectApi'], 'slidesApi'],
  ['sheets-shim.js', ['desktopApi'], 'desktopApi'],
]
for (const [file, globals, mainGlobal] of others) {
  const filePath = path.join(path.dirname(shimPath), file)
  if (!fs.existsSync(filePath)) continue
  const otherWin = { chrome: { webview: { postMessage() {} } }, addEventListener() {} }
  const otherCtx = {
    window: otherWin,
    location: { origin: base, search: '' },
    fetch,
    btoa,
    EventSource: FakeEventSource,
    URLSearchParams,
    setTimeout,
    clearTimeout,
    console,
    Math,
    String,
    JSON,
    Promise,
  }
  otherCtx.globalThis = otherCtx
  vm.createContext(otherCtx)
  vm.runInContext(fs.readFileSync(filePath, 'utf8'), otherCtx, { filename: file })
  for (const g of globals) check(`${file} defines window.${g}`, !!otherWin[g])
  // Shared host channels (theme/language/fonts) must work for every app.
  const otherTheme = await otherWin[mainGlobal].getTheme?.()
  check(`${file} getTheme via shared channel`, otherTheme === 'dark', String(otherTheme))
}

process.exit(failures ? 1 : 0)
