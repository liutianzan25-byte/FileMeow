export const $ = (sel, root = document) => root.querySelector(sel);
export const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];

export function el(tag, attrs = {}, ...kids) {
  const node = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) {
    if (v === null || v === undefined || v === false) continue;
    if (k === 'class') node.className = v;
    else if (k === 'html') node.innerHTML = v;
    else if (k === 'text') node.textContent = v;
    else if (k === 'style' && typeof v === 'object') Object.assign(node.style, v);
    else if (k.startsWith('on') && typeof v === 'function') node.addEventListener(k.slice(2).toLowerCase(), v);
    else if (k === 'dataset') Object.assign(node.dataset, v);
    else node.setAttribute(k, v === true ? '' : v);
  }
  for (const kid of kids.flat()) {
    if (kid === null || kid === undefined || kid === false) continue;
    node.append(kid.nodeType ? kid : document.createTextNode(String(kid)));
  }
  return node;
}

export const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

export const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));

// Human word count used by the status bar (CJK characters count as one word
// each, runs of latin letters/digits count as one word).
export function countWords(text) {
  const src = String(text || '');
  const cjk = (src.match(/[\u4e00-\u9fff\u3400-\u4dbf]/g) || []).length;
  const latin = (src.replace(/[\u4e00-\u9fff\u3400-\u4dbf]/g, ' ').match(/[A-Za-z0-9_'-]+/g) || []).length;
  return cjk + latin;
}

let seq = 0;
export const uid = (p = 'id') => `${p}-${Date.now().toString(36)}-${(seq++).toString(36)}`;

export function fmtBytes(n) {
  if (!Number.isFinite(n)) return '—';
  if (n < 1024) return `${n} B`;
  const units = ['KB', 'MB', 'GB', 'TB'];
  let v = n / 1024;
  let i = 0;
  while (v >= 1024 && i < units.length - 1) { v /= 1024; i++; }
  return `${v >= 100 ? v.toFixed(0) : v.toFixed(1)} ${units[i]}`;
}

export function fmtTime(ms) {
  if (!ms) return '—';
  const d = new Date(ms);
  const p = (x) => String(x).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())} ${p(d.getHours())}:${p(d.getMinutes())}`;
}

export function fmtAgo(ms) {
  if (!ms) return '—';
  const diff = Date.now() - ms;
  if (diff < 60000) return '刚刚';
  if (diff < 3600000) return `${Math.floor(diff / 60000)} 分钟前`;
  if (diff < 86400000) return `${Math.floor(diff / 3600000)} 小时前`;
  if (diff < 2592000000) return `${Math.floor(diff / 86400000)} 天前`;
  return fmtTime(ms).slice(0, 10);
}

export function debounce(fn, ms = 200) {
  let t;
  return (...a) => { clearTimeout(t); t = setTimeout(() => fn(...a), ms); };
}

export function throttle(fn, ms = 80) {
  let last = 0;
  let timer = null;
  return (...a) => {
    const now = Date.now();
    if (now - last >= ms) { last = now; fn(...a); }
    else {
      clearTimeout(timer);
      timer = setTimeout(() => { last = Date.now(); fn(...a); }, ms - (now - last));
    }
  };
}

/* path helpers — the backend always speaks native separators */
export const normPath = (p) => String(p ?? '').replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase();
export const samePath = (a, b) => !!a && !!b && normPath(a) === normPath(b);
export const toNative = (p, sep) => (sep === '\\' ? String(p).replace(/\//g, '\\') : String(p).replace(/\\/g, '/'));
export const baseName = (p) => String(p).replace(/[\\/]+$/, '').split(/[\\/]/).pop() || String(p);
export const dirName = (p) => {
  const s = String(p).replace(/[\\/]+$/, '');
  const i = Math.max(s.lastIndexOf('/'), s.lastIndexOf('\\'));
  if (i < 0) return s;
  const head = s.slice(0, i);
  return head || s.slice(0, i + 1);
};
export const joinPath = (a, b, sep = '\\') => {
  const left = String(a).replace(/[\\/]+$/, '');
  const right = String(b).replace(/^[\\/]+/, '');
  return `${left}${sep}${right}`;
};
export const pathParts = (p) => {
  const s = String(p);
  const sep = s.includes('\\') ? '\\' : '/';
  const bits = s.split(/[\\/]/).filter(Boolean);
  const out = [];
  let acc = '';
  if (sep === '\\' && /^[A-Za-z]:/.test(s)) {
    acc = bits.shift();
    out.push({ name: acc, path: `${acc}\\` });
  } else if (s.startsWith('/')) {
    out.push({ name: '/', path: '/' });
  }
  for (const b of bits) {
    acc = acc ? `${acc}${sep}${b}` : (sep === '/' ? `/${b}` : b);
    out.push({ name: b, path: acc });
  }
  return out;
};

export async function copyText(text) {
  try {
    await navigator.clipboard.writeText(text);
    return true;
  } catch {
    const ta = el('textarea', { style: { position: 'fixed', opacity: '0', top: '0' } });
    ta.value = text;
    document.body.append(ta);
    ta.select();
    let ok = false;
    try { ok = document.execCommand('copy'); } catch { ok = false; }
    ta.remove();
    return ok;
  }
}

export function downloadBlob(blob, filename) {
  const url = URL.createObjectURL(blob);
  const a = el('a', { href: url, download: filename });
  document.body.append(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 4000);
}

export function highlightMatch(text, query) {
  if (!query) return esc(text);
  const idx = String(text).toLowerCase().indexOf(query.toLowerCase());
  if (idx < 0) return esc(text);
  return `${esc(text.slice(0, idx))}<mark>${esc(text.slice(idx, idx + query.length))}</mark>${esc(text.slice(idx + query.length))}`;
}

export function loadScript(src) {
  return new Promise((resolve, reject) => {
    if (document.querySelector(`script[data-src="${src}"]`)) return resolve();
    const s = el('script', { src });
    s.dataset.src = src;
    s.onload = resolve;
    s.onerror = () => reject(new Error(`加载失败 ${src}`));
    document.head.append(s);
  });
}

export function loadCss(href, id) {
  if (id && document.getElementById(id)) { document.getElementById(id).href = href; return; }
  document.head.append(el('link', { rel: 'stylesheet', href, ...(id ? { id } : {}) }));
}

export function readAsArrayBuffer(file) {
  return new Promise((resolve, reject) => {
    const r = new FileReader();
    r.onload = () => resolve(r.result);
    r.onerror = () => reject(r.error);
    r.readAsArrayBuffer(file);
  });
}

export function readAsText(file) {
  return new Promise((resolve, reject) => {
    const r = new FileReader();
    r.onload = () => resolve(r.result);
    r.onerror = () => reject(r.error);
    r.readAsText(file);
  });
}