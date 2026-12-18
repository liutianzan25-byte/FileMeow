// FileMeow Office edit host — a headless Node.js sidecar for full Excel and
// PowerPoint editing in WebView2 tabs.  GenOffice's original main-process
// hosts run here against a small Electron API facade; WebView2 provides the
// renderer UI and talks to this server over a loopback-only HTTP/SSE protocol.
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import * as electron from './electron-shim.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
function arg(name, fallback) {
  const i = process.argv.indexOf(name);
  return i >= 0 && i + 1 < process.argv.length ? process.argv[i + 1] : fallback;
}
function hasArg(name) { return process.argv.includes(name); }

const officeRoot = path.resolve(arg('--office-root', path.resolve(here, '..')));
const stateDir = path.resolve(arg('--state-dir', path.join(officeRoot, 'office-host-state')));
const preferredPort = Number(arg('--port', '4900'));
const portFile = path.resolve(arg('--port-file', path.join(stateDir, 'port.txt')));
const officeDir = path.join(officeRoot, 'office');
const rendererDir = path.join(officeDir, 'renderer');
const preloadDir = path.join(officeDir, 'preload');
const sandboxRoot = path.join(stateDir, 'sandbox');

electron.configureHostState(sandboxRoot);
function hostLog(level, message) {
  const line = new Date().toISOString() + ' [' + level + '] ' + message;
  if (level === 'error') console.error(line); else console.log(line);
}
electron.setHostLogger(hostLog);

// Asset paths resolved by the patched host bundles without a bundler hook.
globalThis.__FILEMEOW_OFFICE_ASSET = path.join(officeDir, 'assets', 'harfbuzz.wasm');
globalThis.__FILEMEOW_OFFICE_ROOT = officeRoot;

let theme = 'dark';
const pendingEdits = new Map();
const pageKinds = new Map();
const sseClients = new Map();
const pageBacklog = new Map();
const loggedUnhandled = new Set();

function getOrCreatePage(token, kind) {
  if (!token) throw new Error('Missing Office page token');
  let wc = electron.getPage(token);
  if (!wc) {
    const normalizedKind = kind === 'slides' ? 'slides' : 'sheets';
    wc = electron.createPage(token, electron.getPageFileUrl(normalizedKind, officeRoot));
    pageKinds.set(token, normalizedKind);
    if (normalizedKind === 'slides') slidesHost.activateContents(wc);
    else sheetsHost.activateContents(wc);
  }
  return wc;
}

function writeEvent(res, channel, args) {
  res.write('data: ' + JSON.stringify({ channel, args }) + '\n\n');
}

function pushToPage(token, channel, args) {
  const clients = sseClients.get(token);
  if (clients && clients.size > 0) {
    if (channel === '__filemeow:exec') hostLog('info', 'exec request sent to page (' + clients.size + ' SSE client)');
    for (const res of [...clients]) {
      try { writeEvent(res, channel, args); }
      catch { clients.delete(res); }
    }
    return;
  }
  let queue = pageBacklog.get(token);
  if (!queue) pageBacklog.set(token, (queue = []));
  if (channel === '__filemeow:exec') hostLog('info', 'exec request queued for page (no SSE client yet)');
  queue.push({ channel, args });
  if (queue.length > 200) queue.shift();
}
electron.setEventSink(pushToPage);

electron.setFallbackInvoker(async (channel, wc, args) => {
  switch (channel) {
    case 'app:get-theme': return theme;
    case 'app:get-document-theme': return 'follow';
    case 'app:get-auto-save-default': return { on: false, updatedAt: 0 };
    case 'app:set-auto-save-default': return { on: false, updatedAt: 0 };
    case 'app:get-author-name': return 'FileMeow';
    case 'app:set-author-name': return args[0] || 'FileMeow';
    case 'app:set-document-theme': return args[0] || 'follow';
    case 'app:get-ai-panel-prefs':
      return { side: 'left', fontSize: 'default', customFontSize: 14, spellcheck: false, openInNewDocs: false, showAiSidebar: false };
    case 'app:set-ai-panel-prefs':
      return Object.assign({ side: 'left', fontSize: 'default', customFontSize: 14, spellcheck: false, openInNewDocs: false, showAiSidebar: false }, args[0] || {});
    case 'app:get-language': return 'zh';
    case 'app:language-changed': return null;
    case 'user:display-name': return 'FileMeow';
    case 'home:open-path': return null;
    case 'shell:open-external': return null;
    case 'slides:show-fullscreen': return null;
    default:
      if (!loggedUnhandled.has(channel)) {
        loggedUnhandled.add(channel);
        hostLog('warn', 'unhandled invoke channel: ' + channel + ' (from ' + (wc ? wc.token : '?') + ')');
      }
      throw new Error('未处理的 Office 通道：' + channel);
  }
});
electron.setFallbackSender((channel, _wc, args) => {
  if (!loggedUnhandled.has('send:' + channel)) {
    loggedUnhandled.add('send:' + channel);
    hostLog('info', 'unhandled ipcRenderer.send: ' + channel + ' args=' + args.length);
  }
});

electron.ipcMain.on('workbook:pending-edits', (event, count) => {
  const wc = event && event.sender;
  if (!wc || typeof count !== 'number' || !Number.isFinite(count)) return;
  pendingEdits.set(wc.token, Math.max(0, Math.floor(count)));
});

const slidesModule = await import('./vendor/main.mjs');
const sheetsModule = await import('./vendor/sheets-main.mjs');
const slidesHost = slidesModule.createOpenDeskOfficeSlidesHost({
  preloadPath: path.join(preloadDir, 'slides.cjs'),
  rendererFilePath: path.join(rendererDir, 'slides.html'),
  locale: 'zh-CN',
  mediaProtocol: electron.protocol,
});
const sheetsHost = sheetsModule.createOpenDeskOfficeSheetsHost({
  preloadPath: path.join(preloadDir, 'sheets.cjs'),
  rendererFilePath: path.join(rendererDir, 'sheets.html'),
  locale: 'zh-CN',
  mainOutputDir: rendererDir,
  ironCalcWasmPath: path.join(officeDir, 'assets', 'ironcalc.wasm'),
});
slidesHost.register();
sheetsHost.register();
hostLog('info', 'registered handlers: ' + electron.registeredChannels().length);

const MIME = {
  '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8',
  '.mjs': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8', '.wasm': 'application/wasm',
  '.ttf': 'font/ttf', '.otf': 'font/otf', '.woff': 'font/woff', '.woff2': 'font/woff2',
  '.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.gif': 'image/gif',
  '.webp': 'image/webp', '.svg': 'image/svg+xml', '.ico': 'image/x-icon',
  '.bmp': 'image/bmp', '.avif': 'image/avif', '.pdf': 'application/pdf',
  '.mp3': 'audio/mpeg', '.wav': 'audio/wav', '.ogg': 'audio/ogg', '.m4a': 'audio/mp4',
  '.mp4': 'video/mp4', '.webm': 'video/webm', '.mov': 'video/quicktime',
  '.map': 'application/json; charset=utf-8', '.txt': 'text/plain; charset=utf-8',
  '.xml': 'application/xml; charset=utf-8',
};

function sendJson(res, status, data) {
  const body = Buffer.from(JSON.stringify(data));
  res.writeHead(status, {
    'Content-Type': 'application/json; charset=utf-8',
    'Content-Length': body.length,
    'Cache-Control': 'no-store',
    'Access-Control-Allow-Origin': '*',
  });
  res.end(body);
}

function readBody(req, maxBytes = 256 * 1024 * 1024) {
  return new Promise((resolve, reject) => {
    const chunks = [];
    let total = 0;
    req.on('data', (chunk) => {
      total += chunk.length;
      if (total > maxBytes) { reject(new Error('Request body too large')); req.destroy(); return; }
      chunks.push(chunk);
    });
    req.on('end', () => resolve(Buffer.concat(chunks)));
    req.on('error', reject);
  });
}

function contentTypeFor(file) {
  return MIME[path.extname(file).toLowerCase()] || 'application/octet-stream';
}

function serveStatic(req, res, pathname) {
  if (!pathname.startsWith('/office/')) return false;
  let relative;
  try { relative = decodeURIComponent(pathname.slice('/office/'.length)); }
  catch { sendJson(res, 400, { ok: false, error: '无效路径' }); return true; }
  const target = path.resolve(officeDir, relative);
  const rootWithSep = officeDir.endsWith(path.sep) ? officeDir : officeDir + path.sep;
  if (target !== officeDir && !target.startsWith(rootWithSep)) {
    sendJson(res, 403, { ok: false, error: '禁止访问' });
    return true;
  }
  let stat;
  try { stat = fs.statSync(target); } catch { stat = null; }
  if (!stat || !stat.isFile()) { sendJson(res, 404, { ok: false, error: '资源不存在' }); return true; }
  const headers = {
    'Content-Type': contentTypeFor(target),
    'Accept-Ranges': 'bytes',
    'Cache-Control': /\/assets\//.test(pathname) && /\.[0-9a-zA-Z_-]{6,}\./.test(pathname)
      ? 'public, max-age=31536000, immutable' : 'no-cache',
    'Access-Control-Allow-Origin': '*',
  };
  const range = req.headers.range;
  if (range) {
    const m = /^bytes=(\d*)-(\d*)$/.exec(String(range));
    if (m) {
      let start = m[1] ? Number(m[1]) : 0;
      let end = m[2] ? Number(m[2]) : stat.size - 1;
      if (!m[1] && m[2]) { start = Math.max(0, stat.size - Number(m[2])); end = stat.size - 1; }
      start = Math.max(0, start); end = Math.min(end, stat.size - 1);
      if (start > end || start >= stat.size) {
        res.writeHead(416, { 'Content-Range': 'bytes */' + stat.size });
        res.end();
        return true;
      }
      headers['Content-Range'] = 'bytes ' + start + '-' + end + '/' + stat.size;
      headers['Content-Length'] = end - start + 1;
      res.writeHead(206, headers);
      if (req.method !== 'HEAD') fs.createReadStream(target, { start, end }).pipe(res);
      else res.end();
      return true;
    }
  }
  headers['Content-Length'] = stat.size;
  res.writeHead(200, headers);
  if (req.method !== 'HEAD') fs.createReadStream(target).pipe(res);
  else res.end();
  return true;
}

function pageStatus(token) {
  const wc = electron.getPage(token);
  if (!wc) return { ok: false, error: 'unknown page' };
  const kind = pageKinds.get(token);
  if (kind === 'sheets') return { ok: true, kind, dirty: (pendingEdits.get(token) || 0) > 0, pendingEdits: pendingEdits.get(token) || 0 };
  if (kind === 'slides') {
    return electron.invokeChannel('slides:is-dirty', wc, []).then((dirty) => ({ ok: true, kind, dirty: !!dirty }));
  }
  return { ok: true, kind, dirty: false };
}

async function savePage(token) {
  const wc = electron.getPage(token);
  if (!wc) throw new Error('未知的 Office 标签会话');
  const kind = pageKinds.get(token);
  if (kind === 'slides') {
    const result = await electron.invokeChannel('slides:save', wc, []);
    if (!result || result.ok === false) throw new Error((result && result.error) || 'PowerPoint 保存失败');
    wc.send('slides:host-saved');
    return { ok: true, kind, mode: 'direct' };
  }
  // Excel keeps the edit journal in the renderer.  The same menu action the
  // original Electron host sent on Ctrl+S runs the renderer's journal save.
  wc.send('menu:action', 'save');
  return { ok: true, kind, mode: 'renderer' };
}

function closePage(token) {
  electron.destroyPage(token);
  pendingEdits.delete(token);
  pageKinds.delete(token);
  pageBacklog.delete(token);
  const clients = sseClients.get(token);
  if (clients) {
    for (const res of [...clients]) { try { res.end(); } catch { /* gone */ } }
    sseClients.delete(token);
  }
}

const server = http.createServer(async (req, res) => {
  try {
    // Only the loopback editor pages served by this same host may drive RPC.
    // Browsers attach Origin to cross-site fetch/EventSource requests; a native
    // C# HttpWebRequest has no Origin header and is allowed as well.
    const originHeader = req.headers.origin;
    if (originHeader && originHeader !== ('http://' + (req.headers.host || ''))) {
      sendJson(res, 403, { ok: false, error: '仅允许本机编辑器页面访问' });
      return;
    }
    const u = new URL(req.url || '/', 'http://127.0.0.1');
    const pathname = u.pathname;
    const token = u.searchParams.get('page') || '';
    const kind = u.searchParams.get('kind') || '';
    if (req.method === 'OPTIONS') {
      res.writeHead(204, {
        'Access-Control-Allow-Origin': '*',
        'Access-Control-Allow-Headers': 'content-type',
        'Access-Control-Allow-Methods': 'GET,POST,OPTIONS',
      });
      res.end();
      return;
    }
    if (req.method === 'GET' && pathname === '/api/office/ping') {
      sendJson(res, 200, { ok: true, pid: process.pid, handlers: electron.registeredChannels().length });
      return;
    }
    if (req.method === 'GET' && pathname === '/api/office/events') {
      // Validate before switching protocols; a missing token is a client bug.
      if (!token) { sendJson(res, 400, { ok: false, error: '缺少 page' }); return; }
      getOrCreatePage(token, kind);
      res.writeHead(200, {
        'Content-Type': 'text/event-stream; charset=utf-8',
        'Cache-Control': 'no-cache',
        'Connection': 'keep-alive',
        'Access-Control-Allow-Origin': '*',
        'X-Accel-Buffering': 'no',
      });
      res.write(': connected\n\n');
      let set = sseClients.get(token);
      if (!set) sseClients.set(token, (set = new Set()));
      set.add(res);
      const queued = pageBacklog.get(token) || [];
      pageBacklog.delete(token);
      for (const evt of queued) { try { writeEvent(res, evt.channel, evt.args); } catch { /* gone */ } }
      req.on('close', () => {
        const s = sseClients.get(token);
        if (s) { s.delete(res); if (s.size === 0) sseClients.delete(token); }
      });
      return;
    }
    if (req.method === 'POST' && pathname === '/api/office/rpc') {
      if (!token) { sendJson(res, 400, { ok: false, error: '缺少 page' }); return; }
      const body = await readBody(req);
      const payload = JSON.parse(body.toString('utf8') || '{}');
      const wc = getOrCreatePage(token, kind || payload.kind);
      try {
        const decodedArgs = decodeWire(payload.args || []);
        let result;
        if (Array.isArray(decodedArgs)) result = await electron.invokeChannel(payload.channel, wc, decodedArgs);
        else result = await electron.invokeChannel(payload.channel, wc, [decodedArgs]);
        sendJson(res, 200, { ok: true, result: encodeWire(result === undefined ? null : result) });
      } catch (err) {
        if (String(err && err.message || '').startsWith('未处理的 Office 通道')) throw err;
        hostLog('error', 'rpc ' + payload.channel + ' failed: ' + (err && err.stack || err));
        sendJson(res, 200, { ok: false, error: String((err && err.message) || err) });
      }
      return;
    }
    if (req.method === 'POST' && pathname === '/api/office/send') {
      if (!token) { sendJson(res, 400, { ok: false, error: '缺少 page' }); return; }
      const body = await readBody(req);
      const payload = JSON.parse(body.toString('utf8') || '{}');
      const wc = getOrCreatePage(token, kind || payload.kind);
      electron.dispatchSend(payload.channel, wc, decodeWire(payload.args || []));
      sendJson(res, 200, { ok: true, result: null });
      return;
    }
    if (req.method === 'POST' && pathname === '/api/office/js-result') {
      if (!token) { sendJson(res, 400, { ok: false, error: '缺少 page' }); return; }
      const body = await readBody(req);
      const payload = JSON.parse(body.toString('utf8') || '{}');
      const accepted = electron.resolveJavaScript(payload.id, payload.ok === true,
        decodeWire(payload.result), payload.error || 'renderer evaluation failed');
      sendJson(res, 200, { ok: true, accepted });
      return;
    }
    if (req.method === 'GET' && pathname === '/api/office/status') {
      if (!token) { sendJson(res, 400, { ok: false, error: '缺少 page' }); return; }
      const status = await pageStatus(token);
      sendJson(res, 200, status);
      return;
    }
    if (req.method === 'POST' && pathname === '/api/office/save') {
      if (!token) { sendJson(res, 400, { ok: false, error: '缺少 page' }); return; }
      await readBody(req);
      try { sendJson(res, 200, await savePage(token)); }
      catch (err) {
        hostLog('error', 'save failed: ' + (err && err.stack || err));
        sendJson(res, 200, { ok: false, error: String((err && err.message) || err) });
      }
      return;
    }
    if (req.method === 'POST' && pathname === '/api/office/close') {
      if (token) closePage(token);
      await readBody(req);
      sendJson(res, 200, { ok: true });
      return;
    }
    if (req.method === 'POST' && pathname === '/api/office/theme') {
      const body = await readBody(req);
      let patch = {};
      try { patch = JSON.parse(body.toString('utf8') || '{}'); } catch { /* default */ }
      theme = patch.theme === 'light' ? 'light' : 'dark';
      for (const wc of electron.webContents.getAllWebContents()) wc.send('app:theme-changed', theme);
      sendJson(res, 200, { ok: true, theme });
      return;
    }
    if (req.method === 'GET' && pathname === '/api/office/media') {
      const mediaUrl = u.searchParams.get('url') || '';
      const media = await electron.invokeProtocol(mediaUrl);
      if (!media) { sendJson(res, 404, { ok: false, error: '媒体不存在' }); return; }
      res.writeHead(media.status, {
        'Content-Type': media.contentType,
        'Content-Length': media.body.length,
        'Cache-Control': 'no-store',
        'Access-Control-Allow-Origin': '*',
      });
      res.end(Buffer.from(media.body));
      return;
    }
    if (req.method === 'GET' || req.method === 'HEAD') {
      if (serveStatic(req, res, pathname)) return;
    }
    sendJson(res, 404, { ok: false, error: 'Not found' });
  } catch (err) {
    hostLog('error', 'http request failed: ' + (err && err.stack || err));
    try { if (!res.headersSent) sendJson(res, 500, { ok: false, error: String((err && err.message) || err) }); else res.end(); } catch { /* already closed */ }
  }
});

function encodeWire(value) {
  if (value === null || value === undefined) return value;
  if (Buffer.isBuffer(value) || value instanceof Uint8Array) {
    return { __filemeowBytes: Buffer.from(value.buffer, value.byteOffset, value.byteLength).toString('base64') };
  }
  if (Array.isArray(value)) return value.map(encodeWire);
  if (typeof value === 'object') {
    const out = {};
    for (const [k, v] of Object.entries(value)) out[k] = encodeWire(v);
    return out;
  }
  return value;
}
function decodeWire(value) {
  if (value === null || value === undefined) return value;
  if (Array.isArray(value)) return value.map(decodeWire);
  if (typeof value === 'object') {
    if (typeof value.__filemeowBytes === 'string') return Buffer.from(value.__filemeowBytes, 'base64');
    const out = {};
    for (const [k, v] of Object.entries(value)) out[k] = decodeWire(v);
    return out;
  }
  return value;
}

let port = 0;
async function listen() {
  for (let i = 0; i < 60; i++) {
    const candidate = preferredPort + i;
    try {
      await new Promise((resolve, reject) => {
        const onError = (err) => { server.off('listening', onOk); reject(err); };
        const onOk = () => { server.off('error', onError); resolve(); };
        server.once('error', onError);
        server.once('listening', onOk);
        server.listen(candidate, '127.0.0.1');
      });
      port = candidate;
      break;
    } catch (err) {
      if (err && err.code !== 'EADDRINUSE') throw err;
    }
  }
  if (!port) throw new Error('No free port for Office edit host');
  fs.mkdirSync(path.dirname(portFile), { recursive: true });
  fs.writeFileSync(portFile, String(port), 'utf8');
  hostLog('info', 'Office edit host listening on 127.0.0.1:' + port + ', office=' + officeRoot);
  console.log('OFFICE_HOST_READY ' + port);
}

const heartbeat = setInterval(() => {
  for (const set of sseClients.values()) {
    for (const res of [...set]) { try { res.write(': ping\n\n'); } catch { /* gone */ } }
  }
}, 20000);
heartbeat.unref?.();

let closing = false;
function closeHost() {
  if (closing) return; closing = true;
  try { fs.rmSync(portFile, { force: true }); } catch { /* noop */ }
  try { server.close(); } catch { /* noop */ }
  for (const wc of electron.webContents.getAllWebContents()) { try { wc.destroy(); } catch { /* noop */ } }
  setTimeout(() => process.exit(0), 50).unref?.();
}
process.on('SIGINT', closeHost);
process.on('SIGTERM', closeHost);

if (hasArg('--parent-pipe')) {
  process.stdin.resume();
  process.stdin.on('end', closeHost);
  process.stdin.on('close', closeHost);
  process.stdin.on('error', closeHost);
}

process.on('uncaughtException', (err) => hostLog('error', 'uncaughtException: ' + (err && err.stack || err)));
process.on('unhandledRejection', (err) => hostLog('error', 'unhandledRejection: ' + (err && err.stack || err)));

await listen();
