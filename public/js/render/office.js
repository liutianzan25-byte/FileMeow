// FileMeow — Office preview renderer using the embedded open-source editors.
// Renders xlsx/docx/pptx inside a <webview> driven by the Electron office host.
// Each editor gets the FileMeow lite chrome injected after load: a compact
// single-row bar plus only the commands this app exposes.
//
// The editors stay alive per tab while another tab is active.  A <webview>'s
// guest is destroyed as soon as the element leaves the document, so the editor
// wrappers live in one persistent overlay layer (a child of #viewport) and are
// only shown/hidden.  Tearing the webview down on every tab switch used to
// throw away unsaved document state and reload the whole engine on the way
// back; hiding keeps undo history, caret, scroll position and edits intact.

import { readWorkbookConditionalFormatting } from './cf.js';

function toFileUrl(p) {
  let s = String(p).replace(/\\/g, '/');
  if (!s.startsWith('/')) s = '/' + s;
  return 'file://' + encodeURI(s).replace(/\?/g, '%3F').replace(/#/g, '%23');
}

function editorKind(ext) {
  if (ext === 'xlsx' || ext === 'xlsm') return 'sheets';
  if (ext === 'docx') return 'word';
  if (ext === 'pptx') return 'slides';
  return null;
}

const liveViews = new Map(); // tabId -> { wrap, wv, kind, path, pageUrl }
let layer = null;

function ensureLayer() {
  if (layer && layer.isConnected) return layer;
  layer = document.createElement('div');
  layer.id = 'fp-office-layer';
  layer.setAttribute('aria-hidden', 'false');
  layer.style.cssText = 'position:absolute;inset:0;display:none;flex-direction:column;z-index:3;background:var(--bg,#101317);';
  const host = document.getElementById('viewport') || document.body;
  host.appendChild(layer);
  return layer;
}

function showEntry(entry) {
  const el = ensureLayer();
  el.style.display = 'flex';
  for (const other of liveViews.values()) {
    if (other !== entry) other.wrap.style.display = 'none';
  }
  entry.wrap.style.display = 'flex';
}

function hideEntry(entry) {
  try { entry.wrap.style.display = 'none'; } catch { /* gone */ }
  if (!layer) return;
  const anyVisible = [...liveViews.values()].some((v) => v.wrap.style.display !== 'none');
  if (!anyVisible) layer.style.display = 'none';
  if (window.__filemeowOffice?.webview === entry.wv) window.__filemeowOffice = null;
}

export function officeViewForTab(tabId) {
  return liveViews.get(tabId) || null;
}

export function releaseOfficeTab(tabId) {
  const entry = liveViews.get(tabId);
  if (!entry) return;
  liveViews.delete(tabId);
  if (window.__filemeowOffice?.webview === entry.wv) window.__filemeowOffice = null;
  try { entry.wv.remove(); } catch { /* already gone */ }
  try { entry.wrap.remove(); } catch { /* already gone */ }
  if (layer && !layer.children.length) layer.style.display = 'none';
}

export async function renderOffice(ctx) {
  const { ext, path: filePath, tab } = ctx;
  const kind = editorKind((ext || '').toLowerCase());
  const root = window.peekDesktop?.officeRoot;
  if (!kind) throw new Error('不支持的 Office 格式');
  if (!root) throw new Error('Office 编辑器不可用（仅桌面模式支持）');
  if (window.peekDesktop && window.peekDesktop.officeRuntime === false) {
    throw new Error('Office 运行时未安装：请从 GitHub Releases 下载 FileMeow-office-runtime.zip 并解压到项目根目录');
  }
  if (!filePath) throw new Error('缺少文件路径');

  const key = tab?.id ?? filePath;

  // Re-show the still-live editor for this tab (undo history / caret / scroll /
  // unsaved edits are preserved because the webview never left the document).
  const cached = liveViews.get(key);
  if (cached && cached.kind === kind && cached.path === filePath && cached.wrap?.isConnected) {
    window.__filemeowOffice = { webview: cached.wv, kind, pageUrl: cached.pageUrl };
    showEntry(cached);
    return {
      outline: [],
      dispose() { hideEntry(cached); },
    };
  }
  if (cached) releaseOfficeTab(key);

  const wrap = document.createElement('div');
  wrap.className = 'office-viewer';
  wrap.style.cssText = 'flex:1 1 auto;min-height:0;position:relative;display:flex;background:var(--bg,#101317);';

  const wv = document.createElement('webview');
  wv.setAttribute('partition', 'persist:filemeow-office');
  wv.setAttribute('preload', toFileUrl(root + '\\office\\preload\\' + kind + '.cjs'));
  wv.setAttribute('webpreferences', 'contextIsolation=yes,nodeIntegration=no,sandbox=yes');
  wv.setAttribute('allowpopups', 'false');
  wv.style.cssText = 'width:100%;height:100%;border:0;display:flex;background:transparent;';
  const pageUrl = toFileUrl(root + '\\office\\renderer\\' + kind + '.html');
  const peekTheme = document.documentElement.dataset.theme === 'light' ? 'light' : 'dark';
  // The main process polls the guest's dirty state and echoes this tab id back
  // to this window, so the tab strip can show the unsaved dot for Office files
  // exactly like it does for text tabs.
  wv.setAttribute('src', pageUrl + '?file=' + encodeURIComponent(filePath)
    + '&peekTheme=' + peekTheme
    + '&peekTab=' + encodeURIComponent(String(tab?.id ?? '')));

  const entry = { wrap, wv, kind, path: filePath, pageUrl };
  const liteUrl = new URL('./compact/' + kind + '.js', import.meta.url).href;
  let liteCode = null;
  let cfPayloadPromise = null;
  const loadCfPayload = () => {
    if (kind !== 'sheets') return Promise.resolve(null);
    if (!cfPayloadPromise) cfPayloadPromise = readWorkbookConditionalFormatting(ctx).catch(() => null);
    return cfPayloadPromise;
  };
  const injectLite = async () => {
    try {
      if (!liteCode) liteCode = await (await fetch(liteUrl)).text();
      await wv.executeJavaScript(liteCode, true);
      // The spreadsheet engine does not import <conditionalFormatting>; hand it
      // the rules parsed from the package so data bars / highlights render.
      const payload = await loadCfPayload();
      if (payload) {
        await wv.executeJavaScript(`window.__fpApplyCF && window.__fpApplyCF(${JSON.stringify(payload)})`, true);
      }
    } catch (err) {
      console.warn('[filemeow] lite chrome injection failed', err);
    }
  };
  wv.addEventListener('dom-ready', () => { setTimeout(injectLite, 40); });
  wv.addEventListener('did-navigate', () => { setTimeout(injectLite, 120); });
  wv.addEventListener('destroyed', () => {
    if (liveViews.get(key) === entry) liveViews.delete(key);
  });

  wrap.appendChild(wv);
  ensureLayer().appendChild(wrap);
  liveViews.set(key, entry);
  window.__filemeowOffice = { webview: wv, kind, pageUrl };
  showEntry(entry);
  return {
    outline: [],
    dispose() { hideEntry(entry); },
  };
}
