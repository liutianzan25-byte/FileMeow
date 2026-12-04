import { marked } from '../../vendor/marked.esm.js';
import DOMPurify from '../../vendor/purify.es.mjs';
import { el, esc } from '../util.js';
import { icon } from '../icons.js';
import { highlight, ensureLang, escapeHtml } from '../hl.js';
import { toast } from '../ui.js';

marked.use({ gfm: true, breaks: false, pedantic: false });

const CALLOUTS = {
  NOTE: { cls: 'is-note', icon: 'info', label: '注意' },
  TIP: { cls: 'is-tip', icon: 'sparkle', label: '提示' },
  IMPORTANT: { cls: 'is-info', icon: 'star', label: '重要' },
  WARNING: { cls: 'is-warning', icon: 'alert', label: '警告' },
  CAUTION: { cls: 'is-danger', icon: 'alert', label: '当心' },
};

function slugify(text, used) {
  let base = String(text).trim().toLowerCase()
    .replace(/[\s]+/g, '-')
    .replace(/[^\p{L}\p{N}\-_]/gu, '')
    .slice(0, 60) || 'section';
  let slug = base;
  let i = 2;
  while (used.has(slug)) slug = `${base}-${i++}`;
  used.add(slug);
  return slug;
}

function splitFrontmatter(text) {
  const m = /^---\r?\n([\s\S]*?)\r?\n---\r?\n?/.exec(text);
  if (!m) return { meta: null, body: text };
  return { meta: m[1], body: text.slice(m[0].length) };
}

export async function renderMarkdown(ctx) {
  const { container, text, settings } = ctx;
  const { meta: fm, body } = splitFrontmatter(text || '');

  const toolbar = el('div', { class: 'pane-toolbar' });
  const scroll = el('div', { class: 'viewer-body' });
  const article = el('article', { class: 'md-body' });
  const drawer = el('aside', { class: 'md-toc-drawer', hidden: true });
  scroll.append(article, drawer);
  container.append(el('div', { class: 'viewer' }, toolbar, scroll));

  article.style.setProperty('--md-fs', `${settings.fontSize}px`);
  article.style.maxWidth = `${settings.mdWidth}px`;

  /* ---------------------------------------------------------- render html */
  let raw;
  try {
    raw = marked.parse(body);
  } catch (err) {
    raw = `<pre>${escapeHtml(body)}</pre>`;
    toast('Markdown 解析异常', { msg: err.message, kind: 'warn' });
  }
  const clean = DOMPurify.sanitize(raw, {
    ADD_TAGS: ['input', 'details', 'summary', 'kbd', 'mark', 'abbr', 'figure', 'figcaption'],
    ADD_ATTR: ['target', 'rel', 'align', 'checked', 'disabled', 'type', 'start', 'colspan', 'rowspan', 'id', 'class', 'loading'],
    FORBID_TAGS: ['style', 'script', 'iframe', 'form', 'object', 'embed'],
    ALLOW_DATA_ATTR: true,
  });
  article.innerHTML = clean;

  if (fm) {
    const rows = fm.split(/\r?\n/).filter((l) => l.trim()).map((line) => {
      const idx = line.indexOf(':');
      if (idx < 0) return `<div>${esc(line)}</div>`;
      return `<div><b>${esc(line.slice(0, idx))}</b>: ${esc(line.slice(idx + 1).trim())}</div>`;
    }).join('');
    article.prepend(el('div', { class: 'md-frontmatter', html: rows }));
  }

  /* ---------------------------------------------------------- headings */
  const used = new Set();
  const outline = [];
  article.querySelectorAll('h1,h2,h3,h4,h5,h6').forEach((h) => {
    const level = Number(h.tagName[1]);
    const id = slugify(h.textContent, used);
    h.id = `md-${id}`;
    outline.push({ level, text: h.textContent.trim(), id: h.id, kind: `h${level}` });
  });

  /* ---------------------------------------------------------- code blocks */
  const codeJobs = [];
  article.querySelectorAll('pre > code').forEach((code) => {
    const pre = code.parentElement;
    const cls = [...code.classList].find((c) => c.startsWith('language-'));
    const lang = cls ? cls.slice(9) : '';
    const source = code.textContent;
    const head = el('div', { class: 'code-head' },
      el('span', { class: 'lang', text: lang || 'text' }),
    );
    pre.prepend(head);
    codeJobs.push((async () => {
      const html = await highlight(source, lang);
      if (html && !ctx.signal.aborted) code.innerHTML = html;
    })());
  });

  /* ---------------------------------------------------------- tables */
  article.querySelectorAll('table').forEach((t) => {
    const wrap = el('div', { class: 'md-table-wrap' });
    t.replaceWith(wrap);
    wrap.append(t);
  });

  /* ---------------------------------------------------------- images */
  article.querySelectorAll('img').forEach((img) => {
    const src = img.getAttribute('src') || '';
    if (!/^(https?:|data:|blob:)/i.test(src)) {
      const resolved = ctx.resolve(src);
      if (resolved) img.src = ctx.rawUrl(resolved);
    }
    img.loading = 'lazy';
    img.addEventListener('error', () => {
      img.classList.add('is-broken');
      img.alt = `无法加载图片：${src}`;
    });
    img.addEventListener('click', () => {
      const resolved = /^(https?:|data:)/i.test(src) ? null : ctx.resolve(src);
      if (resolved) ctx.openPath(resolved);
      else window.open(src, '_blank', 'noopener');
    });
  });

  /* ---------------------------------------------------------- links */
  article.querySelectorAll('a[href]').forEach((a) => {
    if (a.classList.contains('md-anchor')) return;
    const href = a.getAttribute('href') || '';
    if (/^(https?:|mailto:)/i.test(href)) {
      a.target = '_blank';
      a.rel = 'noopener noreferrer';
      a.classList.add('is-external');
      return;
    }
    if (href.startsWith('#')) {
      a.addEventListener('click', (e) => {
        e.preventDefault();
        const target = article.querySelector(`[id="md-${CSS.escape(href.slice(1))}"]`) || article.querySelector(href);
        target?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      });
      return;
    }
    a.addEventListener('click', (e) => {
      e.preventDefault();
      const [filePart, hash] = href.split('#');
      const resolved = ctx.resolve(decodeURIComponent(filePart));
      if (resolved) ctx.openPath(resolved, hash ? { hash } : {});
    });
  });

  /* ---------------------------------------------------------- callouts */
  article.querySelectorAll('blockquote').forEach((bq) => {
    const first = bq.querySelector('p');
    if (!first) return;
    const m = /^\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*/i.exec(first.textContent);
    if (!m) return;
    const kind = CALLOUTS[m[1].toUpperCase()];
    first.innerHTML = first.innerHTML.replace(/^\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*(<br\s*\/?>)?\s*/i, '');
    if (!first.textContent.trim() && !first.querySelector('img')) first.remove();
    const box = el('div', { class: `md-callout ${kind.cls}` },
      el('div', { class: 'md-callout-title', html: `${icon(kind.icon)}<span>${esc(kind.label)}</span>` }),
    );
    bq.replaceWith(box);
    while (bq.firstChild) box.append(bq.firstChild);
  });

  /* ---------------------------------------------------------- task lists */
  const boxes = [...article.querySelectorAll('input[type="checkbox"]')];
  const taskLines = [];
  const taskRe = /^(\s*(?:[-*+]|\d+\.)\s+)\[([ xX])\]/gm;
  let tm;
  while ((tm = taskRe.exec(body))) taskLines.push({ index: tm.index, prefixLen: tm[1].length, checked: tm[2] !== ' ' });
  boxes.forEach((box, i) => {
    box.disabled = false;
    const li = box.closest('li');
    li?.classList.add('task-list-item');
    if (box.checked) li?.classList.add('is-done');
    const rec = taskLines[i];
    if (!rec) { box.disabled = true; return; }
    box.addEventListener('change', () => {
      const current = ctx.getText();
      const token = `[${rec.checked ? 'x' : ' '}]`;
      const pos = current.indexOf(token, Math.max(0, rec.index - 6));
      if (pos < 0 || pos > rec.index + 12) {
        toast('无法定位任务项', { msg: '源码可能已被修改，请刷新后重试', kind: 'warn' });
        box.checked = !box.checked;
        return;
      }
      const next = `${current.slice(0, pos)}[${box.checked ? 'x' : ' '}]${current.slice(pos + 3)}`;
      ctx.setText(next, { silent: true });
      li?.classList.toggle('is-done', box.checked);
      rec.checked = box.checked;
      toast(box.checked ? '任务已完成' : '任务已重置', { msg: '改动已写入编辑器，Ctrl+S 保存', kind: 'success', timeout: 2200 });
    });
  });

  /* ---------------------------------------------------------- toolbar */
  let tocOpen = false;
  const tocBtn = el('button', {
    class: 'btn btn-sm', html: `${icon('outline')}<span>目录</span>`,
    onclick: () => {
      tocOpen = !tocOpen;
      drawer.hidden = !tocOpen;
      tocBtn.classList.toggle('is-on', tocOpen);
      article.style.marginRight = tocOpen ? '236px' : '';
    },
  });
  if (!outline.length) tocBtn.disabled = true;

  toolbar.append(tocBtn);

  /* ---------------------------------------------------------- toc drawer */
  if (outline.length) {
    drawer.append(el('div', { class: 'md-toc-title', text: '目录' }));
    const list = el('div', { class: 'md-toc-list' });
    outline.forEach((o) => {
      list.append(el('button', {
        class: `md-toc-item lv-${o.level}`,
        text: o.text,
        title: o.text,
        onclick: () => {
          article.querySelector(`#${CSS.escape(o.id)}`)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
        },
      }));
    });
    drawer.append(list);
  }

  /* ---------------------------------------------------------- scroll spy */
  const spy = () => {
    if (!tocOpen) return;
    const top = scroll.scrollTop + 90;
    let current = null;
    for (const o of outline) {
      const node = article.querySelector(`#${CSS.escape(o.id)}`);
      if (node && node.offsetTop <= top) current = o.id;
    }
    drawer.querySelectorAll('.md-toc-item').forEach((n, i) => n.classList.toggle('is-active', outline[i]?.id === current));
  };
  scroll.addEventListener('scroll', spy, { passive: true });

  await Promise.all(codeJobs);
  if (ctx.signal.aborted) return { dispose() {} };

  if (ctx.pendingHash) {
    const target = article.querySelector(`#md-${CSS.escape(ctx.pendingHash)}`);
    if (target) setTimeout(() => target.scrollIntoView({ block: 'start' }), 60);
  }

  return {
    outline,
    scrollTop: () => scroll.scrollTop,
    restoreScroll: (v) => { scroll.scrollTop = v; },
    dispose() { scroll.removeEventListener('scroll', spy); },
    focusSearch: null,
  };
}