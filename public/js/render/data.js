import { el, esc, fmtBytes, loadScript } from '../util.js';
import { icon } from '../icons.js';
import { toast } from '../ui.js';

/* ============================================================ delimited */
export function parseDelimited(text, delim) {
  const rows = [];
  let row = [];
  let field = '';
  let inQ = false;
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    if (inQ) {
      if (c === '"') {
        if (text[i + 1] === '"') { field += '"'; i++; }
        else inQ = false;
      } else field += c;
    } else if (c === '"' && field === '') inQ = true;
    else if (c === delim) { row.push(field); field = ''; }
    else if (c === '\n') { row.push(field); rows.push(row); row = []; field = ''; }
    else if (c !== '\r') field += c;
  }
  if (field !== '' || row.length) { row.push(field); rows.push(row); }
  return rows;
}

export function detectDelimiter(text) {
  const head = text.split('\n').slice(0, 5).join('\n');
  const counts = [',', '\t', ';', '|'].map((d) => ({ d, n: head.split(d).length - 1 }));
  counts.sort((a, b) => b.n - a.n);
  return counts[0].n > 0 ? counts[0].d : ',';
}

function serializeDelimited(rows, delim) {
  const needsQuote = (v) => v.includes(delim) || v.includes('"') || v.includes('\n') || v.includes('\r');
  return rows.map((r) => r.map((v) => (needsQuote(v) ? `"${v.replace(/"/g, '""')}"` : v)).join(delim)).join('\n');
}

function inferType(values) {
  let num = 0;
  let bool = 0;
  let seen = 0;
  for (const v of values) {
    if (v === '' || v === null || v === undefined) continue;
    seen++;
    if (/^-?\d+(\.\d+)?([eE][-+]?\d+)?$/.test(String(v).trim())) num++;
    else if (/^(true|false|yes|no|是|否)$/i.test(String(v).trim())) bool++;
    if (seen > 200) break;
  }
  if (!seen) return 'empty';
  if (num / seen > 0.85) return 'num';
  if (bool / seen > 0.85) return 'bool';
  return 'text';
}

/* ============================================================ grid */
function buildGrid(ctx, opts) {
  const { container } = ctx;
  let rows = opts.rows;
  let delim = opts.delim || ',';
  let hasHeader = opts.hasHeader !== false;
  let sortCol = -1;
  let sortDir = 1;
  let filter = '';
  let editable = !!opts.editable;
  const PAGE = 800;
  let shown = PAGE;

  const toolbar = el('div', { class: 'pane-toolbar grid-toolbar' });
  const body = el('div', { class: 'viewer-body', style: { position: 'relative' } });
  const wrap = el('div', { class: 'grid-wrap' });
  const table = el('table', { class: 'grid-table' });
  const detail = el('div', { class: 'hint-bar', style: { borderTop: '1px solid var(--line-soft)', borderBottom: '0' } });
  wrap.append(table);
  body.append(wrap);
  const root = el('div', { class: 'viewer' }, toolbar, body, detail);
  container.append(root);
  if (opts.sheetTabs) root.append(opts.sheetTabs);

  const colCount = () => rows.reduce((m, r) => Math.max(m, r.length), 0);
  const headers = () => {
    const n = colCount();
    if (hasHeader && rows.length) return Array.from({ length: n }, (_, i) => rows[0][i] || `列 ${i + 1}`);
    return Array.from({ length: n }, (_, i) => `列 ${i + 1}`);
  };
  const dataRows = () => (hasHeader ? rows.slice(1) : rows);

  let view = [];
  function recompute() {
    const data = dataRows();
    const term = filter.toLowerCase();
    view = term
      ? data.map((r, i) => ({ r, i })).filter(({ r }) => r.some((c) => String(c).toLowerCase().includes(term)))
      : data.map((r, i) => ({ r, i }));
    if (sortCol >= 0) {
      const numeric = colTypes[sortCol] === 'num';
      view.sort((a, b) => {
        const av = a.r[sortCol] ?? '';
        const bv = b.r[sortCol] ?? '';
        const cmp = numeric
          ? (parseFloat(av) || 0) - (parseFloat(bv) || 0)
          : String(av).localeCompare(String(bv), 'zh-CN', { numeric: true });
        return cmp * sortDir;
      });
    }
    shown = PAGE;
  }

  let colTypes = [];
  function computeTypes() {
    const n = colCount();
    const data = dataRows();
    colTypes = Array.from({ length: n }, (_, c) => inferType(data.slice(0, 300).map((r) => r[c])));
  }

  function paint() {
    const hs = headers();
    const n = hs.length;
    const thead = el('thead');
    const hr = el('tr');
    hr.append(el('th', { class: 'row-num', text: '#' }));
    hs.forEach((h, c) => {
      const th = el('th', { title: `${h}（${colTypes[c] || 'text'}）· 点击排序` },
        el('span', { class: 'th-in' },
          el('span', { text: h }),
          el('span', { class: 'col-type', text: colTypes[c] === 'num' ? '123' : colTypes[c] === 'bool' ? 'T/F' : colTypes[c] === 'empty' ? '—' : 'Aa' }),
          sortCol === c ? el('span', { class: 'sort-ind', text: sortDir > 0 ? '▲' : '▼' }) : null,
        ),
      );
      th.onclick = () => {
        if (sortCol === c) sortDir = -sortDir;
        else { sortCol = c; sortDir = 1; }
        recompute();
        paint();
      };
      hr.append(th);
    });
    thead.append(hr);

    const tbody = el('tbody');
    const slice = view.slice(0, shown);
    const frag = document.createDocumentFragment();
    const term = filter.toLowerCase();
    for (const { r, i } of slice) {
      const tr = el('tr');
      tr.append(el('td', { class: 'row-num', text: String(i + 1) }));
      for (let c = 0; c < n; c++) {
        const raw = r[c] ?? '';
        const type = colTypes[c];
        const cls = raw === '' ? 'is-empty' : type === 'num' ? 'is-num' : type === 'bool' ? 'is-bool' : '';
        const td = el('td', { class: `${cls}${editable ? ' is-editable' : ''}`, title: String(raw) });
        if (raw === '') td.textContent = '—';
        else if (term && String(raw).toLowerCase().includes(term)) {
          const s = String(raw);
          const at = s.toLowerCase().indexOf(term);
          td.innerHTML = `${esc(s.slice(0, at))}<mark>${esc(s.slice(at, at + term.length))}</mark>${esc(s.slice(at + term.length))}`;
        } else td.textContent = String(raw);
        td.onclick = () => {
          detail.innerHTML = `${icon('tag')}<span><b style="color:var(--txt-2)">${esc(hs[c] || `列 ${c + 1}`)}</b> · 第 ${i + 1} 行 · ${esc(String(raw).slice(0, 600))}${String(raw).length > 600 ? '…' : ''}</span>`;
        };
        if (editable) {
          td.ondblclick = () => {
            if (td.classList.contains('is-editing')) return;
            td.classList.add('is-editing');
            td.textContent = '';
            const input = el('input', { value: String(raw) });
            td.append(input);
            input.focus();
            input.select();
            const commit = (save) => {
              const val = input.value;
              td.classList.remove('is-editing');
              if (save && val !== String(raw)) {
                const target = rows[hasHeader ? i + 1 : i];
                while (target.length <= c) target.push('');
                target[c] = val;
                opts.onEdit?.(rows);
                toast('单元格已更新', { msg: '改动已写入编辑器，Ctrl+S 保存', kind: 'success', timeout: 2000 });
              }
              computeTypes();
              recompute();
              paint();
            };
            input.onblur = () => commit(true);
            input.onkeydown = (e) => {
              if (e.key === 'Enter') { e.preventDefault(); input.onblur = null; commit(true); }
              if (e.key === 'Escape') { e.preventDefault(); input.onblur = null; commit(false); }
              e.stopPropagation();
            };
          };
        }
        tr.append(td);
      }
      frag.append(tr);
    }
    tbody.append(frag);
    table.replaceChildren(thead, tbody);

    if (view.length > shown) {
      const more = el('button', {
        class: 'btn btn-sm', style: { margin: '12px 16px' },
        text: `继续加载（剩余 ${(view.length - shown).toLocaleString()} 行）`,
        onclick: () => { shown += PAGE * 2; paint(); },
      });
      wrap.append(more);
    }
    countLabel.innerHTML = `<b>${view.length.toLocaleString()}</b> / ${dataRows().length.toLocaleString()} 行 · ${n} 列`;
  }

  const countLabel = el('span', { class: 'tb-label' });
  const searchInput = el('input', {
    class: 'field', placeholder: '筛选表格…', style: { width: '160px', height: '23px', fontSize: '11.5px' },
    oninput: (e) => { filter = e.target.value; recompute(); paint(); },
  });
  const headerBtn = el('button', {
    class: `btn btn-sm${hasHeader ? ' is-on' : ''}`, html: `${icon('table')}<span>首行为表头</span>`,
    onclick: () => { hasHeader = !hasHeader; headerBtn.classList.toggle('is-on', hasHeader); computeTypes(); recompute(); paint(); },
  });
  const editBtn = el('button', {
    class: `btn btn-sm${editable ? ' is-on' : ''}`, html: `${icon('edit')}<span>编辑单元格</span>`,
    onclick: () => {
      editable = !editable;
      editBtn.classList.toggle('is-on', editable);
      paint();
      toast(editable ? '双击单元格即可编辑' : '已退出编辑模式', { timeout: 1800 });
    },
  });
  const resetBtn = el('button', {
    class: 'btn btn-sm', html: `${icon('undo')}<span>重置排序</span>`,
    onclick: () => { sortCol = -1; sortDir = 1; filter = ''; searchInput.value = ''; recompute(); paint(); },
  });

  // Element.append() stringifies null/false (unlike util.el's kid handling),
  // so optional toolbar controls must be filtered out before appending.
  toolbar.append(...[
    el('span', { class: 'chip is-accent', html: `${icon('table')}<span>${esc(opts.label || '表格')}</span>` }),
    countLabel,
    el('span', { class: 'spacer' }),
    searchInput,
    opts.delimControl || null,
    headerBtn,
    opts.editable === false ? null : editBtn,
    resetBtn,
  ].filter(Boolean));

  detail.innerHTML = `${icon('info')}<span>点击单元格查看完整内容${opts.editable === false ? '' : '，双击可直接编辑'}</span>`;
  computeTypes();
  recompute();
  paint();

  return {
    outline: headers().slice(0, 200).map((h, i) => ({ level: 1, text: h, kind: 'key', col: i })),
    refresh(newRows) { rows = newRows; computeTypes(); recompute(); paint(); },
    dispose() {},
  };
}

/* ============================================================ csv / tsv */
export async function renderCsv(ctx) {
  const text = ctx.text || '';
  let delim = ctx.ext === 'tsv' ? '\t' : detectDelimiter(text);
  let rows = parseDelimited(text, delim);

  const delimSel = el('select', { class: 'field', style: { height: '23px', fontSize: '11.5px', width: '92px' } },
    el('option', { value: ',', text: '逗号 ,' }),
    el('option', { value: '\t', text: '制表符 ⇥' }),
    el('option', { value: ';', text: '分号 ;' }),
    el('option', { value: '|', text: '竖线 |' }),
  );
  delimSel.value = delim;

  const grid = buildGrid(ctx, {
    rows,
    delim,
    label: ctx.ext === 'tsv' ? 'TSV 表格' : 'CSV 表格',
    delimControl: delimSel,
    onEdit: (newRows) => {
      rows = newRows;
      ctx.setText(serializeDelimited(newRows, delim), { silent: true });
    },
  });

  delimSel.onchange = () => {
    delim = delimSel.value;
    rows = parseDelimited(ctx.getText(), delim);
    grid.refresh(rows);
    toast(`已按 ${delim === '\t' ? '制表符' : delim} 重新解析`, { kind: 'success', timeout: 1600 });
  };

  return grid;
}

/* ============================================================ xlsx */
export async function renderSheet(ctx) {
  const { container } = ctx;
  container.append(el('div', { class: 'loading-block' }, el('div', { class: 'spinner spinner-lg' }), el('div', { text: '正在解析电子表格…' })));
  await loadScript('vendor/xlsx.full.min.js');
  const XLSX = window.XLSX;
  const buf = await ctx.getBuffer();
  if (ctx.signal.aborted) return { dispose() {} };
  const wb = XLSX.read(buf, { type: 'array', cellDates: true, cellNF: true, cellText: true });
  container.innerHTML = '';

  const names = wb.SheetNames;
  let active = 0;
  const tabBar = el('div', { class: 'sheet-tabs' });
  let grid = null;
  let host = el('div', { style: { display: 'contents' } });
  container.append(host);

  const sheetRows = (idx) => {
    const ws = wb.Sheets[names[idx]];
    const raw = XLSX.utils.sheet_to_json(ws, { header: 1, defval: '', raw: false, blankrows: false });
    return raw.map((r) => r.map((c) => (c === null || c === undefined ? '' : String(c))));
  };

  function mount(idx) {
    active = idx;
    host.innerHTML = '';
    const rows = sheetRows(idx);
    grid = buildGrid({ ...ctx, container: host }, {
      rows,
      label: names[idx],
      editable: false,
      sheetTabs: tabBar,
    });
    tabBar.querySelectorAll('.sheet-tab').forEach((b, i) => b.classList.toggle('is-active', i === idx));
  }

  names.forEach((n, i) => {
    tabBar.append(el('button', { class: 'sheet-tab', text: n, onclick: () => mount(i) }));
  });
  mount(0);

  return {
    outline: names.map((n) => ({ level: 1, text: n, kind: 'key' })),
    dispose() { grid?.dispose?.(); },
  };
}

/* ============================================================ json */
export async function renderJson(ctx) {
  const { container, text } = ctx;
  let data;
  let parseError = null;
  try {
    data = JSON.parse(text);
  } catch (err) {
    parseError = err.message;
    try {
      const relaxed = text.replace(/\/\/[^\n\r]*/g, '').replace(/\/\*[\s\S]*?\*\//g, '').replace(/,(\s*[}\]])/g, '$1');
      data = JSON.parse(relaxed);
      parseError = null;
      toast('已按宽松模式解析', { msg: '文件包含注释或尾随逗号', kind: 'warn', timeout: 3000 });
    } catch { data = null; }
  }

  if (parseError || data === null || data === undefined) {
    const { renderCode } = await import('./code.js');
    const box = el('div', { style: { display: 'contents' } });
    container.append(box);
    const errBar = el('div', { class: 'json-error', html: `${icon('alert')} JSON 解析失败：${esc(parseError || '空文件')}` });
    const res = await renderCode({ ...ctx, container: box, langOverride: 'json' });
    box.prepend(errBar);
    return res;
  }

  const toolbar = el('div', { class: 'pane-toolbar' });
  const body = el('div', { class: 'viewer-body' });
  const tree = el('div', { class: 'json-view' });
  body.append(tree);
  container.append(el('div', { class: 'viewer' }, toolbar, body));

  let nodeCount = 0;
  const MAX_NODES = 40000;

  const typeOf = (v) => (v === null ? 'null' : Array.isArray(v) ? 'array' : typeof v);

  function valueSpan(v) {
    const t = typeOf(v);
    if (t === 'string') return el('span', { class: 'jn-str', text: `"${v}"` });
    if (t === 'number') return el('span', { class: 'jn-num', text: String(v) });
    if (t === 'boolean') return el('span', { class: 'jn-bool', text: String(v) });
    if (t === 'null') return el('span', { class: 'jn-null', text: 'null' });
    return el('span', { class: 'jn-brace', text: t === 'array' ? '[…]' : '{…}' });
  }

  function buildNode(key, value, depth, isIndex) {
    nodeCount++;
    const t = typeOf(value);
    const isContainer = t === 'array' || t === 'object';
    const node = el('div', { class: `jn${depth === 0 ? ' jn-root' : ''}` });
    const row = el('div', { class: 'jn-row' });
    const entries = isContainer ? (t === 'array' ? value.map((v, i) => [i, v]) : Object.entries(value)) : [];

    if (isContainer) {
      const toggle = el('span', { class: 'jn-toggle', html: icon('chevron-down') });
      node.append(toggle);
      // NB: use el() (not append) for conditional children — Element.append()
      // stringifies null into the literal text "null".
      row.append(...[
        key !== null ? el('span', { class: isIndex ? 'jn-idx' : 'jn-key', text: isIndex ? String(key) : `"${key}"` }) : null,
        key !== null ? el('span', { class: 'jn-colon', text: ':' }) : null,
        el('span', { class: 'jn-brace', text: t === 'array' ? '[' : '{' }),
        el('span', { class: 'jn-ellipsis', text: `… ${entries.length} 项` }),
        el('span', { class: 'jn-count', text: `${entries.length} ${t === 'array' ? '项' : '键'}` }),
      ].filter(Boolean));
      const children = el('div', { class: 'jn-children' });
      let built = false;
      const buildChildren = () => {
        if (built) return;
        built = true;
        if (nodeCount > MAX_NODES) {
          children.append(el('div', { class: 'jn-null', text: '… 节点过多，已停止展开（请用源码模式查看）' }));
          return;
        }
        for (const [k, v] of entries) children.append(buildNode(k, v, depth + 1, t === 'array'));
        children.append(el('div', { class: 'jn-brace', text: t === 'array' ? ']' : '}' }));
      };
      toggle.onclick = (e) => {
        e.stopPropagation();
        const collapsed = node.classList.toggle('is-collapsed');
        if (!collapsed) buildChildren();
      };
      row.querySelector('.jn-ellipsis').onclick = () => { node.classList.remove('is-collapsed'); buildChildren(); };
      node.append(row, children);
      if (depth >= 2) node.classList.add('is-collapsed');
      else buildChildren();
    } else {
      row.append(...[
        el('span', { style: { width: '13px', flex: '0 0 auto' } }),
        key !== null ? el('span', { class: isIndex ? 'jn-idx' : 'jn-key', text: isIndex ? String(key) : `"${key}"` }) : null,
        key !== null ? el('span', { class: 'jn-colon', text: ':' }) : null,
        valueSpan(value),
      ].filter(Boolean));
      node.append(row);
    }
    return node;
  }

  tree.append(buildNode(null, data, 0, false));

  const setAll = (collapsed) => {
    tree.querySelectorAll('.jn').forEach((n) => {
      if (!n.querySelector(':scope > .jn-children')) return;
      n.classList.toggle('is-collapsed', collapsed);
      if (!collapsed) n.querySelector(':scope > .jn-toggle')?.click();
    });
    if (!collapsed) {
      tree.querySelectorAll('.jn.is-collapsed > .jn-toggle').forEach((t) => t.click());
    }
  };

  const searchInput = el('input', {
    class: 'field', placeholder: '搜索键或值…', style: { width: '170px', height: '23px', fontSize: '11.5px' },
  });
  const searchCount = el('span', { style: { minWidth: '48px' } });
  const doSearch = () => {
    const term = searchInput.value.trim().toLowerCase();
    tree.querySelectorAll('.jn-row').forEach((r) => { r.style.background = ''; });
    if (!term) { searchCount.textContent = ''; return; }
    let hits = 0;
    const walk = (value, path) => {
      const t = typeOf(value);
      if (t === 'object' || t === 'array') {
        const entries = t === 'array' ? value.map((v, i) => [i, v]) : Object.entries(value);
        for (const [k, v] of entries) {
          if (String(k).toLowerCase().includes(term)) hits++;
          walk(v, `${path}.${k}`);
        }
      } else if (String(value).toLowerCase().includes(term)) hits++;
    };
    walk(data, '$');
    tree.querySelectorAll('.jn-key, .jn-idx, .jn-str, .jn-num, .jn-bool').forEach((n) => {
      if (!n.textContent.toLowerCase().includes(term)) return;
      const row = n.closest('.jn-row');
      row.style.background = 'rgba(240,180,41,.16)';
      let p = row.parentElement;
      while (p && p !== tree) {
        if (p.classList?.contains('jn')) {
          p.classList.remove('is-collapsed');
          p.querySelector(':scope > .jn-toggle')?.click();
        }
        p = p.parentElement;
      }
    });
    searchCount.textContent = `${hits} 处`;
  };
  searchInput.oninput = doSearch;
  searchInput.onkeydown = (e) => { if (e.key === 'Enter') doSearch(); e.stopPropagation(); };

  let indent = 2;
  const indentSel = el('select', { class: 'field', style: { height: '23px', fontSize: '11.5px', width: '84px' } },
    el('option', { value: '2', text: '缩进 2' }),
    el('option', { value: '4', text: '缩进 4' }),
    el('option', { value: '0', text: '压缩' }),
  );
  indentSel.onchange = () => { indent = Number(indentSel.value); };

  const stats = el('span', { class: 'tb-label' });
  const countAll = (v) => {
    const t = typeOf(v);
    if (t === 'array') return 1 + v.reduce((s, x) => s + countAll(x), 0);
    if (t === 'object') return 1 + Object.values(v).reduce((s, x) => s + countAll(x), 0);
    return 1;
  };
  const total = countAll(data);
  stats.innerHTML = `${icon('json')}<b>${total.toLocaleString()}</b> 个节点 · ${fmtBytes((text || '').length)} · 顶层 ${typeOf(data) === 'array' ? data.length + ' 项' : Object.keys(data).length + ' 键'}`;

  toolbar.append(
    el('span', { class: 'chip is-accent', html: `${icon('json')}<span>JSON</span>` }),
    stats,
    el('span', { class: 'spacer' }),
    searchInput, searchCount,
    el('button', { class: 'btn btn-sm', html: `${icon('chevron-down')}<span>展开</span>`, onclick: () => setAll(false) }),
    el('button', { class: 'btn btn-sm', html: `${icon('chevron-right')}<span>折叠</span>`, onclick: () => setAll(true) }),
    indentSel,
    el('button', {
      class: 'btn btn-sm', html: `${icon('edit')}<span>格式化源码</span>`,
      onclick: () => {
        const out = indent === 0 ? JSON.stringify(data) : JSON.stringify(data, null, indent);
        ctx.setText(out);
        toast('已格式化并写入编辑器', { msg: 'Ctrl+S 保存', kind: 'success' });
      },
    }),
  );

  const topKeys = typeOf(data) === 'object' ? Object.keys(data) : data.map((_, i) => `[${i}]`);
  return {
    outline: topKeys.slice(0, 300).map((k) => ({ level: 1, text: k, kind: 'key' })),
    scrollTop: () => body.scrollTop,
    restoreScroll: (v) => { body.scrollTop = v; },
    dispose() {},
  };
}
