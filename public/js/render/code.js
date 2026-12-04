import { el, esc, fmtBytes, clamp } from '../util.js';
import { icon } from '../icons.js';
import { highlight, ensureLang, escapeHtml } from '../hl.js';
import { toast } from '../ui.js';
import { fileKind } from '../icons.js';

const CHUNK = 2500;

function logLevel(line) {
  if (/\b(FATAL|ERROR|ERR|SEVERE|Exception|Traceback|失败|错误)\b/i.test(line)) return 'error';
  if (/\b(WARN|WARNING|警告)\b/i.test(line)) return 'warn';
  if (/\b(DEBUG|TRACE|VERBOSE)\b/i.test(line)) return 'debug';
  if (/\b(INFO|NOTICE)\b/i.test(line)) return 'info';
  if (/\b(OK|SUCCESS|DONE|PASS|成功|完成)\b/i.test(line)) return 'ok';
  return '';
}

export async function renderCode(ctx) {
  const { container, text, name, ext, meta } = ctx;
  const kind = fileKind(name, ext);
  const isLog = kind.kind === 'log' || ext === 'log';
  const isDiff = kind.kind === 'diff';
  const lang = ctx.langOverride || kind.hljs || null;

  const lines = (text || '').split('\n');
  const toolbar = el('div', { class: 'pane-toolbar' });
  const body = el('div', { class: 'viewer-body' });
  container.append(el('div', { class: 'viewer' }, toolbar, body));

  let wrap = !!ctx.settings.wordWrap;
  let showNums = true;
  let fontSize = ctx.settings.editorFontSize;
  let rendered = 0;
  let findTerm = '';
  let findHits = [];
  let findIdx = -1;
  const scroller = el('div', { class: 'code-scroll', style: { position: 'absolute', inset: '0' } });
  const table = el('table', { class: 'code-table' });
  const tbody = el('tbody');
  table.append(tbody);
  scroller.append(table);
  body.append(scroller);
  body.style.position = 'relative';

  const applyStyle = () => {
    table.style.fontSize = `${fontSize}px`;
    table.classList.toggle('code-wrap', wrap);
    tbody.querySelectorAll('.code-gutter').forEach((g) => { g.style.display = showNums ? '' : 'none'; });
  };

  let highlighted = null;
  if (!isLog && !isDiff) {
    await ensureLang(lang);
    highlighted = await highlight(text || '', lang);
  }
  if (ctx.signal.aborted) return { dispose() {} };

  let htmlLines;
  if (highlighted) {
    htmlLines = splitHighlighted(highlighted, lines.length);
  } else {
    htmlLines = lines.map((l) => escapeHtml(l));
  }

  function rowHtml(i) {
    const content = htmlLines[i] ?? escapeHtml(lines[i] ?? '');
    if (isLog) {
      const lv = logLevel(lines[i]);
      return `<tr class="code-row log-line lv-${lv}"><td class="code-gutter">${i + 1}</td><td class="code-line log-text">${content || '&nbsp;'}</td></tr>`;
    }
    if (isDiff) {
      const raw = lines[i] || '';
      let cls = '';
      if (raw.startsWith('+++') || raw.startsWith('---') || raw.startsWith('diff ') || raw.startsWith('index ')) cls = 'diff-meta';
      else if (raw.startsWith('@@')) cls = 'diff-hunk';
      else if (raw.startsWith('+')) cls = 'diff-add';
      else if (raw.startsWith('-')) cls = 'diff-del';
      return `<tr class="code-row"><td class="code-gutter">${i + 1}</td><td class="code-line ${cls}">${content || '&nbsp;'}</td></tr>`;
    }
    return `<tr class="code-row"><td class="code-gutter">${i + 1}</td><td class="code-line">${content || '&nbsp;'}</td></tr>`;
  }

  const moreBtn = el('button', { class: 'btn btn-sm', style: { margin: '14px 18px' } });
  function renderChunk() {
    const end = Math.min(rendered + CHUNK, lines.length);
    let html = '';
    for (let i = rendered; i < end; i++) html += rowHtml(i);
    tbody.insertAdjacentHTML('beforeend', html);
    rendered = end;
    if (rendered < lines.length) {
      moreBtn.textContent = `继续加载（剩余 ${(lines.length - rendered).toLocaleString()} 行）`;
      if (!moreBtn.parentElement) scroller.append(moreBtn);
    } else {
      moreBtn.remove();
    }
    applyStyle();
  }
  moreBtn.onclick = () => renderChunk();
  renderChunk();

  /* ------------------------------------------------------------- find */
  // The search input and its previous/next arrows were removed from this
  // read-only preview toolbar: Ctrl+H opens FileMeow's search/replace overlay in
  // the source editor, which is the only place results can be edited. The
  // in-preview find helper is kept for programmatic jumps (quick-open matches).
  function clearMarks() {
    tbody.querySelectorAll('mark.find-hit').forEach((m) => {
      const parent = m.parentNode;
      parent.replaceChild(document.createTextNode(m.textContent), m);
      parent.normalize();
    });
    tbody.querySelectorAll('.code-row.is-highlight').forEach((r) => r.classList.remove('is-highlight'));
    findHits = [];
    findIdx = -1;
  }

  function runFind() {
    clearMarks();
    if (!findTerm) return;
    while (rendered < lines.length) renderChunk();
    const term = findTerm.toLowerCase();
    tbody.querySelectorAll('.code-line').forEach((cell, i) => {
      const raw = lines[i] || '';
      if (!raw.toLowerCase().includes(term)) return;
      const walker = document.createTreeWalker(cell, NodeFilter.SHOW_TEXT);
      const targets = [];
      let n;
      while ((n = walker.nextNode())) {
        if (n.nodeValue.toLowerCase().includes(term)) targets.push(n);
      }
      for (const node of targets) {
        const text = node.nodeValue;
        const lower = text.toLowerCase();
        const frag = document.createDocumentFragment();
        let pos = 0;
        let idx = lower.indexOf(term);
        while (idx >= 0) {
          if (idx > pos) frag.append(document.createTextNode(text.slice(pos, idx)));
          const mark = el('mark', { class: 'find-hit', text: text.slice(idx, idx + term.length) });
          mark.style.background = 'rgba(240,180,41,.34)';
          mark.style.color = 'var(--txt)';
          mark.style.borderRadius = '2px';
          frag.append(mark);
          findHits.push(mark);
          pos = idx + term.length;
          idx = lower.indexOf(term, pos);
        }
        if (pos < text.length) frag.append(document.createTextNode(text.slice(pos)));
        node.parentNode.replaceChild(frag, node);
      }
    });
    if (findHits.length) jumpFind(1, true);
  }

  function jumpFind(dir, first = false) {
    if (!findHits.length) return;
    findIdx = first ? 0 : (findIdx + dir + findHits.length) % findHits.length;
    const hit = findHits[findIdx];
    tbody.querySelectorAll('.code-row.is-highlight').forEach((r) => r.classList.remove('is-highlight'));
    hit.closest('.code-row')?.classList.add('is-highlight');
    hit.scrollIntoView({ block: 'center', behavior: 'smooth' });
  }

  /* ------------------------------------------------------------- toolbar */
  // The read-only code preview keeps only its type chip and highlight language
  // selector. Find (Ctrl+H), edit (source mode), auto-wrap (source toolbar),
  // line numbers (always on) and the encoding/language chips were redundant
  // with the editor toolbar and were removed.
  const langSel = el('select', { class: 'field', style: { height: '23px', fontSize: '11.5px', width: '118px' } });
  const LANGS = ['plaintext', 'markdown', 'javascript', 'typescript', 'json', 'python', 'java', 'c', 'cpp', 'csharp', 'go', 'rust', 'ruby', 'php', 'swift', 'kotlin', 'bash', 'powershell', 'sql', 'yaml', 'toml', 'ini', 'xml', 'css', 'scss', 'less', 'lua', 'r', 'perl', 'haskell', 'elixir', 'dart', 'scala', 'dockerfile', 'makefile', 'graphql', 'protobuf', 'diff', 'latex', 'vim', 'nginx', 'apache', 'properties', 'objectivec', 'matlab', 'julia', 'erlang', 'clojure', 'lisp', 'scheme', 'fortran', 'cobol', 'vbnet', 'fsharp', 'ocaml', 'groovy', 'gradle', 'cmake', 'arduino', 'processing', 'solidity', 'verilog', 'vhdl', 'asm', 'x86asm'];
  langSel.append(el('option', { value: '', text: '自动检测' }));
  LANGS.forEach((l) => langSel.append(el('option', { value: l, text: l, ...(l === lang ? { selected: true } : {}) })));
  langSel.onchange = async () => {
    const chosen = langSel.value || null;
    ctx.langOverride = chosen;
    const html = await highlight(text || '', chosen);
    if (ctx.signal.aborted) return;
    htmlLines = html ? splitHighlighted(html, lines.length) : lines.map((l) => escapeHtml(l));
    tbody.innerHTML = '';
    rendered = 0;
    renderChunk();
    if (findTerm) runFind();
    toast(`已按 ${chosen || '自动检测'} 高亮`, { kind: 'success', timeout: 1600 });
  };

  toolbar.append(
    el('span', { class: 'chip is-accent', html: `${icon(kind.icon)}<span>${esc(kind.label)}</span>` }),
    el('span', { class: 'spacer' }),
    langSel,
  );

  if (meta?.truncated) {
    body.prepend(el('div', { class: 'hint-bar', html: `${icon('alert')}<span>文件过大，仅加载前 ${fmtBytes(12 * 1024 * 1024)} 内容。</span>` }));
  }

  const outline = buildSymbolOutline(lines, lang, kind);

  return {
    outline,
    scrollTop: () => scroller.scrollTop,
    restoreScroll: (v) => { scroller.scrollTop = v; },
    scrollToLine(n) {
      while (rendered < clamp(n, 1, lines.length)) renderChunk();
      const row = tbody.children[clamp(n - 1, 0, rendered - 1)];
      row?.scrollIntoView({ block: 'center' });
      row?.classList.add('is-highlight');
      setTimeout(() => row?.classList.remove('is-highlight'), 1800);
    },
    find: (term) => { findTerm = term; runFind(); },
    dispose() {},
  };
}

/* highlight.js output can span lines inside <span> tags — split safely */
function splitHighlighted(html, expected) {
  const out = [];
  const openStack = [];
  let cur = '';
  const tokens = html.split(/(<[^>]+>)/g);
  for (const tok of tokens) {
    if (!tok) continue;
    if (tok.startsWith('<')) {
      const isClose = tok.startsWith('</');
      const nameMatch = /^<\/?([a-zA-Z0-9]+)/.exec(tok);
      const selfClose = /\/>$/.test(tok) || /^<(br|hr|img|input)/i.test(tok);
      if (isClose) {
        for (let s = openStack.length - 1; s >= 0; s--) {
          if (openStack[s].name === nameMatch?.[1]) { openStack.splice(s, 1); break; }
        }
        cur += tok;
      } else {
        cur += tok;
        if (!selfClose && nameMatch) openStack.push({ name: nameMatch[1], tag: tok });
      }
      continue;
    }
    const parts = tok.split('\n');
    parts.forEach((part, i) => {
      if (i > 0) {
        for (let s = openStack.length - 1; s >= 0; s--) cur += `</${openStack[s].name}>`;
        out.push(cur);
        cur = '';
        for (const entry of openStack) cur += entry.tag;
      }
      cur += part;
    });
  }
  out.push(cur);
  while (out.length < expected) out.push('');
  return out;
}

function buildSymbolOutline(lines, lang, kind) {
  const out = [];
  const push = (i, text, k) => { if (out.length < 400) out.push({ level: 1, text: text.slice(0, 90), line: i + 1, kind: k }); };
  const patterns = [
    [/(?:^|\s)(?:export\s+)?(?:async\s+)?function\s+([A-Za-z_$][\w$]*)/, 'fn'],
    [/(?:^|\s)(?:const|let|var)\s+([A-Za-z_$][\w$]*)\s*=\s*(?:async\s*)?\(/, 'fn'],
    [/^\s*(?:public|private|protected|static|async|\s)*([A-Za-z_$][\w$]*)\s*\([^)]*\)\s*\{/, 'fn'],
    [/^\s*def\s+([A-Za-z_]\w*)/, 'fn'],
    [/^\s*class\s+([A-Za-z_]\w*)/, 'fn'],
    [/^\s*(?:func|fn|fun|sub|proc)\s+([A-Za-z_]\w*)/, 'fn'],
    [/^\s*([A-Za-z_][\w.-]*)\s*:\s*(?:\{|$$)/, 'key'],
  ];
  if (kind.kind === 'markdown') return out;
  lines.forEach((line, i) => {
    if (line.length > 400) return;
    for (const [re, k] of patterns) {
      const m = re.exec(line);
      if (m) { push(i, m[1] || line.trim(), k); break; }
    }
  });
  return out;
}