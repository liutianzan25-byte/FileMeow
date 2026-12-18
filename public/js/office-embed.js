// FileMeow Native — in-tab Office rich preview host.
//
// Word uses the GenOffice editor page directly (/office/renderer/word.html).
// Excel and PowerPoint use the original FileMeow web preview renderers here:
// SheetJS workbooks and the slide-card PowerPoint renderer.  Running inside
// the native app's WebView2 keeps the rich previews available without bringing
// back Electron or a second complete FileMeow window.

import { renderSheet } from './render/data.js';
import { renderPptx, renderDocx } from './render/docs.js';

const params = new URLSearchParams(location.search);
const filePath = params.get('path') || '';
const kind = (params.get('kind') || 'sheets').toLowerCase();
const root = document.getElementById('office-embed-root');

function setTheme(theme) {
  document.documentElement.dataset.theme = theme === 'light' ? 'light' : 'dark';
}
setTheme(params.get('theme') || 'dark');
window.__officeSetTheme = setTheme;

function post(type, extra) {
  try {
    if (!window.chrome || !window.chrome.webview) return;
    const message = Object.assign({ type }, extra || {});
    window.chrome.webview.postMessage(message);
  } catch { /* host unavailable: a normal browser still renders the preview */ }
}

function showError(error) {
  const message = String((error && error.message) || error || '未知错误');
  root.replaceChildren();
  const box = document.createElement('div');
  box.className = 'office-embed-error';
  const card = document.createElement('div');
  const title = document.createElement('h3');
  title.textContent = 'Office 富预览暂时无法显示';
  const detail = document.createElement('p');
  detail.textContent = message;
  card.append(title, detail);
  box.append(card);
  root.append(box);
  post('fatal', { message });
}

async function boot() {
  if (!filePath) throw new Error('缺少文件路径');
  const metaRes = await fetch('/api/file?path=' + encodeURIComponent(filePath));
  if (!metaRes.ok) throw new Error('读取文件信息失败（HTTP ' + metaRes.status + '）');
  const meta = await metaRes.json();

  const rawRes = await fetch('/api/raw?path=' + encodeURIComponent(filePath));
  if (!rawRes.ok) throw new Error('读取文件内容失败（HTTP ' + rawRes.status + '）');
  const buffer = await rawRes.arrayBuffer();
  const controller = new AbortController();
  const name = meta.name || filePath.replace(/^.*[\\/]/, '');
  const ext = String(meta.ext || (name.split('.').pop() || '')).toLowerCase();
  const ctx = {
    path: meta.path || filePath,
    name,
    ext,
    meta,
    tab: { id: 'office-embed:' + filePath, path: filePath, name, ext },
    container: root,
    signal: controller.signal,
    getBuffer: async () => buffer.slice(0),
    getText: async () => new TextDecoder('utf-8').decode(buffer),
    setText: () => {},
    setMode: () => {},
    reportStats: () => {},
  };

  let handle;
  if (kind === 'slides') handle = await renderPptx(ctx);
  else if (kind === 'docx') handle = await renderDocx(ctx);
  else handle = await renderSheet(ctx);
  if (controller.signal.aborted) {
    if (handle && handle.dispose) handle.dispose();
    return;
  }

  window.__officeEmbed = {
    kind,
    dispose() {
      controller.abort();
      try { if (handle && handle.dispose) handle.dispose(); } catch { /* already torn down */ }
    },
  };
  post('ready', { kind, width: window.innerWidth, height: window.innerHeight });
}

window.addEventListener('beforeunload', () => {
  try { if (window.__officeEmbed && window.__officeEmbed.dispose) window.__officeEmbed.dispose(); } catch { /* noop */ }
});

boot().catch(showError);
