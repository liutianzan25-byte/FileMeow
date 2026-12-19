/* Markdown preview host used by the native FileMeow shell.
   It runs the exact 1.1.2 renderer (marked + DOMPurify + highlight.js and
   markdown.css) inside the in-tab WebView2, so tables and every other block
   share the original layout rules instead of a second RichEdit approximation. */
import { renderMarkdown } from './render/markdown.js';

const pane = document.getElementById('pane-preview');
const post = (message) => {
  try { window.chrome.webview.postMessage(message); } catch (_) { /* browser probe */ }
};

let handle = null;
let generation = 0;
let lastStats = null;
let renderCount = 0;
let lastError = '';
const host = window.__filemeowMd = window.__filemeowMd || {};

function setTheme(theme) {
  const value = theme === 'light' ? 'light' : 'dark';
  document.documentElement.dataset.theme = value;
  const link = document.getElementById('hljs-theme');
  if (link) link.href = value === 'light' ? 'vendor/hljs/github.css' : 'vendor/hljs/github-dark.css';
  return value;
}

async function render(text, options = {}) {
  const id = ++generation;
  const settings = options.settings || {};
  const measure = () => {
    const sc = pane.querySelector('.viewer-body');
    const md = pane.querySelector('.md-body');
    return {
      scrollTop: sc ? sc.scrollTop : 0,
      scrollHeight: sc ? sc.scrollHeight : 0,
      clientHeight: sc ? sc.clientHeight : 0,
      tableCount: md ? md.querySelectorAll('table').length : 0,
      tableRects: md ? [...md.querySelectorAll('table')].map((t) => {
        const r = t.getBoundingClientRect();
        return { w: r.width, h: r.height };
      }) : [],
      hasViewer: !!sc && !!md,
      bodyWidth: md ? md.getBoundingClientRect().width : 0,
    };
  };
  const before = restorableScroll(options, id);
  const restore = options.keepScroll === true ? before : 0;
  if (handle?.dispose) { try { handle.dispose(); } catch (_) {} }
  handle = null;
  pane.innerHTML = '';
  const signal = { aborted: false };
  const baseDir = options.baseDir || '';
  const sep = options.sep || '\\';
  const ctx = {
    container: pane,
    text: text ?? '',
    settings: {
      fontSize: Number(settings.fontSize) || 14,
      mdWidth: Number(settings.mdWidth) || 1020,
      wordWrap: settings.wordWrap !== false,
      theme: document.documentElement.dataset.theme,
    },
    signal,
    rawUrl: (p) => `/api/raw?path=${encodeURIComponent(p)}`,
    resolve: (rel) => {
      if (!rel) return null;
      let clean = String(rel).split('?')[0].split('#')[0];
      if (/^[a-zA-Z][a-zA-Z0-9+.-]*:/.test(clean) || clean.startsWith('//')) return null;
      if (!baseDir) return null;
      if (/^[A-Za-z]:[\\/]/.test(clean) || clean.startsWith('/') || clean.startsWith('\\')) return clean;
      const left = String(baseDir).replace(/[\\/]+$/, '');
      const right = clean.replace(/\//g, sep).replace(/^[\\/]+/, '');
      return `${left}${sep}${right}`;
    },
    openPath: (p, opts = {}) => post({ type: 'open', path: p, hash: opts.hash || '' }),
    getText: () => text,
    setText: (next) => post({ type: 'setText', text: next }),
    pendingHash: options.hash || null,
    setMode: (mode) => post({ type: 'setMode', mode }),
    reportStats: () => {},
  };
  const started = performance.now();
  try {
    const next = await renderMarkdown(ctx);
    if (id !== generation) { try { next?.dispose?.(); } catch (_) {} return { ok: false, stale: true }; }
    handle = next;
  } catch (err) {
    lastError = String((err && err.message) || err);
    pane.innerHTML = '';
    post({ type: 'error', message: lastError });
    return { ok: false, error: lastError };
  }
  handle = handle || {};
  const previousRestore = handle.restoreScroll;
  const scroll = (value) => {
    const sc = pane.querySelector('.viewer-body');
    if (sc) sc.scrollTop = value;
    if (previousRestore) { try { previousRestore(value); } catch (_) {} }
  };
  scroll(restore);
  await new Promise((resolve) => requestAnimationFrame(() => resolve()));
  scroll(restore);
  requestAnimationFrame(() => { if (id === generation) scroll(restore); });
  await new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve())));
  const stats = { id, ms: Math.round((performance.now() - started) * 10) / 10, ...measure(), chars: pane.innerText.length };
  lastStats = stats;
  renderCount++;
  post({ type: 'rendered', ...stats });
  return stats;
}

function restorableScroll(options, id) {
  const sc = pane.querySelector('.viewer-body');
  if (Number.isFinite(options.scrollTop)) return options.scrollTop;
  if (sc) return sc.scrollTop;
  return 0;
}

host.render = render;
host.setTheme = setTheme;
host.state = () => ({
  ready: !!window.__peekReadyMarkdown,
  theme: document.documentElement.dataset.theme,
  renderCount,
  lastStats,
  lastError,
  ...(pane.querySelector('.viewer-body') ? {
    scrollTop: pane.querySelector('.viewer-body').scrollTop,
    scrollHeight: pane.querySelector('.viewer-body').scrollHeight,
    clientHeight: pane.querySelector('.viewer-body').clientHeight,
  } : {}),
  h1: pane.querySelector('h1')?.textContent || '',
});

window.addEventListener('message', (e) => {
  const m = e.data;
  if (!m || typeof m !== 'object') return;
  if (m.type === 'render') render(m.text || '', m.options || {});
  else if (m.type === 'theme') setTheme(m.theme);
});

if (window.chrome?.webview) {
  window.chrome.webview.addEventListener('message', (event) => {
    const m = event.data;
    if (!m || typeof m !== 'object') return;
    if (m.type === 'render') render(m.text || '', m.options || {});
    else if (m.type === 'theme') setTheme(m.theme);
  });
}

window.__peekReadyMarkdown = true;
post({ type: 'ready' });
