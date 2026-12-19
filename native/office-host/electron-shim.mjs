// Minimal Electron facade for running GenOffice's original main-process Office
// hosts in a plain Node.js sidecar.  It does NOT emulate a browser: renderers
// live in WebView2, while this process owns the workbook / presentation
// sessions, IPC handlers, file writes and host -> renderer events.
import fs from 'node:fs';
import path from 'node:path';
import { EventEmitter } from 'node:events';
import { pathToFileURL } from 'node:url';

let stateRoot = process.env.FILEMEOW_HOST_STATE || path.resolve('office-host-state');
let eventSink = null;
let logger = null;
let fallbackInvoke = null;
let fallbackSend = null;

function log(level, message) {
  if (logger) logger(level, message);
  else console.error('[office-host] ' + message);
}

export function configureHostState(root) {
  stateRoot = path.resolve(root);
  fs.mkdirSync(stateRoot, { recursive: true });
}

export function setEventSink(fn) { eventSink = fn; }
export function setHostLogger(fn) { logger = fn; }
export function setFallbackInvoker(fn) { fallbackInvoke = fn; }
export function setFallbackSender(fn) { fallbackSend = fn; }

const handlers = new Map();
const mainListeners = new Map();
const protocolHandlers = new Map();
const pages = new Map();      // page token -> FakeWebContents
const wcsById = new Map();    // numeric Electron id -> FakeWebContents
const jsWaiters = new Map();  // executeJavaScript request id -> waiter
let nextId = 1000;
let nextJsRequest = 1;

function makeEvent(sender, extra) {
  return Object.assign({
    sender,
    senderFrame: { url: sender ? sender.getURL() : '' },
    preventDefault() {},
    reply() {},
  }, extra || {});
}

export class FakeWebContents {
  constructor(token, id, url) {
    this.token = token;
    this.id = id;
    this.url = url;
    this._destroyed = false;
    this._events = new Map();
    this._windowOpenHandler = null;
    this.hostWebContents = { id: -1 };
    this.mainFrame = { url };
    this.session = fakeSession;
    this._jsSeq = 1;
  }
  getURL() { return this.url; }
  setURL(url) { this.url = url; this.mainFrame = { url }; }
  getType() { return 'webview'; }
  isDestroyed() { return this._destroyed; }
  isLoading() { return false; }
  isFocused() { return false; }
  getTitle() { return 'FileMeow Office'; }
  send(channel, ...args) {
    if (this._destroyed) return;
    if (eventSink) eventSink(this.token, channel, args);
  }
  executeJavaScript(code) {
    log('info', 'executeJavaScript on ' + this.token + ' (' + String(code || '').length + ' chars)');
    return new Promise((resolve, reject) => {
      const id = this.token + ':' + (this._jsSeq++);
      const timer = setTimeout(() => {
        jsWaiters.delete(id);
        reject(new Error('Office renderer executeJavaScript timed out'));
      }, 20000);
      jsWaiters.set(id, {
        wc: this,
        resolve: (value) => { clearTimeout(timer); resolve(value); },
        reject: (err) => { clearTimeout(timer); reject(err); },
      });
      this.send('__filemeow:exec', id, code);
    });
  }
  async executeJavaScriptInIsolatedWorld(_worldId, _scripts) { return null; }
  async insertCSS(_css) { return ''; }
  setWindowOpenHandler(handler) { this._windowOpenHandler = handler; }
  setPermissionRequestHandler() {}
  on(event, cb) {
    let set = this._events.get(event);
    if (!set) this._events.set(event, (set = new Set()));
    set.add(cb);
    return this;
  }
  addListener(event, cb) { return this.on(event, cb); }
  once(event, cb) {
    const wrapped = (...args) => { this.removeListener(event, wrapped); cb(...args); };
    return this.on(event, wrapped);
  }
  removeListener(event, cb) {
    const set = this._events.get(event);
    if (set) set.delete(cb);
    return this;
  }
  removeAllListeners(event) {
    if (event) this._events.delete(event); else this._events.clear();
    return this;
  }
  emit(event, ...args) {
    for (const cb of [...(this._events.get(event) || [])]) cb(...args);
    return true;
  }
  focus() {}
  close() { this.destroy(); }
  destroy() {
    if (this._destroyed) return;
    this._destroyed = true;
    for (const [id, waiter] of [...jsWaiters]) {
      if (waiter.wc === this) {
        jsWaiters.delete(id);
        waiter.reject(new Error('Office page was closed'));
      }
    }
    this.emit('destroyed');
    this._events.clear();
  }
  print() {}
  async printToPDF() { return Buffer.alloc(0); }
}

export function createPage(token, fileUrl) {
  const existing = pages.get(token);
  if (existing) return existing;
  const wc = new FakeWebContents(token, nextId++, fileUrl);
  pages.set(token, wc);
  wcsById.set(wc.id, wc);
  wc.once('destroyed', () => {
    pages.delete(token);
    wcsById.delete(wc.id);
  });
  return wc;
}

export function getPage(token) { return pages.get(token) || null; }
export function destroyPage(token) {
  const wc = pages.get(token);
  if (!wc) return false;
  wc.destroy();
  return true;
}
export function getPageFileUrl(kind, officeRoot) {
  const p = path.join(officeRoot, 'office', 'renderer', kind === 'slides' ? 'slides.html' : 'sheets.html');
  return pathToFileURL(p).href;
}

const appEmitter = new EventEmitter();
appEmitter.setMaxListeners(1000);

export const app = Object.assign(appEmitter, {
  isPackaged: false,
  getLocale: () => 'zh-CN',
  getSystemLocale: () => 'zh-CN',
  getPreferredSystemLanguages: () => ['zh-CN', 'en-US'],
  getLocaleCountryCode: () => 'CN',
  getName: () => 'FileMeow',
  getVersion: () => '2.1.1',
  getAppPath: () => process.cwd(),
  getPath(name) {
    const dir = path.join(stateRoot, String(name || 'data'));
    fs.mkdirSync(dir, { recursive: true });
    return dir;
  },
  whenReady: () => Promise.resolve(),
  quit: () => { shutdownRequested = true; },
  exit: () => { shutdownRequested = true; },
  setAppUserModelId: () => {},
  commandLine: { appendSwitch: () => {}, hasSwitch: () => false },
});

export let shutdownRequested = false;

export function resetShutdownRequest() { shutdownRequested = false; }

export const ipcMain = {
  handle(channel, fn) { handlers.set(channel, fn); },
  handleOnce(channel, fn) {
    handlers.set(channel, async (...args) => { handlers.delete(channel); return fn(...args); });
  },
  removeHandler(channel) { handlers.delete(channel); },
  on(channel, fn) {
    let list = mainListeners.get(channel);
    if (!list) mainListeners.set(channel, (list = []));
    list.push(fn);
    return this;
  },
  addListener(channel, fn) { return this.on(channel, fn); },
  once(channel, fn) {
    const wrapped = (...args) => {
      const list = mainListeners.get(channel) || [];
      const i = list.indexOf(wrapped);
      if (i >= 0) list.splice(i, 1);
      fn(...args);
    };
    return this.on(channel, wrapped);
  },
  removeListener(channel, fn) {
    const list = mainListeners.get(channel);
    if (!list) return this;
    const i = list.indexOf(fn);
    if (i >= 0) list.splice(i, 1);
    return this;
  },
  removeAllListeners(channel) { mainListeners.delete(channel); return this; },
};

export const webContents = {
  fromId: (id) => wcsById.get(id),
  getAllWebContents: () => [...wcsById.values()],
  getFocusedWebContents: () => [...wcsById.values()][0],
};

export const protocol = {
  registerSchemesAsPrivileged: () => {},
  handle: (scheme, fn) => { protocolHandlers.set(scheme, fn); },
  unhandle: (scheme) => { protocolHandlers.delete(scheme); },
  isProtocolHandled: async (scheme) => protocolHandlers.has(scheme),
};

export async function invokeProtocol(url) {
  let u;
  try { u = new URL(url); } catch { return null; }
  const scheme = u.protocol.replace(/:$/, '');
  const fn = protocolHandlers.get(scheme);
  if (!fn) return null;
  const res = await fn({ url, method: 'GET', headers: {} });
  if (!res) return null;
  const body = new Uint8Array(await res.arrayBuffer());
  return { status: res.status || 200, contentType: res.headers.get('content-type') || 'application/octet-stream', body };
}

const fakeSession = {
  protocol,
  setDisplayMediaRequestHandler: () => {},
  setPermissionRequestHandler: () => {},
  setPermissionCheckHandler: () => {},
  clearCache: async () => {},
};
export const session = {
  defaultSession: fakeSession,
  fromPartition: () => fakeSession,
};

export const dialog = {
  showOpenDialog: async () => ({ canceled: true, filePaths: [] }),
  showOpenDialogSync: () => undefined,
  showSaveDialog: async () => ({ canceled: true, filePath: undefined }),
  showSaveDialogSync: () => undefined,
  showMessageBox: async () => ({ response: 0, checkboxChecked: false }),
  showMessageBoxSync: () => 0,
  showErrorBox: () => {},
};

export const shell = {
  openExternal: async () => {},
  openPath: async () => '',
  showItemInFolder: () => {},
  trashItem: async () => {},
};

export const screen = {
  getPrimaryDisplay: () => ({
    id: 1,
    bounds: { x: 0, y: 0, width: 1920, height: 1080 },
    workArea: { x: 0, y: 0, width: 1920, height: 1040 },
    workAreaSize: { width: 1920, height: 1040 },
    scaleFactor: 1,
  }),
  getAllDisplays: () => [],
  getDisplayMatching: () => screen.getPrimaryDisplay(),
  on: () => {},
};

export const systemPreferences = {
  getAccentColor: () => '0078d4',
  isDarkMode: () => true,
  getMediaAccessStatus: () => 'granted',
  askForMediaAccess: async () => true,
  on: () => {},
};

function emptyImage() {
  return {
    isEmpty: () => true, toPNG: () => Buffer.alloc(0), toJPEG: () => Buffer.alloc(0),
    toDataURL: () => '', getSize: () => ({ width: 0, height: 0 }), getScaleFactors: () => [1],
    resize: () => emptyImage(), crop: () => emptyImage(), setTemplateImage: () => {},
  };
}
export const nativeImage = {
  createFromBuffer: emptyImage, createFromDataURL: emptyImage,
  createEmpty: emptyImage, createFromPath: emptyImage,
  createFromBitmap: emptyImage, createThumbnailFromPath: async () => emptyImage(),
};

export const clipboard = {
  _text: '', _buffers: new Map(), _html: '', _rtf: '',
  readText: () => clipboard._text,
  writeText: (text) => { clipboard._text = String(text); },
  readBuffer: (format) => clipboard._buffers.get(format) || Buffer.alloc(0),
  writeBuffer: (format, buf) => { clipboard._buffers.set(format, Buffer.from(buf)); },
  readImage: emptyImage, writeImage: () => {},
  readHTML: () => clipboard._html, writeHTML: (html) => { clipboard._html = String(html); },
  readRTF: () => clipboard._rtf, writeRTF: (rtf) => { clipboard._rtf = String(rtf); },
  has: (format) => clipboard._buffers.has(format),
  availableFormats: () => [...clipboard._buffers.keys()],
  clear: () => { clipboard._text = ''; clipboard._buffers.clear(); clipboard._html = ''; clipboard._rtf = ''; },
};

export const desktopCapturer = { getSources: async () => [] };
export const net = {
  fetch: (...args) => globalThis.fetch(...args),
  request: () => ({ on: () => {}, end: () => {}, abort: () => {}, setHeader: () => {} }),
  isOnline: () => true,
};
export const Menu = {
  setApplicationMenu: () => {},
  buildFromTemplate: () => ({ popup: () => {}, closePopup: () => {} }),
};
export const WebContentsView = class extends FakeWebContents {
  constructor() { super('internal', nextId++, 'about:blank'); }
};
export const BrowserWindow = class {
  constructor() {
    this.webContents = new FakeWebContents('window-' + nextId, nextId++, 'about:blank');
    this._events = new EventEmitter();
  }
  static fromWebContents() { return null; }
  static getFocusedWindow() { return null; }
  static getAllWindows() { return []; }
  isDestroyed() { return true; }
  isFocused() { return false; }
  isMinimized() { return false; }
  show() {}
  hide() {}
  focus() {}
  close() {}
  restore() {}
  on(...args) { this._events.on(...args); }
  once(...args) { this._events.once(...args); }
  removeListener(...args) { this._events.removeListener(...args); }
};
export const ipcRenderer = {
  invoke: async () => null, send: () => {}, sendSync: () => undefined,
  on: () => {}, once: () => {}, removeListener: () => {}, removeAllListeners: () => {},
};
export const webUtils = { getPathForFile: () => '' };

export function dispatchSend(channel, sender, args) {
  const list = mainListeners.get(channel) || [];
  for (const fn of [...list]) {
    try { fn(makeEvent(sender), ...args); }
    catch (err) { log('error', 'ipcMain.on ' + channel + ' failed: ' + (err && err.stack || err)); }
  }
  if (fallbackSend) {
    try { fallbackSend(channel, sender, args); } catch { /* optional fallback */ }
  }
}

export async function invokeChannel(channel, sender, args) {
  const fn = handlers.get(channel);
  if (fn) return await fn(makeEvent(sender), ...args);
  if (fallbackInvoke) return await fallbackInvoke(channel, sender, args);
  throw new Error('No handler registered for channel: ' + channel);
}

export async function rpcFromRenderer(token, channel, args) {
  const wc = pages.get(token);
  if (!wc) throw new Error('Unknown Office WebView page');
  return await invokeChannel(channel, wc, args || []);
}

export function sendToPage(token, channel, args) {
  const wc = pages.get(token);
  if (!wc) return false;
  wc.send(channel, ...(args || []));
  return true;
}

export function resolveJavaScript(id, ok, value, error) {
  const waiter = jsWaiters.get(id);
  if (!waiter) return false;
  jsWaiters.delete(id);
  if (ok) waiter.resolve(value);
  else {
    log('warn', 'executeJavaScript failed: ' + (error || 'unknown error'));
    waiter.reject(new Error(error || 'executeJavaScript failed'));
  }
  return true;
}

export function registeredChannels() { return [...handlers.keys()]; }
export function hasChannel(channel) { return handlers.has(channel); }
