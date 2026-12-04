import { el, esc, fmtBytes, clamp } from '../util.js';
import { icon, fileKind } from '../icons.js';
import { toast } from '../ui.js';

const TEXT_EXT = new Set(['txt', 'md', 'json', 'js', 'mjs', 'cjs', 'ts', 'tsx', 'jsx', 'css', 'scss', 'less', 'html', 'htm', 'xml', 'svg', 'yml', 'yaml', 'toml', 'ini', 'cfg', 'conf', 'env', 'py', 'rb', 'go', 'rs', 'java', 'c', 'h', 'cpp', 'hpp', 'cs', 'sh', 'bat', 'ps1', 'sql', 'csv', 'tsv', 'log', 'gitignore', 'editorconfig', 'lock', 'properties', 'gradle', 'vue', 'svelte', 'php', 'lua', 'r', 'pl', 'swift', 'kt', 'dart', 'proto', 'graphql', 'ipynb']);

function parseTar(buf) {
  const out = [];
  const u8 = new Uint8Array(buf);
  const dec = new TextDecoder();
  let off = 0;
  while (off + 512 <= u8.length) {
    const head = u8.subarray(off, off + 512);
    const name = dec.decode(head.subarray(0, 100)).replace(/\0.*$/, '');
    if (!name) break;
    const sizeStr = dec.decode(head.subarray(124, 136)).replace(/\0.*$/, '').trim();
    const size = parseInt(sizeStr, 8) || 0;
    const type = String.fromCharCode(head[156]);
    const prefix = dec.decode(head.subarray(345, 500)).replace(/\0.*$/, '');
    const full = prefix ? `${prefix}/${name}` : name;
    out.push({ name: full, dir: type === '5' || name.endsWith('/'), size, data: type === '0' || type === '\0' ? u8.subarray(off + 512, off + 512 + size) : null });
    off += 512 + Math.ceil(size / 512) * 512;
  }
  return out;
}

export async function renderArchive(ctx) {
  const { container, name, ext } = ctx;
  const toolbar = el('div', { class: 'pane-toolbar' });
  const body = el('div', { class: 'viewer-body' });
  const list = el('div', { class: 'zip-list' });
  body.append(list);
  container.append(el('div', { class: 'viewer' }, toolbar, body));
  list.append(el('div', { class: 'loading-block' }, el('div', { class: 'spinner spinner-lg' }), el('div', { text: '正在解压目录…' })));

  const { unzipSync, gunzipSync, strFromU8 } = await import('../../vendor/fflate/browser.js');
  const buf = await ctx.getBuffer();
  if (ctx.signal.aborted) return { dispose() {} };

  let entries = [];
  let kindLabel = 'ZIP';
  try {
    if (ext === 'gz' || ext === 'tgz') {
      const inner = gunzipSync(new Uint8Array(buf));
      kindLabel = 'GZIP';
      if (ext === 'tgz' || inner.length > 1024 && inner[257] === 0x75) {
        entries = parseTar(inner).map((e) => ({ ...e, compressed: e.size }));
        kindLabel = 'TAR.GZ';
      } else {
        entries = [{ name: name.replace(/\.gz$/, ''), dir: false, size: inner.length, data: inner }];
      }
    } else if (ext === 'tar') {
      entries = parseTar(buf).map((e) => ({ ...e, compressed: e.size }));
      kindLabel = 'TAR';
    } else if (['zip', 'jar', 'war', 'apk', 'ipa', 'ear', 'xlsx', 'docx', 'pptx'].includes(ext)) {
      const files = unzipSync(new Uint8Array(buf));
      kindLabel = ext.toUpperCase();
      entries = Object.entries(files).map(([n, data]) => ({
        name: n,
        dir: n.endsWith('/'),
        size: data.length,
        data,
      }));
    } else {
      throw new Error(`${ext.toUpperCase()} 需要专用解压工具`);
    }
  } catch (err) {
    list.innerHTML = '';
    list.append(el('div', { class: 'info-card' },
      el('div', { class: 'big-ico', html: icon('zip') }),
      el('h3', { text: '无法在应用内解压' }),
      el('p', { text: `${err.message}。RAR / 7z / BZ2 / XZ 等格式请用系统解压工具处理。` }),
      el('div', { class: 'info-actions' },
        el('button', { class: 'btn', text: '在资源管理器中显示', onclick: () => ctx.reveal() }),
      ),
    ));
    toolbar.append(el('span', { class: 'chip', html: `${icon('zip')}<span>${esc(ext.toUpperCase())}</span>` }), el('span', { class: 'tb-label', text: fmtBytes(ctx.meta?.size || 0) }));
    return { dispose() {} };
  }

  entries.sort((a, b) => (a.dir !== b.dir ? (a.dir ? -1 : 1) : a.name.localeCompare(b.name, 'zh-CN', { numeric: true })));
  const maxSize = entries.reduce((m, e) => Math.max(m, e.size || 0), 1);
  const totalUncompressed = entries.reduce((s, e) => s + (e.size || 0), 0);
  const fileCount = entries.filter((e) => !e.dir).length;

  let filter = '';
  const searchInput = el('input', {
    class: 'field', placeholder: '在压缩包内查找…', style: { width: '180px', height: '23px', fontSize: '11.5px' },
    oninput: (e) => { filter = e.target.value.toLowerCase(); paint(); },
  });

  function paint() {
    list.innerHTML = '';
    const shown = filter ? entries.filter((e) => e.name.toLowerCase().includes(filter)) : entries;
    if (!shown.length) {
      list.append(el('div', { class: 'side-empty' }, el('strong', { text: '没有匹配的文件' }), el('span', { text: '换个关键词试试' })));
      return;
    }
    const frag = document.createDocumentFragment();
    for (const e of shown.slice(0, 4000)) {
      const depth = e.name.split('/').filter(Boolean).length - 1;
      const base = e.name.replace(/\/$/, '').split('/').pop() || e.name;
      const k = fileKind(base, base.split('.').pop().toLowerCase(), e.dir);
      const row = el('div', {
        class: `zip-row${e.dir ? ' is-dir' : ''}`,
        style: { paddingLeft: `${16 + depth * 15}px` },
        title: e.name,
      },
        el('span', { class: 'node-ico', style: { color: k.color }, html: icon(e.dir ? 'folder' : k.icon) }),
        el('span', { class: 'zip-name', text: base }),
        e.dir ? null : el('span', { class: 'zip-bar' }, el('i', { style: { width: `${clamp((e.size / maxSize) * 100, 2, 100)}%` } })),
        el('span', { class: 'zip-size', text: e.dir ? '—' : fmtBytes(e.size) }),
      );
      if (!e.dir) row.onclick = () => openEntry(e);
      frag.append(row);
    }
    list.append(frag);
    if (shown.length > 4000) list.append(el('div', { class: 'side-empty', text: `仅显示前 4000 项，共 ${shown.length} 项` }));
  }

  async function openEntry(entry) {
    const base = entry.name.split('/').pop();
    const ext2 = base.split('.').pop().toLowerCase();
    const data = entry.data;
    if (!data) { toast('该条目没有可读取的数据', { kind: 'warn' }); return; }
    if (data.length > 24 * 1024 * 1024) { toast('条目过大', { msg: '超过 24 MB，请先解压到磁盘', kind: 'warn' }); return; }

    if (!TEXT_EXT.has(ext2) && !(data.length < 4096 && !ext2)) {
      toast('该条目不是文本', { msg: '应用内仅支持预览压缩包中的文本条目', kind: 'warn' });
      return;
    }

    let text;
    try { text = strFromU8(data); } catch { text = new TextDecoder('utf-8', { fatal: false }).decode(data); }
    if (text.includes('\u0000')) {
      toast('该条目不是文本', { msg: '应用内仅支持预览压缩包中的文本条目', kind: 'warn' });
      return;
    }
    const host = el('div', { style: { display: 'contents' } });
    const back = el('div', { class: 'hint-bar' },
      el('button', { class: 'btn btn-sm', html: `${icon('arrow-left')}<span>返回目录</span>`, onclick: () => { host.remove(); back.remove(); list.style.display = ''; } }),
      el('span', { text: entry.name }),
      el('span', { class: 'spacer', style: { flex: '1' } }),
      el('span', { text: fmtBytes(entry.size) }),
    );
    list.style.display = 'none';
    body.append(back, host);
    const { renderCode } = await import('./code.js');
    const subCtx = {
      ...ctx,
      container: host,
      text,
      name: base,
      ext: ext2,
      path: null,
      meta: { size: entry.size },
      getText: () => text,
      setText: () => toast('压缩包内条目为只读', { kind: 'warn' }),
      resolve: () => null,
    };
    await renderCode(subCtx);
    return;
  }

  paint();

  toolbar.append(
    el('span', { class: 'chip is-accent', html: `${icon('zip')}<span>${esc(kindLabel)}</span>` }),
    el('span', { class: 'tb-label', html: `${icon('files')}<b>${fileCount.toLocaleString()}</b> 个文件 · 解压后 ${fmtBytes(totalUncompressed)} · 包体 ${fmtBytes(ctx.meta?.size || 0)}` }),
    el('span', { class: 'spacer' }),
    searchInput,
  );

  return {
    outline: entries.filter((e) => !e.dir).slice(0, 200).map((e) => ({ level: 1, text: e.name, kind: 'key' })),
    scrollTop: () => body.scrollTop,
    restoreScroll: (v) => { body.scrollTop = v; },
    dispose() {},
  };
}

/* ============================================================ fallback */
export async function renderUnsupported(ctx) {
  const { container, name, meta, ext } = ctx;
  const k = fileKind(name, ext);
  const card = el('div', { class: 'info-card' },
    el('div', { class: 'big-ico', style: { color: k.color }, html: icon(k.icon) }),
    el('h3', { text: name }),
    el('p', { text: `这是 ${k.label} 文件，本应用不提供此类型的预览。你可以直接在资源管理器中定位该文件。` }),
    el('dl', { class: 'info-grid' },
      el('dt', { text: '路径' }), el('dd', { text: ctx.path || '—' }),
      el('dt', { text: '大小' }), el('dd', { text: fmtBytes(meta?.size || 0) }),
      el('dt', { text: '类型' }), el('dd', { text: `.${ext || '未知'}` }),
      el('dt', { text: '修改时间' }), el('dd', { text: meta?.mtime ? new Date(meta.mtime).toLocaleString('zh-CN') : '—' }),
    ),
    el('div', { class: 'info-actions' },
      el('button', { class: 'btn', html: `${icon('folder')}<span>在资源管理器中显示</span>`, onclick: () => ctx.reveal() }),
    ),
  );
  container.append(el('div', { class: 'viewer-body', style: { display: 'grid', placeItems: 'center' } }, card));
  return { dispose() {} };
}