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
import { pickOfficeEvictions } from './budget.js';

// Every live Office tab is a whole embedded editor in its own renderer process
// (the bundled GenOffice engines baseline around 150-250 MB per document).  A
// handful stay alive so tab switching is instant; beyond that the oldest clean
// documents are released and reload when they are activated again.
const OFFICE_LIVE_LIMIT = 3;
const OFFICE_IDLE_RELEASE_MS = 60_000;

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

const liveViews = new Map(); // tabId -> { wrap, wv, kind, path, pageUrl, usedAt }
// Tab ids that currently own an editor, least recently used first.
const liveOrder = [];
let layer = null;

function touchEntry(key) {
  const at = liveOrder.indexOf(key);
  if (at >= 0) liveOrder.splice(at, 1);
  liveOrder.push(key);
}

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
  entry.usedAt = Date.now();
  for (const [key, view] of liveViews) {
    if (view === entry) { touchEntry(key); break; }
  }
  // Save/print act on this global, so it must follow the visible editor — not
  // stay on whichever view happened to be created last.
  window.__filemeowOffice = {
    webview: entry.wv || null,
    frame: entry.frame || null,
    kind: entry.kind,
    pageUrl: entry.pageUrl,
    execute: entry.execute,
  };
}

function hideEntry(entry) {
  try { entry.wrap.style.display = 'none'; } catch { /* gone */ }
  if (!layer) return;
  const anyVisible = [...liveViews.values()].some((v) => v.wrap.style.display !== 'none');
  if (!anyVisible) layer.style.display = 'none';
  // Clear only when the global still points at this entry (webview host or frame).
  const current = window.__filemeowOffice;
  if (current && ((entry.wv && current.webview === entry.wv) || (entry.frame && current.frame === entry.frame))) {
    window.__filemeowOffice = null;
  }
}

export function officeViewForTab(tabId) {
  return liveViews.get(tabId) || null;
}

/**
 * Wait for the editor shell to mount inside the frame. If it never does, show a
 * retry / read-only choice instead of an endless blank pane — the WebView2 bridge
 * is new, and a failed editor should never look like a broken file.
 */
function armReadyWatch(entry, tab, frame, wrap) {
  const started = Date.now();
  entry.readyCheck = setInterval(() => {
    let doc = null;
    try { doc = frame.contentWindow?.document; } catch { /* navigating */ }
    if (doc && (doc.querySelector('.app') || doc.querySelector('.app-shell'))) {
      clearInterval(entry.readyCheck);
      entry.readyCheck = null;
      startDirtyPoll(entry, tab);
      return;
    }
    if (Date.now() - started < 12000) return;
    clearInterval(entry.readyCheck);
    entry.readyCheck = null;
    showEditorFallback(entry, tab, wrap);
  }, 500);
}

function showEditorFallback(entry, tab, wrap) {
  if (entry.fallbackShown) return;
  entry.fallbackShown = true;
  const box = document.createElement('div');
  box.style.cssText = 'position:absolute;inset:0;display:flex;align-items:center;justify-content:center;'
    + 'background:var(--bg,#101317);z-index:2;';
  box.innerHTML = '<div style="max-width:460px;padding:22px 24px;border:1px solid var(--line,#2a2f37);'
    + 'border-radius:10px;background:var(--panel,#161a1f);color:var(--txt,#e6e9ef);font-size:13px;line-height:1.7">'
    + '<div style="font-weight:600;margin-bottom:8px">Office 编辑器没有加载出来</div>'
    + '<div style="color:var(--dim,#9aa4b2);margin-bottom:14px">可以重试、运行自检，或改为只读预览。</div>'
    + '<pre data-role="report" hidden style="display:none;max-height:220px;overflow:auto;margin:0 0 14px;padding:10px;'
    + 'border-radius:6px;background:var(--bg,#101317);color:var(--dim,#9aa4b2);font-size:12px;white-space:pre-wrap"></pre>'
    + '<div style="display:flex;gap:8px;justify-content:flex-end">'
    + '<button data-act="retry" style="padding:6px 12px;border-radius:6px;border:1px solid var(--line,#2a2f37);'
    + 'background:transparent;color:inherit;cursor:pointer">重试</button>'
    + '<button data-act="selftest" style="padding:6px 12px;border-radius:6px;border:1px solid var(--line,#2a2f37);'
    + 'background:transparent;color:inherit;cursor:pointer">自检</button>'
    + '<button data-act="readonly" style="padding:6px 12px;border-radius:6px;border:1px solid var(--accent,#4c8dff);'
    + 'background:var(--accent,#4c8dff);color:#fff;cursor:pointer">只读打开</button>'
    + '</div></div>';
  box.addEventListener('click', async (e) => {
    const btn = e.target.closest('button');
    if (!btn) return;
    const act = btn.dataset.act;
    if (act === 'retry') {
      box.remove();
      entry.fallbackShown = false;
      try { if (entry.frame) entry.frame.src = entry.frame.src; } catch { /* frame gone */ }
      return;
    }
    if (act === 'selftest') {
      const pre = box.querySelector('[data-role="report"]');
      if (!pre) return;
      pre.hidden = false;
      pre.style.display = 'block';
      pre.textContent = '正在自检…';
      try {
        const res = await fetch('/api/office/selftest');
        const data = await res.json();
        const lines = (data.checks || []).map((c) => `${c.ok ? '✓' : '✗'} ${c.name}${c.detail ? '  ' + c.detail : ''}`);
        pre.textContent = (data.ok ? '自检通过\n' : '自检发现问题\n') + lines.join('\n')
          + '\n\n把这段内容发给开发者可以定位问题。';
      } catch (err) {
        pre.textContent = '自检请求失败：' + (err?.message || err);
      }
      return;
    }
    window.__filemeowReadOnlyFallback?.(tab?.id);
  });
  wrap.appendChild(box);
}

export function releaseOfficeTab(tabId) {
  const entry = liveViews.get(tabId);
  if (!entry) return;
  liveViews.delete(tabId);
  if (entry.dirtyTimer) { clearInterval(entry.dirtyTimer); entry.dirtyTimer = null; }
  if (entry.readyCheck) { clearInterval(entry.readyCheck); entry.readyCheck = null; }
  const at = liveOrder.indexOf(tabId);
  if (at >= 0) liveOrder.splice(at, 1);
  const current = window.__filemeowOffice;
  if (current && ((entry.wv && current.webview === entry.wv) || (entry.frame && current.frame === entry.frame))) {
    window.__filemeowOffice = null;
  }
  try { entry.wv?.remove(); } catch { /* already gone */ }
  try { entry.frame?.remove(); } catch { /* already gone */ }
  try { entry.wrap.remove(); } catch { /* already gone */ }
  if (layer && !layer.children.length) layer.style.display = 'none';
}

/**
 * Dirty tracking without Electron's main-process poll: the injected chrome
 * publishes a document signature (`window.__fpDocHash`), so a frame can be
 * polled directly. Comparing against the hash captured at open/save keeps the
 * tab dot honest even after Ctrl+Z back to the saved text.
 */
function startDirtyPoll(entry, tab) {
  if (!tab || entry.dirtyTimer) return;
  entry.dirtyTimer = setInterval(() => {
    Promise.resolve(entry.execute('window.__fpDocHash ? window.__fpDocHash() : null'))
      .then((hash) => {
        if (!hash || typeof hash !== 'string') return;
        if (tab.savedHash == null) { tab.savedHash = hash; return; }
        const dirty = hash !== tab.savedHash;
        if (dirty === tab.dirty) return;
        tab.dirty = dirty;
        window.__peekDirty?.(tab);
      })
      .catch(() => { /* editor still booting */ });
  }, 1200);
}

/**
 * Release the least recently used Office editors above `limit`.
 *
 * Only callers that can prove a document is clean may release it: the embedded
 * editors keep unsaved edits in memory, so tearing an editor down is data loss.
 * `minIdleMs` gives the main process's dirty poll time to catch up before an
 * inactive document becomes a candidate.
 *
 * @param {{keep?: string|null, limit?: number, minIdleMs?: number, canRelease?: (tabId: string) => boolean}} [opts]
 * @returns {number} how many editors were released.
 */
export function pruneOfficeViews({ keep = null, limit = OFFICE_LIVE_LIMIT, minIdleMs = OFFICE_IDLE_RELEASE_MS, canRelease = null } = {}) {
  const entries = liveOrder.filter((id) => liveViews.has(id)).map((id) => ({ id, usedAt: liveViews.get(id).usedAt || 0 }));
  const now = Date.now();
  const doomed = pickOfficeEvictions(entries, keep, limit, ({ id, usedAt }) => {
    if (now - usedAt < minIdleMs) return false;
    if (typeof canRelease !== 'function') return true;
    try { return canRelease(id) === true; } catch { return false; }
  });
  for (const id of doomed) releaseOfficeTab(id);
  return doomed.length;
}

export function liveOfficeCount() {
  return liveViews.size;
}

export async function renderOffice(ctx) {
  const { ext, path: filePath, tab } = ctx;
  const kind = editorKind((ext || '').toLowerCase());
  const frameMode = typeof window.chrome !== 'undefined' && !!window.chrome.webview;
  const root = window.peekDesktop?.officeRoot;
  if (!kind) throw new Error('不支持的 Office 格式');
  // Electron needs the desktop bridge + runtime; the WebView2 host serves the
  // renderer from /office and injects the word-desktop shim instead.
  if (!frameMode && !root) throw new Error('Office 编辑器不可用（仅桌面模式支持）');
  if (frameMode && kind !== 'word') {
    // Only the Word host bridge is ported so far (window.wordDesktop); Excel and
    // PowerPoint keep their read-only previews in the WebView2 build.
    throw new Error('该 Office 编辑器尚未移植到 WebView2，已回退只读预览');
  }
  if (!frameMode && window.peekDesktop && window.peekDesktop.officeRuntime === false) {
    throw new Error('Office 运行时未安装：请从 GitHub Releases 下载 FileMeow-office-runtime.zip 并解压到项目根目录');
  }
  if (!filePath) throw new Error('缺少文件路径');

  const key = tab?.id ?? filePath;

  // Re-show the still-live editor for this tab (undo history / caret / scroll /
  // unsaved edits are preserved because the webview never left the document).
  const cached = liveViews.get(key);
  if (cached && cached.kind === kind && cached.path === filePath && cached.wrap?.isConnected) {
    // showEntry() republishes window.__filemeowOffice with frame/execute for this view.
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

  // Electron hosts the editor in a <webview>; the WebView2 host has no such tag,
  // so the same page runs in a same-origin iframe and the injected
  // word-desktop shim provides window.wordDesktop inside it.
  const peekTheme = document.documentElement.dataset.theme === 'light' ? 'light' : 'dark';
  const pageUrl = frameMode
    ? new URL('/office/renderer/' + kind + '.html', location.href).href
    : toFileUrl(root + '\\office\\renderer\\' + kind + '.html');
  // The main process polls the guest's dirty state and echoes this tab id back
  // to this window, so the tab strip can show the unsaved dot for Office files
  // exactly like it does for text tabs.
  const src = pageUrl + '?file=' + encodeURIComponent(filePath)
    + '&peekTheme=' + peekTheme
    + '&peekTab=' + encodeURIComponent(String(tab?.id ?? ''));

  const entry = { wrap, kind, path: filePath, pageUrl, usedAt: Date.now() };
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
      await entry.execute(liteCode);
      // The spreadsheet engine does not import <conditionalFormatting>; hand it
      // the rules parsed from the package so data bars / highlights render.
      const payload = await loadCfPayload();
      if (payload) {
        await entry.execute(`window.__fpApplyCf && window.__fpApplyCF(${JSON.stringify(payload)})`);
      }
    } catch (err) {
      console.warn('[filemeow] lite chrome injection failed', err);
    }
  };

  if (frameMode) {
    const frame = document.createElement('iframe');
    frame.className = 'office-frame';
    frame.setAttribute('allow', 'clipboard-read; clipboard-write');
    frame.style.cssText = 'width:100%;height:100%;border:0;display:flex;background:transparent;';
    frame.src = src;
    entry.frame = frame;
    entry.execute = (code) => new Promise((resolve, reject) => {
      try { resolve(frame.contentWindow.eval(code)); } catch (err) { reject(err); }
    });
    frame.addEventListener('load', () => {
      setTimeout(injectLite, 120);
      armReadyWatch(entry, tab, frame, wrap);
    });
    wrap.appendChild(frame);
  } else {
    const wv = document.createElement('webview');
    wv.setAttribute('partition', 'persist:filemeow-office');
    wv.setAttribute('preload', toFileUrl(root + '\\office\\preload\\' + kind + '.cjs'));
    wv.setAttribute('webpreferences', 'contextIsolation=yes,nodeIntegration=no,sandbox=yes');
    wv.setAttribute('allowpopups', 'false');
    wv.style.cssText = 'width:100%;height:100%;border:0;display:flex;background:transparent;';
    wv.setAttribute('src', src);
    entry.wv = wv;
    entry.execute = (code) => wv.executeJavaScript(code, true);
    wv.addEventListener('dom-ready', () => { setTimeout(injectLite, 40); });
    wv.addEventListener('did-navigate', () => { setTimeout(injectLite, 120); });
    wv.addEventListener('destroyed', () => {
      if (liveViews.get(key) !== entry) return;
      liveViews.delete(key);
      const at = liveOrder.indexOf(key);
      if (at >= 0) liveOrder.splice(at, 1);
    });
    wrap.appendChild(wv);
  }

  ensureLayer().appendChild(wrap);
  liveViews.set(key, entry);
  touchEntry(key);
  window.__filemeowOffice = {
    webview: entry.wv || null,
    frame: entry.frame || null,
    kind,
    pageUrl,
    execute: entry.execute,
  };
  showEntry(entry);
  return {
    outline: [],
    dispose() { hideEntry(entry); },
  };
}
