import { api } from './api.js';
import { state } from './state.js';
import { toast, confirmDialog, modal, promptDialog } from './ui.js';
import { el, baseName, dirName, joinPath, fmtBytes } from './util.js';
import { icon, isTextFile, isRunnableFile } from './icons.js';

const sep = () => state.boot?.sep || '\\';

export async function openPath(p, opts = {}) {
  return window.__peekOpen?.(p, opts);
}

export async function revealPath(p) {
  try { await api.reveal(p); } catch (e) { toast('定位失败', { msg: e.message, kind: 'error' }); }
}

export async function copyPath(p) {
  const { copyText } = await import('./util.js');
  const ok = await copyText(p);
  toast(ok ? '已复制路径' : '复制失败', { msg: p, kind: ok ? 'success' : 'error', timeout: 2200 });
}

export async function renameEntry(p) {
  const old = baseName(p);
  const name = await promptDialog('重命名', `原名称：<b style="color:var(--txt-2)">${old}</b>`, {
    value: old,
    label: '新名称',
    validate: (v) => {
      if (!v) return '名称不能为空';
      if (v === old) return '名称未变化';
      if (/[\\/:*?"<>|]/.test(v)) return '名称不能包含 \\ / : * ? " < > |';
      return null;
    },
  });
  if (!name) return null;
  const to = joinPath(dirName(p), name, sep());
  try {
    await api.rename(p, to);
    toast('已重命名', { msg: `${old} → ${name}`, kind: 'success' });
    window.__peekRefreshTree?.(dirName(p));
    window.__peekRenamed?.(p, to);
    return to;
  } catch (e) {
    toast('重命名失败', { msg: e.message, kind: 'error' });
    return null;
  }
}

export async function duplicateEntry(p) {
  try {
    const res = await api.duplicate(p);
    toast('已创建副本', { msg: baseName(res.path), kind: 'success' });
    window.__peekRefreshTree?.(dirName(p));
    return res.path;
  } catch (e) {
    toast('复制失败', { msg: e.message, kind: 'error' });
    return null;
  }
}

export async function deleteEntry(p, { isDir = false } = {}) {
  const name = baseName(p);
  const ok = await confirmDialog(
    `删除${isDir ? '文件夹' : '文件'}「${name}」？`,
    state.boot?.platform === 'win32'
      ? '项目将被移入<b style="color:var(--txt-2)">回收站</b>，可以随时还原。'
      : '项目将被直接删除。',
    { confirmLabel: '移入回收站', danger: true },
  );
  if (!ok) return false;
  try {
    await api.remove(p, false);
    window.__peekRefreshTree?.(dirName(p));
    window.__peekClosed?.(p);
    toast('已移入回收站', {
      msg: name,
      kind: 'success',
      timeout: 6000,
    });
    return true;
  } catch (e) {
    toast('删除失败', { msg: e.message, kind: 'error' });
    return false;
  }
}

export async function moveEntry(from, toDir) {
  const name = baseName(from);
  const to = joinPath(toDir, name, sep());
  if (to === from) return;
  try {
    await api.rename(from, to);
    window.__peekRefreshTree?.(dirName(from));
    window.__peekRefreshTree?.(toDir);
    window.__peekRenamed?.(from, to);
    toast('已移动', {
      msg: `${name} → ${toDir}`,
      kind: 'success',
      timeout: 6000,
      action: { label: '撤销', run: async () => { try { await api.rename(to, from); window.__peekRefreshTree?.(toDir); window.__peekRefreshTree?.(dirName(from)); window.__peekRenamed?.(to, from); toast('已撤销移动', { kind: 'success' }); } catch (e) { toast('撤销失败', { msg: e.message, kind: 'error' }); } } },
    });
  } catch (e) {
    toast('移动失败', { msg: e.message, kind: 'error' });
  }
}

export function bookmarkEntry(p, name) {
  const exists = state.bookmarks.some((b) => b.path === p);
  if (exists) {
    state.bookmarks = state.bookmarks.filter((b) => b.path !== p);
    toast('已取消收藏', { msg: name || baseName(p), timeout: 1800 });
  } else {
    state.bookmarks = [{ path: p, name: name || baseName(p), at: Date.now() }, ...state.bookmarks].slice(0, 80);
    toast('已加入收藏', { msg: name || baseName(p), kind: 'success', timeout: 1800 });
  }
  window.__peekBookmarks?.();
  import('./state.js').then((m) => m.persistConfig());
}

export async function showFileInfo(p) {
  try {
    const meta = await api.file(p);
    const rows = [
      ['名称', meta.name],
      ['完整路径', meta.path],
      ['大小', `${fmtBytes(meta.size)}（${meta.size.toLocaleString()} 字节）`],
      ['类型', meta.kind === 'text' ? `文本 · ${meta.encoding}` : '二进制'],
      ['行数', meta.lines ? meta.lines.toLocaleString() : '—'],
      ['修改时间', new Date(meta.mtime).toLocaleString('zh-CN')],
      ['创建时间', new Date(meta.birthtime).toLocaleString('zh-CN')],
      ['可写', meta.readonly ? '否（只读）' : '是'],
    ];
    modal({
      title: '文件信息',
      width: 560,
      body: el('dl', { class: 'info-grid', style: { margin: '0' } },
        rows.flatMap(([k, v]) => [el('dt', { text: k }), el('dd', { text: String(v) })])),
      actions: [
        { label: '复制路径', value: 'copy' },
        { label: '关闭', value: null },
      ],
    }).then((v) => { if (v === 'copy') copyPath(p); });
  } catch (e) {
    toast('读取信息失败', { msg: e.message, kind: 'error' });
  }
}

export function entryContextMenu(e, entry, { isDir }) {
  const p = entry.path;
  const name = entry.name || baseName(p);
  const ext = String(entry.ext || (name.includes('.') ? name.split('.').pop() : '')).toLowerCase();
  const text = !isDir && isTextFile(name, ext);
  const items = [];
  if (!isDir) {
    // .bat/.cmd default-open runs the script; this explicit entry must still
    // show the file instead.
    items.push({ icon: 'eye', text: '打开预览', hint: 'Enter', run: () => openPath(p, isRunnableFile(name) ? { mode: 'preview' } : {}) });
    // Source/split only exist for files that really have a text buffer.
    if (text) {
      items.push({ icon: 'code', text: '以源码方式打开', run: () => openPath(p, { mode: 'source' }) });
      items.push({ icon: 'split', text: '分屏编辑', run: () => openPath(p, { mode: 'split' }) });
    }
    items.push('-');
  } else {
    items.push({ icon: 'folder-open', text: '展开 / 折叠', run: () => window.__peekToggleDir?.(p) });
    items.push('-');
  }
  items.push({ icon: 'star', text: state.bookmarks.some((b) => b.path === p) ? '取消收藏' : '加入收藏', run: () => bookmarkEntry(p, name) });
  items.push({ icon: 'folder', text: '在资源管理器中显示', run: () => revealPath(p) });
  items.push({ icon: 'copy', text: '复制完整路径', hint: 'Ctrl+Shift+C', run: () => copyPath(p) });
  items.push({ icon: 'info', text: '文件信息', run: () => showFileInfo(p) });
  items.push('-');
  items.push({ icon: 'edit', text: '重命名', hint: 'F2', run: () => renameEntry(p) });
  if (!isDir) items.push({ icon: 'files', text: '创建副本', run: () => duplicateEntry(p) });
  items.push({ icon: 'trash', text: '删除', hint: 'Del', danger: true, run: () => deleteEntry(p, { isDir }) });
  return items;
}