import { el, baseName, dirName, fmtAgo, debounce, highlightMatch } from './util.js';
import { icon, fileKind } from './icons.js';
import { api } from './api.js';
import {
  state, setSettings, activeTab, persistConfig, visibleRecents,
  recentDays, restoreDays, rangeDaysLabel, RECENT_RANGE_CHOICES, RESTORE_RANGE_CHOICES,
} from './state.js';
import { ctxMenu, toast, emptyState, confirmDialog } from './ui.js';
import { createTree } from './tree.js';
import { openPath, bookmarkEntry, entryContextMenu, copyPath } from './ops.js';

let host, head, actions, foot;
let tree = null;
let currentView = null;
let outlineData = [];
let searchState = { q: '', regex: false, case: false, results: [], scanned: 0 };

export function initSidebar({ body, headEl, actionsEl, footEl }) {
  host = body;
  head = headEl;
  actions = actionsEl;
  foot = footEl;
}

export function setOutline(items) {
  outlineData = items || [];
  if (currentView === 'outline') renderView('outline');
}

export function refreshTree(dir) { tree?.refresh(dir); }
export function toggleDir(p) { tree?.toggleDir(p); }
export function currentTree() { return tree; }

const VIEW_META = {
  explorer: { title: '资源管理器' },
  search: { title: '全文搜索' },
  recent: { title: '最近打开' },
  bookmarks: { title: '收藏夹' },
  outline: { title: '大纲' },
  settings: { title: '设置' },
};

function viewTitle(view) {
  if (view === 'recent') {
    const days = recentDays();
    return days > 0 ? `最近打开（${rangeDaysLabel(days)}内）` : '最近打开';
  }
  return VIEW_META[view]?.title || view;
}

export function renderView(view) {
  currentView = view;
  stopMemoryTimer();
  host.innerHTML = '';
  actions.innerHTML = '';
  foot.innerHTML = '';
  head.textContent = viewTitle(view);
  if (tree && view !== 'explorer') { tree.destroy(); tree = null; }

  if (view === 'explorer') return renderExplorer();
  if (view === 'search') return renderSearch();
  if (view === 'recent') return renderRecent();
  if (view === 'bookmarks') return renderBookmarks();
  if (view === 'outline') return renderOutline();
  if (view === 'settings') return renderSettings();
}

/* ---------------------------------------------------------------- explorer */
function renderExplorer() {
  const search = el('div', { class: 'side-search' },
    el('span', { html: icon('search') }),
    el('input', {
      placeholder: '按文件名筛选…', spellcheck: 'false',
      oninput: (e) => tree?.setFilter(e.target.value),
    }),
  );
  const treeHost = el('div');
  host.append(search, treeHost);

  tree = createTree(treeHost, { root: state.activeRoot, onOpen: (p) => openPath(p) });

  foot.append(
    el('span', { html: icon('folder'), style: { display: 'grid', placeItems: 'center', color: 'var(--amber)' } }),
    el('span', { style: { flex: '1', minWidth: '0', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', direction: 'rtl', textAlign: 'left' }, text: state.activeRoot || '未选择目录' }),
  );
}

/* ---------------------------------------------------------------- search */
function renderSearch() {
  const input = el('input', {
    placeholder: '在所有文件中搜索内容…', spellcheck: 'false', value: searchState.q,
    oninput: (e) => { searchState.q = e.target.value; run(); },
    onkeydown: (e) => { if (e.key === 'Enter') run(true); },
  });
  const regexBtn = el('button', {
    class: `icon-btn${searchState.regex ? ' is-on' : ''}`, title: '正则表达式', html: icon('code'),
    onclick: (e) => { searchState.regex = !searchState.regex; e.currentTarget.classList.toggle('is-on', searchState.regex); run(true); },
  });
  const caseBtn = el('button', {
    class: `icon-btn${searchState.case ? ' is-on' : ''}`, title: '区分大小写', html: icon('font'),
    onclick: (e) => { searchState.case = !searchState.case; e.currentTarget.classList.toggle('is-on', searchState.case); run(true); },
  });
  const box = el('div', { class: 'side-search' }, el('span', { html: icon('search') }), input, regexBtn, caseBtn);
  const results = el('div');
  host.append(box, results);

  const status = el('span', { style: { flex: '1' } });
  foot.append(el('span', { html: icon('info'), style: { display: 'grid', placeItems: 'center' } }), status);

  const run = debounce(async (force = false) => {
    const q = searchState.q.trim();
    if (!q) { results.innerHTML = ''; results.append(emptyState('输入关键词开始搜索', `将在 ${baseName(state.activeRoot || '')} 下的文本文件中逐行匹配`)); status.textContent = ''; return; }
    if (!state.activeRoot) { results.innerHTML = ''; results.append(emptyState('请先打开文件夹', '点击欢迎页的「打开文件夹」')); return; }
    results.innerHTML = '';
    results.append(el('div', { class: 'node-loading', style: { paddingLeft: '14px' } }, el('span', { class: 'spinner' }), el('span', { text: '搜索中…' })));
    try {
      const data = await api.grep(state.activeRoot, q, { regex: searchState.regex, case: searchState.case, limit: 200 });
      searchState.results = data.results;
      searchState.scanned = data.scanned;
      results.innerHTML = '';
      status.textContent = `${data.results.length} 处匹配 · 扫描 ${data.scanned} 个文件`;
      if (!data.results.length) { results.append(emptyState('没有匹配结果', '试试更短的关键词，或开启正则')); return; }
      const groups = new Map();
      for (const r of data.results) {
        if (!groups.has(r.path)) groups.set(r.path, []);
        groups.get(r.path).push(r);
      }
      for (const [p, hits] of groups) {
        const k = fileKind(baseName(p), hits[0].ext);
        const header = el('div', { class: 'side-section', style: { cursor: 'pointer' } },
          el('span', { style: { display: 'flex', alignItems: 'center', gap: '6px', minWidth: '0' } },
            el('span', { class: 'node-ico', style: { color: k.color, width: '14px', height: '14px' }, html: icon(k.icon) }),
            el('span', { style: { overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', textTransform: 'none', letterSpacing: '0', fontSize: '11.5px', color: 'var(--txt-2)' }, text: baseName(p) }),
          ),
          el('span', { class: 'node-badge', text: String(hits.length) }),
        );
        header.onclick = () => openPath(p, { line: hits[0].line });
        results.append(header);
        for (const h of hits.slice(0, 40)) {
          results.append(el('div', {
            class: 'row-item', style: { paddingTop: '4px', paddingBottom: '4px' },
            onclick: () => openPath(p, { line: h.line, find: q }),
            oncontextmenu: (e) => { e.preventDefault(); ctxMenu(e.clientX, e.clientY, entryContextMenu(e, { path: p, name: baseName(p) }, { isDir: false })); },
          },
            el('span', { class: 'node-meta', style: { minWidth: '34px', textAlign: 'right' }, text: `${h.line}` }),
            el('div', { class: 'row-main' }, el('div', { class: 'row-snippet', html: highlightMatch(h.text.trim(), h.match) })),
          ));
        }
      }
    } catch (err) {
      results.innerHTML = '';
      results.append(emptyState('搜索失败', err.message));
      status.textContent = '';
    }
  }, 320);

  results.append(emptyState('输入关键词开始搜索', `将在 ${baseName(state.activeRoot || '')} 下的文本文件中逐行匹配`));
  setTimeout(() => input.focus(), 30);
}

/* ---------------------------------------------------------------- recent */
function renderRecent() {
  const visible = visibleRecents(state.recents);
  const days = recentDays();
  if (days > 0) {
    actions.append(el('button', {
      class: 'icon-btn', title: '清空最近记录', html: icon('trash'),
      onclick: async () => {
        const ok = await confirmDialog('清空最近打开记录？', '不会影响磁盘上的任何文件。', { confirmLabel: '清空', danger: true });
        if (!ok) return;
        state.recents = [];
        persistConfig();
        renderView('recent');
        toast('已清空最近记录', { kind: 'success' });
      },
    }));
  }
  if (!visible.length) {
    host.append(days <= 0
      ? emptyState('历史记录已关闭', '可在「设置 → 历史记录查看范围」中选择保留时长')
      : emptyState('还没有打开过文件', '从资源管理器或 Ctrl+P 打开一个文件试试'));
    return;
  }
  for (const r of visible) {
    const k = fileKind(r.name, r.ext);
    host.append(el('div', {
      class: 'row-item',
      onclick: () => openPath(r.path),
      oncontextmenu: (e) => {
        e.preventDefault();
        ctxMenu(e.clientX, e.clientY, [
          { icon: 'eye', text: '打开', run: () => openPath(r.path) },
          { icon: 'copy', text: '复制路径', run: () => copyPath(r.path) },
          { icon: 'folder', text: '在资源管理器中显示', run: () => api.reveal(r.path) },
          '-',
          {
            icon: 'close', text: '从列表移除', danger: true, run: () => {
              state.recents = state.recents.filter((x) => x.path !== r.path);
              persistConfig();
              renderView('recent');
            },
          },
        ]);
      },
    },
      el('span', { class: 'node-ico', style: { color: k.color }, html: icon(k.icon) }),
      el('div', { class: 'row-main' },
        el('div', { class: 'row-title', text: r.name }),
        el('div', { class: 'row-sub', text: dirName(r.path) }),
      ),
      el('span', { class: 'node-meta', text: fmtAgo(r.at) }),
    ));
  }
  foot.append(el('span', { text: `${visible.length} 条记录 · 最近 ${rangeDaysLabel(days)}` }));
}

/* ---------------------------------------------------------------- bookmarks */
function renderBookmarks() {
  const tab = activeTab();
  actions.append(el('button', {
    class: 'icon-btn', title: '收藏当前文件', html: icon('plus'),
    onclick: () => {
      if (!tab?.path) { toast('当前没有打开的文件', { kind: 'warn' }); return; }
      bookmarkEntry(tab.path, tab.name);
      renderView('bookmarks');
    },
  }));
  if (!state.bookmarks.length) {
    host.append(emptyState('收藏夹是空的', '在文件上右键选择「加入收藏」，或点击此处右上角 +'));
    return;
  }
  for (const b of state.bookmarks) {
    const k = fileKind(b.name, b.name.split('.').pop());
    host.append(el('div', {
      class: 'row-item',
      onclick: () => openPath(b.path),
      oncontextmenu: (e) => {
        e.preventDefault();
        ctxMenu(e.clientX, e.clientY, [
          { icon: 'eye', text: '打开', run: () => openPath(b.path) },
          { icon: 'folder', text: '在资源管理器中显示', run: () => api.reveal(b.path) },
          '-',
          { icon: 'close', text: '取消收藏', danger: true, run: () => { bookmarkEntry(b.path, b.name); renderView('bookmarks'); } },
        ]);
      },
    },
      el('span', { class: 'node-ico', style: { color: 'var(--amber)' }, html: icon('star') }),
      el('div', { class: 'row-main' },
        el('div', { class: 'row-title', text: b.name }),
        el('div', { class: 'row-sub', text: dirName(b.path) }),
      ),
      el('span', { class: 'node-ico', style: { color: k.color, width: '14px', height: '14px' }, html: icon(k.icon) }),
    ));
  }
  foot.append(el('span', { text: `${state.bookmarks.length} 个收藏` }));
}

/* ---------------------------------------------------------------- outline */
function renderOutline() {
  const tab = activeTab();
  actions.append(el('button', { class: 'icon-btn', title: '刷新大纲', html: icon('refresh'), onclick: () => renderView('outline') }));
  if (!tab) { host.append(emptyState('没有打开的文件', '打开一个 Markdown、代码或 JSON 文件查看结构')); return; }
  if (!outlineData.length) {
    host.append(emptyState('该文件没有可提取的结构', 'Markdown 标题、代码符号、JSON 键、表格列会自动出现在这里'));
    return;
  }
  const filterInput = el('input', {
    placeholder: '筛选大纲…', spellcheck: 'false',
    oninput: (e) => {
      const q = e.target.value.toLowerCase();
      host.querySelectorAll('.outline-item').forEach((n) => {
        n.style.display = n.dataset.text.includes(q) ? '' : 'none';
      });
    },
  });
  host.append(el('div', { class: 'side-search' }, el('span', { html: icon('search') }), filterInput));
  for (const o of outlineData) {
    const kindCls = o.kind?.startsWith('h') ? `ol-${o.kind}` : o.kind === 'fn' ? 'ol-fn' : 'ol-key';
    const badge = o.kind?.startsWith('h') ? `H${o.kind[1]}` : o.kind === 'fn' ? 'ƒ' : o.kind === 'key' ? '⌗' : '·';
    const item = el('div', {
      class: `outline-item ${kindCls}`,
      style: { paddingLeft: `${12 + (o.level ? (o.level - 1) * 11 : 0)}px` },
      dataset: { text: o.text.toLowerCase() },
      title: o.text,
      onclick: () => {
        const handle = window.__peekHandle?.();
        if (o.id && handle?.scrollToId) handle.scrollToId(o.id);
        else if (o.id) document.getElementById(o.id)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
        else if (o.line && handle?.scrollToLine) handle.scrollToLine(o.line);
        else if (o.page && handle?.goTo) handle.goTo(o.page);
        else if (o.slide) document.querySelectorAll('.slide-card')[o.slide - 1]?.scrollIntoView({ behavior: 'smooth', block: 'start' });
        else if (o.cell !== undefined) document.querySelectorAll('.nb-cell')[o.cell]?.scrollIntoView({ behavior: 'smooth', block: 'start' });
        host.querySelectorAll('.outline-item').forEach((n) => n.classList.remove('is-active'));
        item.classList.add('is-active');
      },
    },
      el('span', { class: 'ol-kind', text: badge }),
      el('span', { class: 'ol-text', text: o.text }),
      o.line ? el('span', { class: 'node-meta', text: String(o.line) }) : null,
    );
    host.append(item);
  }
  foot.append(el('span', { text: `${outlineData.length} 个条目 · ${tab.name}` }));
}

/* ---------------------------------------------------------------- settings */
function renderSettings() {
  const wrap = el('div', { class: 'settings' });
  host.append(wrap);

  const group = (title) => {
    const g = el('div', { class: 'set-group' }, el('h4', { text: title }));
    wrap.append(g);
    return g;
  };
  const row = (g, label, hint, control) => {
    g.append(el('div', { class: 'set-row' },
      el('div', { class: 'set-label' }, el('b', { text: label }), hint ? el('span', { text: hint }) : null),
      control,
    ));
  };
  const toggle = (value, onChange) => {
    const input = el('input', { type: 'checkbox', ...(value ? { checked: true } : {}) });
    input.onchange = () => onChange(input.checked);
    return el('label', { class: 'switch' }, input, el('i'));
  };

  const g1 = group('外观');
  const themeSel = el('select', { class: 'field' },
    el('option', { value: 'dark', text: '深色' }),
    el('option', { value: 'light', text: '浅色' }),
  );
  themeSel.value = state.settings.theme;
  themeSel.onchange = () => window.__peekSetSetting?.({ theme: themeSel.value });
  row(g1, '主题', '深色更适合长时间阅读代码', themeSel);

  const g2 = group('编辑');
  row(g2, '自动换行', '源码与代码预览', toggle(state.settings.wordWrap, (v) => window.__peekSetSetting?.({ wordWrap: v })));
  const tabSel = el('select', { class: 'field' }, ...[2, 4, 8].map((n) => el('option', { value: String(n), text: `${n} 空格` })));
  tabSel.value = String(state.settings.tabSize);
  tabSel.onchange = () => window.__peekSetSetting?.({ tabSize: Number(tabSel.value) });
  row(g2, '缩进宽度', 'Tab 键插入的空格数', tabSel);
  row(g2, '显示隐藏文件', '以 . 或 $ 开头的项目', toggle(state.settings.showHidden, (v) => { setSettings({ showHidden: v }); tree?.refresh(); }));

  const g3 = group('历史记录与恢复');
  const rangeSelect = (choices, current, labels, onChange) => {
    // Keep a hand-edited value (e.g. 10 days) visible instead of blanking it.
    const values = choices.includes(current) ? choices : [...choices, current].sort((a, b) => a - b);
    const sel = el('select', { class: 'field' },
      ...values.map((n) => el('option', { value: String(n), text: labels(n) })));
    sel.value = String(current);
    sel.onchange = () => onChange(Number(sel.value));
    return sel;
  };
  const recentSel = rangeSelect(RECENT_RANGE_CHOICES, recentDays(), (n) => (
    n === 0 ? '从不保留'
      : n === 7 ? '一周'
        : n === 14 ? '两周'
          : n === 30 ? '一个月'
            : `${n} 天`
  ), (n) => window.__peekSetSetting?.({ recentDays: n }));
  row(g3, '历史记录查看范围', '只显示这段时间内打开过的文件（记录最多保留 30 天）；选“从不保留”会立即清空并停止记录。', recentSel);

  const restoreSel = rangeSelect(RESTORE_RANGE_CHOICES, restoreDays(), (n) => (
    n === 0 ? '从不打开'
      : n === 7 ? '一周内'
        : n === 30 ? '一个月内'
          : `${n} 天内`
  ), (n) => window.__peekSetSetting?.({ restoreDays: n }));
  row(g3, '打开新文件时恢复未关闭的文件', '启动时顺带打开上次退出前仍未关闭的标签页，只恢复所选范围内的文件；选“从不打开”则不再恢复。', restoreSel);

  renderMemorySection(group('内存'));

  const g4 = group('快捷键');
  const KEYS = [
    ['快速打开文件', 'Ctrl P'], ['从磁盘打开文件', 'Ctrl O'], ['命令面板', 'Ctrl Shift P'], ['全文搜索', 'Ctrl Shift F'],
    ['保存文件', 'Ctrl S'], ['关闭标签', 'Ctrl W'], ['切换预览 / 源码', 'Ctrl Shift V'],
    ['分屏编辑', 'Ctrl Shift D'], ['查找替换', 'Ctrl H'], ['资源管理器', 'Ctrl Shift E'],
    ['大纲', 'Ctrl Shift O'], ['切换主题', 'Ctrl Shift L'], ['刷新文件', 'Ctrl R'],
    ['重命名', 'F2'], ['删除', 'Del'], ['复制路径', 'Ctrl Shift C'],
  ];
  const kl = el('div', { style: { display: 'flex', flexDirection: 'column', gap: '6px' } });
  KEYS.forEach(([label, keys]) => {
    kl.append(el('div', { class: 'shortcut-row' },
      el('span', { text: label }),
      el('span', { class: 'keys' }, keys.split(' ').map((k) => el('kbd', { text: k }))),
    ));
  });
  g4.append(kl);

  const g5 = group('更新');
  renderUpdateSection(g5);

  const g6 = group('关于');
  g6.append(el('div', { class: 'form-hint', style: { lineHeight: '1.8' }, html:
    `<b style="color:var(--txt-2)">FileMeow ${window.peekDesktop?.appVersion || ''}</b><br>独立文件预览与轻量编辑器，按 Ctrl+O 从磁盘直接打开文件。<br>
     支持 Markdown / 代码 / JSON / CSV / Excel / PDF / Word / PPT / 压缩包 / Notebook。<br>
     所有数据仅在本机处理，服务绑定 127.0.0.1，不会上传任何文件内容。` }));

  foot.append(el('span', { text: '设置会自动保存到本机' }));
}

/* ---------------------------------------------------------------- memory
   The one settings section whose value is always changing, so it polls while it
   is on screen and stops the moment another view is opened. */
let memTimer = null;
function stopMemoryTimer() {
  if (memTimer) { clearInterval(memTimer); memTimer = null; }
}

const PROCESS_LABEL = { Browser: '主进程', Tab: '渲染', GPU: 'GPU', Utility: '服务', Zygote: '预加载' };
const processLabel = (p) => PROCESS_LABEL[p.type] || p.type;

function renderMemorySection(g) {
  if (!window.peekDesktop?.memory) {
    g.append(el('div', { class: 'form-hint', text: '浏览器模式无法读取进程内存。' }));
    return;
  }
  const total = el('b', { text: '—' });
  const detail = el('div', { class: 'form-hint', text: '正在读取…' });
  const btn = el('button', { class: 'btn btn-sm', text: '释放内存' });
  g.append(el('div', { class: 'set-row' }, el('div', { class: 'set-label' }, el('b', { text: '内存占用' }), detail), total));
  g.append(el('div', { style: { display: 'flex', gap: '8px', alignItems: 'center', padding: '2px 0 8px', flexWrap: 'wrap' } },
    btn, el('span', { class: 'form-hint', style: { flex: '1 1 90px' }, text: '含 GPU 与后台编辑器' })));

  const paint = (snap) => {
    total.textContent = `${snap.totalMB} MB`;
    const top = [...snap.processes].sort((a, b) => b.workingSetMB - a.workingSetMB).slice(0, 3);
    // 任务管理器式的工作集会随闲置被系统裁掉；真正占住的是私有提交。
    const mode = snap.gpuCompositing
      ? (String(snap.gpuCompositing).startsWith('enabled') ? ' · 硬件加速' : ' · 软件渲染')
      : '';
    detail.textContent = `实占 ${snap.totalPrivateMB} MB · ${top.map((p) => `${processLabel(p)} ${p.workingSetMB}`).join(' · ')}${mode}`;
  };
  const sidebarVisible = () => !document.getElementById('sidebar')?.classList.contains('is-hidden');
  const refresh = async () => {
    // The section keeps polling while it is the open view; stop doing any work
    // when the sidebar itself is hidden.
    if (document.hidden || !sidebarVisible()) return;
    const snap = await window.peekDesktop.memory().catch(() => null);
    if (snap) paint(snap);
  };

  let busy = false;
  btn.onclick = async () => {
    if (busy) return;
    busy = true;
    btn.disabled = true;
    btn.textContent = '正在释放…';
    const before = await window.peekDesktop.memory().catch(() => null);
    let released = 0;
    try { released = (await window.__peekReleaseMemory?.())?.released || 0; } catch { /* ignore */ }
    await new Promise((r) => setTimeout(r, 450));
    const after = await window.peekDesktop.memory().catch(() => null);
    if (after) paint(after);
    const freed = before && after ? before.totalMB - after.totalMB : 0;
    toast('已释放内存', {
      msg: [released ? `${released} 个后台编辑器已关闭` : '', freed > 15 ? `约 ${freed} MB` : ''].filter(Boolean).join(' · ') || '已请求回收',
      kind: 'success',
      timeout: 2400,
    });
    btn.textContent = '释放内存';
    btn.disabled = false;
    busy = false;
  };

  refresh();
  memTimer = setInterval(refresh, 3000);
}

/* ---------------------------------------------------------------- updates
   Settings → 更新. The state lives outside renderSettings so leaving the panel
   does not forget a finished download: coming back shows 立即安装 again. */
const updateState = {
  phase: 'idle', info: null, progress: null, message: '', version: '', downloaded: null,
};
let updateRefs = null;
let updateProgressBound = false;

function bindUpdateProgress() {
  if (updateProgressBound) return;
  const desk = window.peekDesktop;
  if (typeof desk?.onUpdateProgress !== 'function') return;
  updateProgressBound = true;
  desk.onUpdateProgress((progress) => {
    if (updateState.phase !== 'downloading') return;
    updateState.progress = progress;
    paintUpdate();
  });
}

const updateMb = (bytes) => `${Math.max(1, Math.round(bytes / 1024 / 1024))} MB`;

function paintUpdate() {
  const refs = updateRefs;
  if (!refs || !refs.btn.isConnected) { updateRefs = null; return; }
  const { badge, hint, btn, status } = refs;
  const { phase, info, version, progress, message } = updateState;
  badge.textContent = version ? `v${version}` : 'v—';
  btn.className = 'btn';
  btn.disabled = false;
  status.classList.toggle('is-error', phase === 'error');
  if (!window.peekDesktop) {
    hint.textContent = '桌面版功能';
    btn.textContent = '检查更新';
    btn.disabled = true;
    status.textContent = '浏览器模式无法自动更新，请在安装版或桌面版中使用。';
    return;
  }
  switch (phase) {
    case 'checking':
      hint.textContent = '正在连接 GitHub…';
      btn.textContent = '检查中…';
      btn.disabled = true;
      status.textContent = '';
      break;
    case 'downloading':
      hint.textContent = info ? `正在下载 v${info.latest}` : '正在下载…';
      btn.textContent = progress?.percent ? `下载 ${progress.percent}%` : '下载中…';
      btn.disabled = true;
      status.textContent = progress?.received
        ? `${updateMb(progress.received)} / ${progress?.total ? updateMb(progress.total) : '—'} · 下载完成后即可安装`
        : `正在下载 ${info?.asset?.name || '安装包'}…`;
      break;
    case 'downloaded':
      hint.textContent = `已下载 v${info?.latest || ''}`;
      btn.textContent = '立即安装';
      btn.className = 'btn btn-primary';
      status.textContent = '安装会关闭 FileMeow 后启动安装程序；未保存的文档会先提示保存。';
      break;
    case 'installing':
      hint.textContent = `正在安装 v${info?.latest || ''}`;
      btn.textContent = '启动安装程序…';
      btn.disabled = true;
      status.textContent = 'FileMeow 关闭后会自动打开安装程序，按提示完成安装。';
      break;
    case 'latest':
      hint.textContent = '已是最新版本';
      btn.textContent = '重新检查';
      status.textContent = `当前 v${version} 就是 GitHub 上发布的最新版本。`;
      break;
    case 'error':
      hint.textContent = '检查失败';
      btn.textContent = '重试';
      status.textContent = message || '检查更新失败。';
      break;
    default:
      hint.textContent = '检查是否有新版本';
      btn.textContent = '检查更新';
      status.textContent = '从 GitHub 检查最新版本，发现新版本会直接下载安装包。';
  }
}

async function checkUpdate() {
  const desk = window.peekDesktop;
  if (!desk) return;
  updateState.phase = 'checking';
  updateState.message = '';
  updateState.progress = null;
  updateState.info = null;
  paintUpdate();
  const result = await desk.updateCheck().catch((err) => ({ ok: false, message: String((err && err.message) || err) }));
  if (!result || !result.ok) {
    updateState.phase = 'error';
    updateState.message = result?.message || '检查更新失败。';
    paintUpdate();
    return;
  }
  updateState.info = result;
  if (!result.newer) {
    updateState.phase = 'latest';
    paintUpdate();
    return;
  }
  if (!result.asset) {
    updateState.phase = 'error';
    updateState.message = `GitHub 上 v${result.latest} 没有提供 Windows 安装包。`;
    paintUpdate();
    return;
  }
  // a newer release: one click downloads it, then the same button installs
  updateState.phase = 'downloading';
  updateState.progress = { received: 0, total: result.asset.size || 0, percent: 0 };
  paintUpdate();
  const download = await desk.updateDownload().catch((err) => ({ ok: false, message: String((err && err.message) || err) }));
  if (!download || !download.ok) {
    updateState.phase = 'error';
    updateState.message = download?.message || '下载安装包失败。';
    paintUpdate();
    return;
  }
  updateState.downloaded = download;
  updateState.phase = 'downloaded';
  paintUpdate();
}

async function installUpdate() {
  const desk = window.peekDesktop;
  if (!desk || updateState.phase !== 'downloaded') return;
  updateState.phase = 'installing';
  paintUpdate();
  const result = await desk.updateInstall().catch((err) => ({ ok: false, message: String((err && err.message) || err) }));
  if (result && result.ok === false) {
    updateState.phase = 'error';
    updateState.message = result.message || '无法启动安装程序。';
    paintUpdate();
  }
}

function renderUpdateSection(group) {
  const badge = el('span', { class: 'update-badge', text: 'v—' });
  // The version hint used to sit beside the badge and wrapped onto a second
  // line in the narrow settings column. Its state text is redundant: the
  // button already says "检查更新"/"检查中…"/"下载中…", and the status line
  // below reports the result.
  const hint = el('span', { class: 'update-hint', text: '' });
  hint.hidden = true;
  const btn = el('button', { class: 'btn', text: '检查更新' });
  const status = el('div', { class: 'update-status', text: '' });
  group.append(el('div', { class: 'update-box' },
    el('div', { class: 'update-head' },
      el('div', { class: 'update-line' }, badge),
      btn),
    status));
  updateRefs = { badge, hint, btn, status };
  btn.onclick = () => {
    if (updateState.phase === 'downloaded') { void installUpdate(); return; }
    if (['checking', 'downloading', 'installing'].includes(updateState.phase)) return;
    void checkUpdate();
  };
  bindUpdateProgress();
  updateState.version = window.peekDesktop?.appVersion || updateState.version;
  paintUpdate();
}
