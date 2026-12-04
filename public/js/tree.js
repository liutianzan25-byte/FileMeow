import { el, esc, baseName, dirName, fmtBytes, debounce, highlightMatch } from './util.js';
import { icon, fileKind } from './icons.js';
import { api } from './api.js';
import { state } from './state.js';
import { ctxMenu, toast, emptyState } from './ui.js';
import { entryContextMenu, openPath, moveEntry } from './ops.js';

export function createTree(host, { root, onOpen }) {
  const expanded = new Set();
  const cache = new Map();
  const nodeIndex = new Map();
  let selected = null;
  let filter = '';
  let destroyed = false;
  let treeWrap = el('div', { class: 'tree' });
  let flatWrap = el('div', { style: { display: 'none' } });
  host.append(treeWrap, flatWrap);

  const sep = state.boot?.sep || '\\';

  async function loadDir(dir) {
    if (cache.has(dir)) return cache.get(dir);
    const data = await api.list(dir, state.settings.showHidden);
    cache.set(dir, data.entries);
    return data.entries;
  }

  function makeNode(entry, depth) {
    const k = fileKind(entry.name, entry.ext, entry.dir);
    const isOpen = expanded.has(entry.path);
    const node = el('div', {
      class: `node${selected === entry.path ? ' is-selected' : ''}${entry.dir && isOpen ? ' is-open' : ''}`,
      style: { paddingLeft: `${6 + depth * 13}px` },
      dataset: { path: entry.path, dir: entry.dir ? '1' : '0' },
      title: entry.path,
      draggable: 'true',
    },
      el('span', { class: `twisty${entry.dir ? (isOpen ? ' is-open' : '') : ' is-leaf'}`, html: icon('chevron-right') }),
      el('span', { class: 'node-ico', style: { color: k.color }, html: icon(entry.dir && isOpen ? 'folder-open' : k.icon) }),
      el('span', { class: 'node-name', text: entry.name }),
      entry.dir ? null : el('span', { class: 'node-meta', text: entry.size > 0 ? fmtBytes(entry.size) : '' }),
    );
    nodeIndex.set(entry.path, node);

    const kids = el('div', { class: 'kids', hidden: !isOpen });
    if (entry.dir && isOpen) fillKids(kids, entry.path, depth + 1);

    node.addEventListener('click', (e) => {
      e.stopPropagation();
      select(entry.path);
      if (entry.dir) toggle(entry.path, node, kids, depth);
      else onOpen(entry.path);
    });
    node.addEventListener('contextmenu', (e) => {
      e.preventDefault();
      e.stopPropagation();
      select(entry.path);
      ctxMenu(e.clientX, e.clientY, entryContextMenu(e, entry, { isDir: entry.dir }));
    });
    node.addEventListener('dragstart', (e) => {
      e.dataTransfer.setData('text/x-peek-path', entry.path);
      e.dataTransfer.effectAllowed = 'move';
      node.classList.add('is-cut');
    });
    node.addEventListener('dragend', () => node.classList.remove('is-cut'));
    if (entry.dir) {
      node.addEventListener('dragover', (e) => {
        if (!e.dataTransfer.types.includes('text/x-peek-path')) return;
        e.preventDefault();
        e.stopPropagation();
        node.style.background = 'var(--sel)';
      });
      node.addEventListener('dragleave', () => { node.style.background = ''; });
      node.addEventListener('drop', (e) => {
        node.style.background = '';
        const from = e.dataTransfer.getData('text/x-peek-path');
        if (!from || from === entry.path) return;
        e.preventDefault();
        e.stopPropagation();
        moveEntry(from, entry.path);
      });
    }
    return { node, kids };
  }

  async function fillKids(kids, dir, depth) {
    kids.innerHTML = '';
    kids.append(el('div', { class: 'node-loading', style: { paddingLeft: `${12 + depth * 13}px` } }, el('span', { class: 'spinner' }), el('span', { text: '读取中…' })));
    try {
      const entries = await loadDir(dir);
      if (destroyed) return;
      kids.innerHTML = '';
      if (!entries.length) {
        kids.append(el('div', { class: 'node-loading', style: { paddingLeft: `${12 + depth * 13}px`, color: 'var(--txt-4)' }, text: '（空文件夹）' }));
        return;
      }
      const frag = document.createDocumentFragment();
      for (const entry of entries) {
        const { node, kids: sub } = makeNode(entry, depth);
        frag.append(node, sub);
      }
      kids.append(frag);
    } catch (err) {
      kids.innerHTML = '';
      kids.append(el('div', { class: 'node-loading', style: { paddingLeft: `${12 + depth * 13}px`, color: 'var(--red)' }, text: err.message }));
    }
  }

  async function toggle(dir, node, kids, depth) {
    if (expanded.has(dir)) {
      expanded.delete(dir);
      kids.hidden = true;
      node.classList.remove('is-open');
      node.querySelector('.twisty').classList.remove('is-open');
      node.querySelector('.node-ico').innerHTML = icon('folder');
    } else {
      expanded.add(dir);
      kids.hidden = false;
      node.classList.add('is-open');
      node.querySelector('.twisty').classList.add('is-open');
      node.querySelector('.node-ico').innerHTML = icon('folder-open');
      await fillKids(kids, dir, depth + 1);
    }
  }

  function select(p) {
    if (selected && nodeIndex.get(selected)) nodeIndex.get(selected).classList.remove('is-selected');
    selected = p;
    const node = nodeIndex.get(p);
    if (node) node.classList.add('is-selected');
  }

  async function buildRoot() {
    treeWrap.innerHTML = '';
    nodeIndex.clear();
    if (!root) {
      treeWrap.append(emptyState('尚未打开文件夹', '点击欢迎页的「打开文件夹」选择一个文件夹'));
      return;
    }
    const rootNode = el('div', { class: 'node is-open', style: { paddingLeft: '6px' }, dataset: { path: root, dir: '1' } },
      el('span', { class: 'twisty is-open', html: icon('chevron-right') }),
      el('span', { class: 'node-ico', style: { color: 'var(--amber)' }, html: icon('folder-open') }),
      el('span', { class: 'node-name', style: { fontWeight: '600' }, text: baseName(root) || root }),
    );
    const kids = el('div', { class: 'kids' });
    rootNode.onclick = () => toggle(root, rootNode, kids, 0);
    rootNode.oncontextmenu = (e) => {
      e.preventDefault();
      ctxMenu(e.clientX, e.clientY, entryContextMenu(e, { path: root, name: baseName(root) }, { isDir: true }));
    };
    treeWrap.append(rootNode, kids);
    expanded.add(root);
    await fillKids(kids, root, 1);
  }

  const runFilter = debounce(async () => {
    if (!filter) {
      flatWrap.style.display = 'none';
      treeWrap.style.display = '';
      return;
    }
    treeWrap.style.display = 'none';
    flatWrap.style.display = '';
    flatWrap.innerHTML = '';
    flatWrap.append(el('div', { class: 'node-loading', style: { paddingLeft: '14px' } }, el('span', { class: 'spinner' }), el('span', { text: '搜索中…' })));
    try {
      const { results } = await api.search(root, filter, 200);
      if (destroyed) return;
      flatWrap.innerHTML = '';
      if (!results.length) {
        flatWrap.append(emptyState('没有匹配的文件', `在 ${baseName(root)} 下未找到「${filter}」`));
        return;
      }
      for (const r of results) {
        const k = fileKind(r.name, r.ext);
        flatWrap.append(el('div', {
          class: 'row-item',
          onclick: () => onOpen(r.path),
          oncontextmenu: (e) => { e.preventDefault(); ctxMenu(e.clientX, e.clientY, entryContextMenu(e, { path: r.path, name: r.name }, { isDir: false })); },
        },
          el('span', { class: 'node-ico', style: { color: k.color }, html: icon(k.icon) }),
          el('div', { class: 'row-main' },
            el('div', { class: 'row-title', html: highlightMatch(r.name, filter) }),
            el('div', { class: 'row-sub', text: dirName(r.rel) }),
          ),
        ));
      }
    } catch (err) {
      flatWrap.innerHTML = '';
      flatWrap.append(emptyState('搜索失败', err.message));
    }
  }, 240);

  async function reveal(p) {
    if (!p || !root) return;
    const parts = [];
    let cur = dirName(p);
    const normRoot = root.replace(/[\\/]+$/, '');
    while (cur && cur.replace(/[\\/]+$/, '') !== normRoot && parts.length < 40) {
      parts.unshift(cur);
      const up = dirName(cur);
      if (up === cur) break;
      cur = up;
    }
    for (const dir of parts) {
      expanded.add(dir);
      const node = nodeIndex.get(dir);
      if (node) {
        const kids = node.nextElementSibling;
        if (kids && kids.classList.contains('kids')) {
          kids.hidden = false;
          node.classList.add('is-open');
          node.querySelector('.twisty')?.classList.add('is-open');
          const ico = node.querySelector('.node-ico');
          if (ico) ico.innerHTML = icon('folder-open');
          await fillKids(kids, dir, depthOf(dir));
        }
      }
    }
    select(p);
    const node = nodeIndex.get(p);
    node?.scrollIntoView({ block: 'nearest' });
  }

  function depthOf(dir) {
    const rel = dir.slice(root.length).split(/[\\/]/).filter(Boolean);
    return rel.length + 1;
  }

  function refresh(dir) {
    if (dir) {
      cache.delete(dir);
      const node = nodeIndex.get(dir);
      if (node && expanded.has(dir)) {
        const kids = node.nextElementSibling;
        if (kids?.classList.contains('kids')) fillKids(kids, dir, depthOf(dir));
      }
    } else {
      cache.clear();
      buildRoot();
    }
  }

  buildRoot();

  return {
    refresh,
    reveal,
    select,
    setFilter(q) { filter = q.trim(); runFilter(); },
    get root() { return root; },
    setRoot(r) { root = r; expanded.clear(); cache.clear(); buildRoot(); },
    toggleDir(dir) {
      const node = nodeIndex.get(dir);
      if (!node) return;
      const kids = node.nextElementSibling;
      if (kids?.classList.contains('kids')) toggle(dir, node, kids, depthOf(dir) - 1);
    },
    destroy() { destroyed = true; host.innerHTML = ''; },
  };
}