import { el, esc, baseName, dirName, debounce, highlightMatch } from './util.js';
import { icon, fileKind } from './icons.js';
import { api } from './api.js';
import { state } from './state.js';
import { openPath } from './ops.js';
import { toast } from './ui.js';

let root, head, input, list, footEl, modeChip, scrim;
let mode = 'files';
let items = [];
let cursor = 0;
let commandRegistry = [];
let open = false;
let token = 0;

export function initQuickOpen({ palette, scrimEl, commands = [] }) {
  root = palette;
  scrim = scrimEl;
  commandRegistry = commands;
  head = el('div', { class: 'palette-head' });
  modeChip = el('span', { class: 'palette-mode', text: '文件' });
  input = el('input', {
    placeholder: '搜索文件名，或粘贴完整路径…', spellcheck: 'false', autocomplete: 'off',
    oninput: () => { syncMode(); refresh(); },
    onkeydown: onKey,
  });
  head.append(el('span', { html: icon('search') }), input, modeChip);
  list = el('div', { class: 'palette-list' });
  footEl = el('div', { class: 'palette-foot' },
    el('span', { html: `${icon('arrow-up')}<kbd>↑</kbd><kbd>↓</kbd> 选择` }),
    el('span', { html: `<kbd>Enter</kbd> 打开` }),
    el('span', { html: `<kbd>Ctrl</kbd><kbd>Enter</kbd> 分屏` }),
    el('span', { html: `<kbd>Esc</kbd> 关闭` }),
    el('span', { style: { marginLeft: 'auto' }, text: '> 命令' }),
  );
  root.append(head, list, footEl);
  scrim.addEventListener('mousedown', () => { if (open) closePalette(); });
}

export function setCommands(cmds) { commandRegistry = cmds; }
export function isPaletteOpen() { return open; }

export function openPalette(nextMode = 'files', seed = '') {
  open = true;
  mode = nextMode;
  root.hidden = false;
  scrim.hidden = false;
  scrim.classList.add('is-soft');
  input.value = nextMode === 'commands' ? '>' : seed;
  syncMode();
  refresh();
  const focusInput = () => {
    if (!open) return;
    input.focus();
    if (nextMode === 'commands') input.setSelectionRange(input.value.length, input.value.length);
    else input.select();
  };
  // rAF can be throttled while the window is occluded — always keep a timer fallback.
  requestAnimationFrame(focusInput);
  setTimeout(focusInput, 30);
}

export function closePalette() {
  open = false;
  root.hidden = true;
  scrim.hidden = true;
  scrim.classList.remove('is-soft');
  token++;
}

function syncMode() {
  const v = input.value;
  if (v.startsWith('>')) { mode = 'commands'; modeChip.textContent = '命令'; input.placeholder = '输入命令名…'; }
  else { mode = 'files'; modeChip.textContent = '文件'; input.placeholder = '搜索文件名，或粘贴完整路径…'; }
  head.querySelector('span').innerHTML = icon(mode === 'commands' ? 'terminal' : 'search');
}

function onKey(e) {
  if (e.key === 'Escape') { e.preventDefault(); closePalette(); return; }
  if (e.key === 'ArrowDown' || (e.key === 'Tab' && !e.shiftKey)) { e.preventDefault(); move(1); return; }
  if (e.key === 'ArrowUp' || (e.key === 'Tab' && e.shiftKey)) { e.preventDefault(); move(-1); return; }
  if (e.key === 'Home' && e.ctrlKey) { e.preventDefault(); cursor = 0; paint(); return; }
  if (e.key === 'End' && e.ctrlKey) { e.preventDefault(); cursor = items.length - 1; paint(); return; }
  if (e.key === 'Enter') {
    e.preventDefault();
    const it = items[cursor];
    if (!it) {
      const raw = input.value.trim().replace(/^>/, '');
      if (mode === 'files' && looksLikePath(raw)) run({ type: 'file', path: raw, name: baseName(raw) }, e.ctrlKey);
      return;
    }
    run(it, e.ctrlKey || e.shiftKey);
  }
}

function looksLikePath(s) {
  return /^[a-zA-Z]:[\\/]/.test(s) || s.startsWith('\\\\') || (s.includes('/') && s.includes('.'));
}

function move(delta) {
  if (!items.length) return;
  cursor = (cursor + delta + items.length) % items.length;
  paint();
  list.querySelector('.palette-item.is-cursor')?.scrollIntoView({ block: 'nearest' });
}

function run(it, split) {
  closePalette();
  if (it.type === 'cmd') { Promise.resolve(it.run()).catch((err) => toast('命令执行失败', { msg: err.message, kind: 'error' })); return; }
  openPath(it.path, split ? { mode: 'split' } : {});
}

function paint() {
  list.innerHTML = '';
  if (!items.length) {
    const q = input.value.replace(/^>/, '').trim();
    list.append(el('div', {
      class: 'palette-empty',
      text: q ? (mode === 'commands' ? `没有匹配「${q}」的命令` : `没有匹配「${q}」的文件`) : '暂无内容',
    }));
    return;
  }
  items.forEach((it, i) => {
    if (it.section && (i === 0 || items[i - 1].section !== it.section)) {
      list.append(el('div', { class: 'side-section', text: it.section }));
    }
    const row = el('div', {
      class: `palette-item${i === cursor ? ' is-cursor' : ''}`,
      onmouseenter: () => { cursor = i; list.querySelectorAll('.palette-item').forEach((n, j) => n.classList.toggle('is-cursor', j === i)); },
      onclick: (e) => run(it, e.ctrlKey),
    });
    if (it.type === 'cmd') {
      row.append(...[
        el('span', { class: 'node-ico', style: { color: 'var(--accent)' }, html: icon(it.icon || 'terminal') }),
        el('div', { class: 'row-main' },
          el('div', { class: 'row-title', html: highlightMatch(it.title, input.value.replace(/^>/, '').trim()) }),
          it.desc ? el('div', { class: 'row-sub', text: it.desc }) : null,
        ),
        it.hint ? el('span', { class: 'node-meta' }, ...it.hint.split(' ').map((k) => el('kbd', { text: k }))) : null,
      ].filter(Boolean));
    } else {
      const k = fileKind(it.name, it.ext || it.name.split('.').pop());
      row.append(...[
        el('span', { class: 'node-ico', style: { color: k.color }, html: icon(k.icon) }),
        el('div', { class: 'row-main' },
          el('div', { class: 'row-title', html: highlightMatch(it.name, input.value.trim()) }),
          el('div', { class: 'row-sub', text: dirName(it.path) }),
        ),
        it.badge ? el('span', { class: 'node-badge', text: it.badge }) : null,
      ].filter(Boolean));
    }
    list.append(row);
  });
}

const refresh = debounce(async () => {
  if (!open) return;
  const my = ++token;
  const raw = input.value;
  const q = raw.replace(/^>/, '').trim();
  cursor = 0;

  if (mode === 'commands') {
    const lower = q.toLowerCase();
    const scored = commandRegistry
      .map((c) => ({ c, s: lower ? subScore(`${c.title} ${c.desc || ''}`.toLowerCase(), lower) : 1 }))
      .filter((x) => x.s > 0)
      .sort((a, b) => b.s - a.s)
      .map((x) => ({ type: 'cmd', ...x.c }));
    items = scored;
    paint();
    return;
  }

  if (!q) {
    const seen = new Set();
    const out = [];
    for (const t of state.tabs) {
      if (t.path && !seen.has(t.path)) { seen.add(t.path); out.push({ type: 'file', path: t.path, name: t.name, ext: t.ext, section: '已打开', badge: t.dirty ? '未保存' : '' }); }
    }
    for (const r of state.recents) {
      if (!seen.has(r.path) && out.length < 24) { seen.add(r.path); out.push({ type: 'file', path: r.path, name: r.name, ext: r.ext, section: '最近打开' }); }
    }
    items = out;
    paint();
    return;
  }

  if (looksLikePath(raw.trim())) {
    const p = raw.trim();
    items = [{ type: 'file', path: p, name: baseName(p), section: '按路径打开' }];
    paint();
    return;
  }

  if (!state.activeRoot) { items = []; paint(); return; }
  list.innerHTML = '';
  list.append(el('div', { class: 'palette-empty' }, el('span', { class: 'spinner' }), el('span', { text: ' 搜索中…', style: { marginLeft: '8px' } })));
  try {
    const data = await api.search(state.activeRoot, q, 120);
    if (my !== token || !open) return;
    items = data.results.map((r) => ({ type: 'file', ...r }));
    paint();
  } catch (err) {
    if (my !== token) return;
    items = [];
    list.innerHTML = '';
    list.append(el('div', { class: 'palette-empty', text: `搜索失败：${err.message}` }));
  }
}, 180);

function subScore(hay, needle) {
  if (!needle) return 1;
  let hi = 0, score = 0, streak = 0;
  for (const ch of needle) {
    const at = hay.indexOf(ch, hi);
    if (at < 0) return 0;
    streak = at === hi ? streak + 1 : 0;
    score += 10 + streak * 4 - Math.min(at - hi, 8);
    hi = at + 1;
  }
  return score;
}