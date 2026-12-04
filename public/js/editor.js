import { el, loadScript, debounce } from './util.js';
import { icon } from './icons.js';
import { state } from './state.js';

const MODE_DEPS = {
  htmlmixed: ['xml', 'javascript', 'css'],
  markdown: ['xml', 'htmlmixed'],
  php: ['xml', 'javascript', 'css', 'clike'],
  vue: ['htmlmixed', 'javascript', 'css'],
  dart: ['clike'],
  jsx: ['xml', 'javascript'],
  tsx: ['xml', 'javascript'],
  htmlembedded: ['xml', 'javascript', 'css'],
  smarty: ['xml'],
  soy: ['xml'],
  twig: ['xml'],
  velocity: ['xml'],
  properties: [],
  toml: [],
  nginx: [],
  powershell: [],
  dockerfile: [],
  makefile: [],
  cmake: [],
  graphql: [],
  protobuf: [],
  diff: [],
  yaml: [],
  sql: [],
  shell: [],
  python: [],
  ruby: [],
  go: [],
  rust: [],
  swift: [],
  lua: [],
  r: [],
  perl: [],
  haskell: [],
  elixir: [],
  clike: [],
  javascript: [],
  css: [],
  xml: [],
};

const loadedModes = new Set();

async function loadMode(name) {
  if (!name || loadedModes.has(name)) return;
  const deps = MODE_DEPS[name] || [];
  for (const d of deps) await loadMode(d);
  try {
    await loadScript(`vendor/codemirror/mode/${name}/${name}.js`);
    loadedModes.add(name);
  } catch {
    try {
      await loadScript(`vendor/codemirror/mode/${name}/${name}.js`.replace(`/${name}/`, '/meta/'));
      loadedModes.add(name);
    } catch { /* mode unavailable, fall back to plain text */ }
  }
}

let cm = null;
let host = null;
let head = null;
let wrapEl = null;
let hooks = {};
let currentTabId = null;
let suppress = false;
let findUi = null;
const findState = {
  open: false,
  replace: false,
  query: '',
  lastQuery: '',
  replacement: '',
  caseSensitive: false,
  wholeWord: false,
  regex: false,
  matches: [],
  index: 0,
  marks: [],
  invalid: false,
};
let findTimer = null;

const ADDONS = [
  'edit/matchbrackets', 'edit/closebrackets', 'selection/active-line', 'comment/comment',
  'dialog/dialog', 'search/searchcursor', 'search/search', 'search/jump-to-line',
];

export async function initEditor(container, callbacks) {
  hooks = callbacks;
  host = container;
  for (const a of ADDONS) {
    try { await loadScript(`vendor/codemirror/addon/${a}.js`); } catch { /* optional */ }
  }
  if (!document.getElementById('cm-dialog-css')) {
    const link = el('link', { rel: 'stylesheet', href: 'vendor/codemirror/addon/dialog/dialog.css', id: 'cm-dialog-css' });
    document.head.append(link);
  }

  head = el('div', { class: 'source-head' });
  wrapEl = el('div', { class: 'source-wrap' });
  const sourceToolsHost = document.getElementById('source-tools');
  if (sourceToolsHost) sourceToolsHost.append(head);
  else host.append(head);
  host.append(wrapEl);

  cm = window.CodeMirror(wrapEl, {
    value: '',
    lineNumbers: true,
    lineWrapping: state.settings.wordWrap,
    tabSize: state.settings.tabSize,
    indentUnit: state.settings.tabSize,
    indentWithTabs: false,
    matchBrackets: true,
    autoCloseBrackets: true,
    styleActiveLine: { nonEmpty: true },
    viewportMargin: 40,
    scrollbarStyle: 'native',
    extraKeys: {
      'Ctrl-S': () => hooks.onSave?.(),
      'Cmd-S': () => hooks.onSave?.(),
      'Ctrl-F': () => openFind(false),
      'Cmd-F': () => openFind(false),
      'Ctrl-H': () => openFind(true),
      'Cmd-H': () => openFind(true),
      F3: () => findStep(1),
      'Shift-F3': () => findStep(-1),
      Esc: () => { if (findUi && !findUi.root.hidden) closeFind(); },
      'Ctrl-G': 'jumpToLine',
      'Ctrl-/': 'toggleComment',
      'Cmd-/': 'toggleComment',
      'Ctrl-D': (instance) => {
        const sel = instance.getSelection();
        if (sel) instance.replaceSelection(sel + sel);
        else hooks.onDuplicateLine?.();
      },
      Tab: (instance) => {
        if (instance.somethingSelected()) instance.indentSelection('add');
        else instance.replaceSelection(' '.repeat(state.settings.tabSize), 'end', '+input');
      },
      'Shift-Tab': 'indentAuto',
    },
  });

  cm.on('change', (instance, change) => {
    if (suppress) return;
    hooks.onChange?.(instance.getValue(), change);
    if (findState.open && findState.query) scheduleFind();
  });
  cm.on('cursorActivity', () => {
    const c = cm.getCursor();
    const sel = cm.getSelection();
    hooks.onCursor?.({ line: c.line + 1, ch: c.ch + 1, sel: sel.length, lines: cm.lineCount() });
  });
  cm.on('focus', () => hooks.onFocus?.());
  cm.on('scroll', debounce(() => {
    const tab = state.tabs.find((t) => t.id === currentTabId);
    if (tab) tab.previewState.sourceScroll = cm.getScrollInfo().top;
  }, 200));

  findUi = createFindWidget();
  wrapEl.append(findUi.root);

  applyTheme();
  applySettings();
  return cm;
}

export function applyTheme() {
  if (!cm) return;
  const light = document.documentElement.dataset.theme === 'light';
  cm.setOption('theme', light ? 'eclipse' : 'default');
  cm.refresh();
}

export function applySettings() {
  if (!cm) return;
  document.documentElement.style.setProperty('--editor-fs', `${state.settings.editorFontSize}px`);
  cm.setOption('lineWrapping', state.settings.wordWrap);
  cm.setOption('tabSize', state.settings.tabSize);
  cm.setOption('indentUnit', state.settings.tabSize);
  cm.refresh();
}

export async function attachTab(tab) {
  if (!cm || !tab) return;
  currentTabId = tab.id;
  if (!tab.doc && tab.meta) {
    tab.doc = window.CodeMirror.Doc(tab.meta.content ?? '', null);
    tab.doc.__peekHistory = true;
  }
  if (!tab.doc) return;
  suppress = true;
  cm.swapDoc(tab.doc);
  suppress = false;

  const spec = tab.cmMode;
  let modeName = null;
  let modeOpts = null;
  if (typeof spec === 'string') modeName = spec;
  else if (spec && typeof spec === 'object') { modeName = spec.name; modeOpts = spec; }
  if (modeName) await loadMode(modeName);
  if (currentTabId !== tab.id) return;
  cm.setOption('mode', modeOpts || modeName || 'text/plain');
  cm.setOption('readOnly', tab.readonly ? 'nocursor' : false);
  cm.setOption('lineWrapping', state.settings.wordWrap);
  cm.refresh();
  if (tab.previewState.sourceScroll) cm.scrollTo(null, tab.previewState.sourceScroll);
  if (tab.previewState.cursor) cm.setCursor(tab.previewState.cursor);
  renderHead(tab);
  if (findState.open && findState.query) setTimeout(() => collectMatches(false), 80);
}

function renderHead(tab) {
  if (!head) return;
  // The source editor toolbar keeps only the one control that is not already
  // available elsewhere: the wrap toggle. The language chip ("plain"/"python")
  // and the encoding text ("utf8") duplicated information already shown in the
  // status bar and added noise to the path bar.
  head.innerHTML = '';
  head.append(
    el('button', {
      class: `btn btn-sm${state.settings.wordWrap ? ' is-on' : ''}`,
      html: `${icon('wrap')}<span>换行</span>`,
      title: '自动换行',
      onclick: (e) => {
        state.settings.wordWrap = !state.settings.wordWrap;
        cm.setOption('lineWrapping', state.settings.wordWrap);
        e.currentTarget.classList.toggle('is-on', state.settings.wordWrap);
        hooks.onSettings?.({ wordWrap: state.settings.wordWrap });
      },
    }),
  );
}

export function getValue() { return cm ? cm.getValue() : ''; }

export function setValue(text, { silent = false } = {}) {
  if (!cm) return;
  if (silent) suppress = true;
  const scroll = cm.getScrollInfo();
  const cursor = cm.getCursor();
  cm.setValue(text);
  cm.scrollTo(scroll.left, scroll.top);
  try { cm.setCursor(cursor); } catch { /* out of range */ }
  if (silent) suppress = false;
}

export function updateDocValue(tab, text) {
  if (!tab?.doc) return;
  if (tab.doc.getValue() === text) return;
  const active = currentTabId === tab.id;
  if (active) setValue(text, { silent: true });
  else {
    tab.doc.setValue(text);
  }
}

export function focus() { cm?.focus(); }
export function refresh() { cm?.refresh(); }
export function getCursor() { return cm?.getCursor(); }
export function instance() { return cm; }
export function markClean() { if (cm) cm.clearHistory(); }
export function undo() { cm?.undo(); }
export function redo() { cm?.redo(); }
export function execCommand(name) { cm?.execCommand(name); }

/* ============================================================ find / replace
   VS Code-style floating widget: find row with match count + case/word/regex
   toggles, optional replace row with Replace / Replace All. Ctrl+F opens the
   find row, Ctrl+H opens both, Enter/Shift+Enter step through matches. */

function iconBtn(name, title, onclick) {
  return el('button', { class: 'icon-btn', title, html: icon(name), onclick });
}

function createFindWidget() {
  const root = el('div', { class: 'fp-find', hidden: true });
  const findInput = el('input', { class: 'fp-find-input', placeholder: '查找', spellcheck: 'false', autocomplete: 'off' });
  const countEl = el('span', { class: 'fp-find-count', text: '' });
  const caseTog = el('button', { class: 'fp-find-tog', title: '区分大小写', text: 'Aa' });
  const wordTog = el('button', { class: 'fp-find-tog', title: '全字匹配', text: 'ab' });
  const regexTog = el('button', { class: 'fp-find-tog', title: '使用正则表达式', text: '.*' });
  const prevBtn = iconBtn('arrow-up', '上一个匹配 (Shift+Enter)', () => findStep(-1));
  const nextBtn = iconBtn('arrow-down', '下一个匹配 (Enter)', () => findStep(1));
  const closeBtn = iconBtn('close', '关闭 (Esc)', () => closeFind());
  const findRow = el('div', { class: 'fp-find-row' },
    findInput, countEl,
    el('span', { class: 'fp-find-toggles' }, caseTog, wordTog, regexTog),
    prevBtn, nextBtn, closeBtn,
  );
  const replaceInput = el('input', { class: 'fp-find-input', placeholder: '替换', spellcheck: 'false', autocomplete: 'off' });
  const replaceBtn = el('button', { class: 'btn btn-sm', text: '替换' });
  const replaceAllBtn = el('button', { class: 'btn btn-sm', text: '全部替换' });
  const replaceRow = el('div', { class: 'fp-find-row fp-find-replace', hidden: true },
    replaceInput, replaceBtn, replaceAllBtn);
  root.append(findRow, replaceRow);

  const ui = { root, findInput, replaceInput, countEl, replaceRow, caseTog, wordTog, regexTog, replaceBtn, replaceAllBtn };

  root.addEventListener('keydown', (e) => {
    if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); closeFind(); return; }
    if (e.ctrlKey && !e.shiftKey && e.key.toLowerCase() === 'h') { e.preventDefault(); openFind(true); }
  });
  findInput.addEventListener('input', () => {
    findState.query = findInput.value;
    scheduleFind(false);
  });
  findInput.addEventListener('keydown', (e) => {
    if (e.key === 'Enter') { e.preventDefault(); findStep(e.shiftKey ? -1 : 1); }
    else if (e.key === 'Tab' && findState.replace) { e.preventDefault(); replaceInput.focus(); replaceInput.select(); }
  });
  replaceInput.addEventListener('input', () => { findState.replacement = replaceInput.value; });
  replaceInput.addEventListener('keydown', (e) => {
    if (e.key === 'Enter') {
      e.preventDefault();
      if (e.ctrlKey || e.metaKey || e.altKey) replaceAllMatches();
      else replaceOne();
    } else if (e.key === 'Tab') {
      e.preventDefault(); findInput.focus(); findInput.select();
    }
  });
  const bindTog = (btn, key) => btn.addEventListener('click', () => {
    findState[key] = !findState[key];
    btn.classList.toggle('is-on', findState[key]);
    scheduleFind(false);
  });
  bindTog(caseTog, 'caseSensitive');
  bindTog(wordTog, 'wholeWord');
  bindTog(regexTog, 'regex');
  prevBtn.addEventListener('click', () => findStep(-1));
  nextBtn.addEventListener('click', () => findStep(1));
  closeBtn.addEventListener('click', closeFind);
  replaceBtn.addEventListener('click', replaceOne);
  replaceAllBtn.addEventListener('click', replaceAllMatches);
  return ui;
}

function escapeRe(s) { return String(s).replace(/[.*+?^${}()|[\]\\]/g, '\\$&'); }

function matcherFor() {
  const q = findState.query;
  if (!q) return null;
  try {
    if (findState.regex) {
      const body = findState.wholeWord ? `\\b(?:${q})\\b` : q;
      return new RegExp(body, findState.caseSensitive ? 'g' : 'gi');
    }
    if (findState.wholeWord) return new RegExp(`\\b${escapeRe(q)}\\b`, findState.caseSensitive ? 'g' : 'gi');
    return q;
  } catch {
    findState.invalid = true;
    return null;
  }
}

const cmpPos = (a, b) => (a.line - b.line) || (a.ch - b.ch);

function clearFindMarks() {
  for (const mark of findState.marks) {
    try { mark.clear(); } catch { /* doc already swapped */ }
  }
  findState.marks = [];
}

function updateFindUi() {
  if (!findUi) return;
  const n = findState.matches.length;
  findUi.countEl.textContent = findState.invalid ? '无效表达式' : !findState.query ? '' : n ? `${findState.index + 1} / ${n}` : '无结果';
  findUi.replaceBtn.disabled = !n;
  findUi.replaceAllBtn.disabled = !n;
}

function selectCurrentMatch(scroll = true) {
  const m = findState.matches[findState.index];
  if (!m) return;
  cm.setSelection(m.from, m.to, { scroll });
}

function collectMatches(keepIndex) {
  if (!cm) return;
  clearFindMarks();
  findState.invalid = false;
  const matcher = matcherFor();
  if (!matcher) {
    findState.matches = [];
    findState.index = 0;
    updateFindUi();
    return;
  }
  const matches = [];
  try {
    const cursor = cm.getSearchCursor(matcher, window.CodeMirror.Pos(cm.firstLine(), 0), { multiline: true });
    while (cursor.findNext()) {
      matches.push({ from: cursor.from(), to: cursor.to() });
      if (matches.length >= 20000) break;
    }
  } catch {
    findState.invalid = true;
  }
  findState.matches = matches;
  if (!matches.length) {
    findState.index = 0;
    updateFindUi();
    return;
  }
  if (keepIndex) {
    findState.index = Math.min(Math.max(0, findState.index), matches.length - 1);
  } else {
    const cur = cm.getCursor('from');
    let idx = matches.findIndex((m) => cmpPos(m.from, cur) >= 0);
    if (idx < 0) idx = 0;
    findState.index = idx;
  }
  cm.operation(() => {
    for (let i = 0; i < Math.min(matches.length, 3000); i++) {
      const m = matches[i];
      if (m.from.line === m.to.line && m.from.ch === m.to.ch) continue;
      findState.marks.push(cm.markText(m.from, m.to, { className: 'fp-find-hit' }));
    }
  });
  updateFindUi();
  selectCurrentMatch(false);
}

function scheduleFind(keepIndex = true) {
  clearTimeout(findTimer);
  findTimer = setTimeout(() => collectMatches(keepIndex), 140);
}

function findStep(dir) {
  if (!findState.open) return;
  if (!findState.matches.length && findState.query) collectMatches(false);
  if (!findState.matches.length) return;
  findState.index = (findState.index + dir + findState.matches.length) % findState.matches.length;
  selectCurrentMatch(true);
  updateFindUi();
}

function replacementText(match, matcher) {
  if (!(matcher instanceof RegExp)) return findState.replacement;
  const raw = cm.getRange(match.from, match.to);
  const re = new RegExp(matcher.source, matcher.flags.replace('g', ''));
  const m = re.exec(raw);
  return findState.replacement.replace(/\$(\$|&|\d)/g, (_, token) => {
    if (token === '$') return '$';
    if (token === '&') return raw;
    const idx = Number(token);
    return m && m[idx] != null ? m[idx] : '';
  });
}

function replaceOne() {
  if (!cm || !findState.matches.length) return;
  const match = findState.matches[findState.index];
  const matcher = matcherFor();
  if (!matcher || !match) return;
  cm.replaceRange(replacementText(match, matcher), match.from, match.to);
  collectMatches(true);
  if (findState.matches.length) selectCurrentMatch(true);
  cm.focus();
  findUi?.findInput.focus();
}

function replaceAllMatches() {
  if (!cm || !findState.matches.length) return;
  const matcher = matcherFor();
  if (!matcher) return;
  const matches = findState.matches.slice();
  cm.operation(() => {
    for (let i = matches.length - 1; i >= 0; i--) {
      const match = matches[i];
      cm.replaceRange(replacementText(match, matcher), match.from, match.to);
    }
  });
  collectMatches(false);
  cm.focus();
  findUi?.findInput.focus();
}

export function openFind(replace = false) {
  if (!cm || !findUi) return false;
  findState.open = true;
  findState.replace = !!replace;
  findUi.root.hidden = false;
  findUi.replaceRow.hidden = !replace;
  const selected = cm.getSelection();
  if (selected && !selected.includes('\n')) {
    findState.query = selected;
  } else if (!findState.query) {
    findState.query = findState.lastQuery || '';
  }
  findUi.findInput.value = findState.query;
  findUi.replaceInput.value = findState.replacement;
  findUi.findInput.focus();
  findUi.findInput.select();
  if (findState.query) collectMatches(false);
  else updateFindUi();
  return true;
}

export function closeFind() {
  if (!findUi) return;
  findState.lastQuery = findState.query || findState.lastQuery;
  findState.open = false;
  findUi.root.hidden = true;
  clearFindMarks();
  cm?.focus();
}

export function openReplace() {
  return openFind(true);
}