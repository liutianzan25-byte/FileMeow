// Node sidecar that runs the GenOffice main-process engine bundles.
//
// Electron only hosted these modules; the modules themselves are plain JS. This
// process supplies the Electron APIs they import (see electron-api.mjs), loads
// the requested app's host factory, and exposes every registered ipcMain channel
// over HTTP so the C# WebView2 host can forward renderer calls to it.
//
//   node --experimental-loader ./scripts/sidecar/hook.mjs scripts/sidecar/host.mjs slides 4890 <appRoot>
import http from 'node:http'
import path from 'node:path'
import { ipcMain, outbox, markReady } from './electron-api.mjs'

const kind = (process.argv[2] || 'slides').toLowerCase()
const port = Number(process.argv[3] || 4890)
const appRoot = path.resolve(process.argv[4] || process.cwd())
const officeRoot = path.join(appRoot, 'office')

const entry = kind === 'slides'
  ? '@bitclub.ai/opendesk-office/office-host'
  : '@bitclub.ai/opendesk-office/office-host'

const { createOpenDeskOfficeHost } = await import(entry)

const fakeSession = {
  fromPartition: () => fakeSession,
  setPermissionRequestHandler() {},
  webRequest: { onBeforeRequest() {}, filter: {} },
  protocol: { handle() {}, isProtocolHandled: () => false },
}

const fakeWin = {
  webContents: {
    id: 1,
    send() {},
    on() {},
    once() {},
    isDestroyed: () => false,
    getURL: () => 'about:blank',
    setWindowOpenHandler() {},
    executeJavaScript: async () => null,
  },
  isDestroyed: () => false,
  on() {},
  once() {},
  close() {},
}

let host = null
let hostError = null
try {
  const options = {
    mainOutputDir: path.join(officeRoot, 'renderer'),
    editorSession: fakeSession,
    locale: 'zh-CN',
    preloadPath: path.join(officeRoot, 'preload', kind + '.cjs'),
    rendererFilePath: path.join(officeRoot, 'renderer', kind + '.html'),
  }
  if (kind === 'sheets') options.ironCalcWasmPath = path.join(officeRoot, 'assets', 'ironcalc.wasm')
  host = await createOpenDeskOfficeHost(kind, options)
  host.register()
  if (host.attachWindow) host.attachWindow(fakeWin)
  markReady()
} catch (err) {
  hostError = err
  console.error('[sidecar] host setup failed:', err && err.message)
  console.error(String(err && err.stack || '').split('\n').slice(0, 8).join('\n'))
}

const fakeEvent = () => ({
  sender: {
    id: 1,
    send(channel, ...args) { outbox.push({ channel, args }) },
    getURL: () => 'about:blank',
    isDestroyed: () => false,
    once() {},
    on() {},
  },
  senderFrame: null,
  reply() {},
  returnValue: undefined,
})

async function callChannel(channel, args) {
  const handler = ipcMain.handlers.get(channel)
  if (!handler) return { ok: false, error: 'no handler: ' + channel }
  const result = await handler(fakeEvent(), ...(args || []))
  return { ok: true, result }
}

const server = http.createServer(async (req, res) => {
  res.setHeader('content-type', 'application/json; charset=utf-8')
  try {
    if (req.method === 'GET' && req.url === '/health') {
      return res.end(JSON.stringify({
        ok: !hostError,
        kind,
        channels: ipcMain.handlers.size,
        error: hostError ? String(hostError.message) : null,
      }))
    }
    if (req.method === 'GET' && req.url === '/channels') {
      return res.end(JSON.stringify([...ipcMain.handlers.keys()].sort()))
    }
    if (req.method === 'GET' && req.url === '/events') {
      res.setHeader('content-type', 'text/event-stream')
      res.write('data: {"type":"hello"}\n\n')
      const timer = setInterval(() => {
        while (outbox.length) {
          const item = outbox.shift()
          res.write('data: ' + JSON.stringify({ type: 'send', channel: item.channel, args: item.args }) + '\n\n')
        }
      }, 100)
      req.on('close', () => clearInterval(timer))
      return
    }
    if (req.method === 'POST' && req.url === '/rpc') {
      let body = ''
      for await (const chunk of req) body += chunk
      const payload = JSON.parse(body || '{}')
      const out = await callChannel(payload.channel, payload.args)
      return res.end(JSON.stringify(out))
    }
    res.statusCode = 404
    res.end(JSON.stringify({ ok: false, error: 'not found' }))
  } catch (err) {
    res.statusCode = 500
    res.end(JSON.stringify({ ok: false, error: String(err && err.message || err) }))
  }
})

server.listen(port, '127.0.0.1', () => {
  console.log('[sidecar] ' + kind + ' listening on http://127.0.0.1:' + port +
    ' channels=' + ipcMain.handlers.size)
})
