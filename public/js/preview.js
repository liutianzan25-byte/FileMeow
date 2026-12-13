import { el, dirName, joinPath } from './util.js';
import { fileKind } from './icons.js';
import { api } from './api.js';
import { state, touchTab } from './state.js';
import { toast, errorBlock, spinnerBlock } from './ui.js';
import * as editor from './editor.js';

import { renderMarkdown } from './render/markdown.js';
import { renderCode } from './render/code.js';
import { renderCsv, renderSheet, renderJson } from './render/data.js';
import { renderPdf, renderDocx, renderPptx, renderHtml, renderNotebook } from './render/docs.js';
import { renderArchive, renderUnsupported } from './render/archive.js';
import { renderOffice } from './render/office.js';

const REGISTRY = {
  markdown: renderMarkdown,
  code: renderCode,
  json: renderJson,
  csv: renderCsv,
  sheet: renderSheet,
  pdf: renderPdf,
  docx: renderDocx,
  pptx: renderPptx,
  html: renderHtml,
  notebook: renderNotebook,
  archive: renderArchive,
  office: renderOffice,
  unsupported: renderUnsupported,
};

const UNSUPPORTED_EXT = new Set(['doc', 'ppt', 'rar', '7z', 'bz2', 'xz', 'odt', 'ods', 'odp', 'rtf', 'psd', 'ai', 'eps', 'heic', 'dmg', 'iso', 'exe', 'dll', 'so', 'dylib', 'sqlite', 'sqlite3', 'db']);

export function pickRenderer(tab) {
  if (tab.forceRenderer && REGISTRY[tab.forceRenderer]) return tab.forceRenderer;
  const k = fileKind(tab.name, tab.ext);
  const ext = (tab.ext || '').toLowerCase();
  // The Electron shell hosts all three editors. The WebView2 bridge currently
  // ports only the Word desktop API (window.wordDesktop), so Excel and PowerPoint
  // stay on the read-only previews there instead of opening a broken editor.
  if (['xlsx', 'xlsm', 'docx', 'pptx'].includes(ext)) {
    const desktopOffice = !!window.peekDesktop?.officeRoot;
    const hostOffice = !!window.__filemeowOfficeRoot && ext === 'docx' && !tab.officeDisabled;
    if (desktopOffice || hostOffice) return 'office';
  }
  if (UNSUPPORTED_EXT.has(ext) && !tab.meta?.content) {
    return 'unsupported';
  }
  if (tab.meta?.kind === 'huge') return 'unsupported';
  switch (k.kind) {
    case 'markdown': return 'markdown';
    case 'json': return 'json';
    case 'notebook': return 'notebook';
    case 'table': return 'csv';
    case 'sheet': return 'sheet';
    case 'doc': return ext === 'docx' ? 'docx' : 'unsupported';
    case 'slides': return ext === 'pptx' ? 'pptx' : 'unsupported';
    case 'pdf': return 'pdf';
    case 'html': return 'html';
    case 'zip': return 'archive';
    // Image / audio / video / font / binary previews are intentionally not
    // supported: show the file-information placeholder instead.
    case 'image': case 'audio': case 'video': case 'font': case 'binary': return 'unsupported';
    default:
      if (tab.meta && tab.meta.kind === 'binary') return 'unsupported';
      return 'code';
  }
}

let current = null;
let currentToken = 0;
let pane = null;

export function initPreview(paneEl) { pane = paneEl; }

const toolbarHost = () => document.getElementById('render-tools');

export function clearToolbar() {
  const host = toolbarHost();
  if (host) host.innerHTML = '';
}

export function disposeCurrent() {
  if (current?.handle?.dispose) {
    try { current.handle.dispose(); } catch { /* renderer already torn down */ }
  }
  if (current?.controller) current.controller.abort();
  current = null;
  clearToolbar();
}

/**
 * Remember where the reader was in a preview, so switching back to the tab (or
 * returning from source mode) lands on the same spot instead of the top.
 * Callers must invoke this while the pane is still visible: hiding it first
 * would reset the scroller to 0.
 */
export function saveScroll() {
  if (!current || !current.handle?.scrollTop) return;
  const tab = state.tabs.find((t) => t.id === current.tabId);
  if (!tab) return;
  const top = current.handle.scrollTop();
  if (Number.isFinite(top)) tab.previewState.scroll = top;
}

function makeCtx(tab, controller, rendererName) {
  const sep = state.boot?.sep || '\\';
  const baseDir = tab.path ? dirName(tab.path) : null;
  const ctx = {
    tab,
    container: null,
    path: tab.path,
    name: tab.name,
    ext: tab.ext,
    kind: fileKind(tab.name, tab.ext).kind,
    meta: tab.meta,
    text: tab.meta?.content ?? '',
    settings: state.settings,
    signal: controller.signal,
    langOverride: tab.langOverride || null,
    pendingHash: tab.pendingHash || null,
    rendererName,
    rawUrl: (p) => api.rawUrl(p),
    resolve: (rel) => {
      if (!rel) return null;
      if (/^[a-zA-Z][a-zA-Z0-9+.-]*:/.test(rel) || rel.startsWith('//')) return null;
      if (!baseDir) return null;
      const clean = rel.split('?')[0].split('#')[0];
      if (/^[A-Za-z]:[\\/]/.test(clean) || clean.startsWith('/')) return clean;
      return joinPath(baseDir, clean.replace(/\//g, sep), sep);
    },
    openPath: (p, opts = {}) => window.__peekOpen?.(p, opts),
    reveal: () => tab.path ? api.reveal(tab.path).catch((e) => toast('定位失败', { msg: e.message, kind: 'error' })) : null,
    getText: () => (tab.doc ? tab.doc.getValue() : (tab.meta?.content ?? '')),
    setText: (text, opts = {}) => {
      editor.updateDocValue(tab, text);
      tab.textVersion = (tab.textVersion || 0) + 1;
      tab.dirty = true;
      touchTab(tab.id);
      if (!opts.silent) scheduleLive(tab);
      window.__peekDirty?.(tab);
    },
    setMode: (m) => window.__peekSetMode?.(m),
    setSetting: (patch) => window.__peekSetSetting?.(patch),
    reportStats: (stats) => {
      tab.stats = { ...(tab.stats || {}), ...stats };
      window.__peekStats?.(tab);
    },
    forceRenderer: (name) => {
      tab.forceRenderer = name;
      tab.previewState = {};
      renderActive(tab, { keepScroll: false });
    },
    getBuffer: async (limit = null) => {
      if (tab.localFile) {
        const b = await tab.localFile.arrayBuffer();
        return limit ? b.slice(0, limit) : b;
      }
      if (!tab.path) throw new Error('没有可读取的文件');
      const headers = limit ? { Range: `bytes=0-${limit - 1}` } : {};
      const res = await fetch(api.rawUrl(tab.path), { headers, signal: controller.signal });
      if (!res.ok && res.status !== 206) throw new Error(`读取失败 (${res.status})`);
      return res.arrayBuffer();
    },
  };
  return ctx;
}

export async function renderActive(tab, { keepScroll = true } = {}) {
  if (!pane) return;
  // The editor owns the live text of an editable tab; the snapshot the
  // renderers read from is refreshed here, once per preview build and only when
  // the buffer changed (see onEditorChange in main.js). Without the version
  // check every tab activation copied the whole document.
  if (tab && tab.doc && tab.textVersion !== tab.syncedVersion) {
    try {
      tab.meta = { ...(tab.meta || {}), content: tab.doc.getValue() };
      tab.syncedVersion = tab.textVersion;
    } catch { /* doc detached */ }
  }
  const token = ++currentToken;
  const sameTab = !!current && current.tabId === tab?.id;
  const prevScroll = keepScroll && sameTab ? current.handle?.scrollTop?.() : null;
  // Cross-tab switches pass keepScroll:false (there is no live handle for the
  // incoming tab), yet the incoming tab still has a remembered position.
  const hasAnchor = !!tab?.pendingHash;
  const restore = prevScroll != null
    ? prevScroll
    : (!hasAnchor && Number.isFinite(tab?.previewState?.scroll) ? tab.previewState.scroll : null);
  disposeCurrent();
  pane.innerHTML = '';
  clearToolbar();

  if (!tab) return;

  if (tab.loading) {
    pane.append(spinnerBlock(`正在读取 ${tab.name}…`));
    return;
  }
  if (tab.error) {
    pane.append(errorBlock('无法打开文件', tab.error, [
      { label: '重试', primary: true, run: () => window.__peekReload?.(tab) },
      { label: '在资源管理器中显示', run: () => tab.path && api.reveal(tab.path) },
    ]));
    return;
  }

  const controller = new AbortController();
  const rendererName = pickRenderer(tab);
  const fn = REGISTRY[rendererName] || renderCode;
  const holder = el('div', { style: { display: 'contents' } });
  pane.append(holder);
  const ctx = makeCtx(tab, controller, rendererName);
  ctx.container = holder;
  // The anchor is honoured once; later renders of this tab must not jump back.
  tab.pendingHash = null;

  current = { tabId: tab.id, controller, handle: null, rendererName };

  try {
    const handle = await fn(ctx);
    if (token !== currentToken || controller.signal.aborted) {
      handle?.dispose?.();
      return;
    }
    current.handle = handle || {};
    tab.rendererName = rendererName;
    // Merge the renderer's second toolbar row into the shell path bar so a
    // preview only ever uses one line of chrome.
    const rendererToolbar = pane.querySelector('.pane-toolbar');
    const host = toolbarHost();
    if (rendererToolbar && host) host.append(rendererToolbar);
    if (restore != null && current.handle.restoreScroll) {
      const paint = () => {
        if (token !== currentToken) return;
        current.handle?.restoreScroll?.(restore);
      };
      paint();
      requestAnimationFrame(paint);
    }
    window.__peekOutline?.(current.handle.outline || [], tab);
    window.__peekRendered?.(tab, rendererName);
  } catch (err) {
    if (controller.signal.aborted || token !== currentToken) return;
    if (err.name === 'AbortError') return;
    pane.innerHTML = '';
    pane.append(errorBlock('渲染失败', `${err.message}`, [
      { label: '查看源码', primary: true, run: () => window.__peekSetMode?.('source') },
      { label: '重试', run: () => renderActive(tab, { keepScroll: false }) },
    ]));
    window.__peekOutline?.([], tab);
  }
}

const liveTimers = new Map();
function scheduleLive(tab) {
  if (tab.mode !== 'split') return;
  const live = ['markdown', 'json', 'csv', 'html', 'code', 'notebook'];
  if (!live.includes(tab.rendererName)) return;
  clearTimeout(liveTimers.get(tab.id));
  liveTimers.set(tab.id, setTimeout(() => {
    liveTimers.delete(tab.id);
    if (state.activeId !== tab.id) return;
    // renderActive() refreshes tab.meta.content from the editor doc itself.
    renderActive(tab, { keepScroll: true });
  }, 420));
}

export function liveUpdate(tab) { scheduleLive(tab); }

export function currentHandle() { return current?.handle || null; }
export function currentRenderer() { return current?.rendererName || null; }
