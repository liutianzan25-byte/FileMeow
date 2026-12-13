import { el, esc, fmtBytes, loadScript, clamp } from '../util.js';
import { icon } from '../icons.js';
import { pickPagesToRelease } from './budget.js';

// A live PDF page is a canvas at device-pixel resolution plus a text layer, so
// it costs 5-10 MB.  The preview keeps the pages around the reader live and
// drops the rest: scrolling a 100-page document end to end must not grow the
// renderer by hundreds of megabytes.
const PDF_LIVE_PAGES = 6;

/* ============================================================ pdf */
export async function renderPdf(ctx) {
  const { container } = ctx;
  const toolbar = el('div', { class: 'pane-toolbar' });
  const body = el('div', { class: 'viewer-body' });
  const stage = el('div', { class: 'pdf-stage' });
  body.append(stage);
  container.append(el('div', { class: 'viewer' }, toolbar, body));
  stage.append(el('div', { class: 'loading-block' }, el('div', { class: 'spinner spinner-lg' }), el('div', { text: '正在解析 PDF…' })));

  const pdfjs = await import('../../vendor/pdfjs/pdf.min.mjs');
  pdfjs.GlobalWorkerOptions.workerSrc = new URL('../../vendor/pdfjs/pdf.worker.min.mjs', import.meta.url).href;

  const buf = await ctx.getBuffer();
  if (ctx.signal.aborted) return { dispose() {} };
  const doc = await pdfjs.getDocument({ data: buf, isEvalSupported: false }).promise;
  if (ctx.signal.aborted) { doc.destroy(); return { dispose() {} }; }

  stage.innerHTML = '';
  const total = doc.numPages;
  let scale = 1.2;
  let fitMode = 'width';
  const pages = [];
  // Page numbers that currently own a canvas, oldest first.
  const liveOrder = [];
  const live = new Set();
  const pendingPages = new Set();

  const pageLabel = el('span', { class: 'tb-label' });
  const pageInput = el('input', {
    class: 'field', type: 'number', min: '1', max: String(total), value: '1',
    style: { width: '58px', height: '23px', fontSize: '11.5px' },
    onchange: (e) => goTo(clamp(Number(e.target.value) || 1, 1, total)),
  });

  /** Drop one page's canvas and text layer, keeping its size so the scroll
   *  position does not jump.  The page re-renders when it scrolls back in. */
  function releasePage(i) {
    if (!live.has(i) || pendingPages.has(i)) return;
    live.delete(i);
    const at = liveOrder.indexOf(i);
    if (at >= 0) liveOrder.splice(at, 1);
    const holder = pages[i - 1];
    if (!holder) return;
    const canvas = holder.querySelector('canvas');
    if (canvas) { canvas.width = 0; canvas.height = 0; } // free the backing store now
    holder.innerHTML = '';
    holder.classList.add('is-loading');
    holder.append(el('div', { class: 'spinner' }));
  }

  /** Keep only the pages around `anchor` live. A page that is still on screen is
   *  never dropped, even when that leaves the budget slightly over. */
  function trimPages(anchor) {
    const view = body.getBoundingClientRect();
    const doomed = pickPagesToRelease(liveOrder, anchor, PDF_LIVE_PAGES, 1).filter((i) => {
      const holder = pages[i - 1];
      if (!holder) return true;
      const r = holder.getBoundingClientRect();
      return r.bottom < view.top || r.top > view.bottom;
    });
    for (const p of doomed) releasePage(p);
  }

  async function renderPage(i) {
    if (!pages[i - 1] || live.has(i) || pendingPages.has(i) || ctx.signal.aborted) return;
    pendingPages.add(i);
    const holder = pages[i - 1];
    try {
      const page = await doc.getPage(i);
      const base = page.getViewport({ scale: 1 });
      const avail = body.clientWidth - 56;
      const s = fitMode === 'width' ? clamp(avail / base.width, 0.2, 6) : scale;
      const viewport = page.getViewport({ scale: s });
      const dpr = Math.min(window.devicePixelRatio || 1, 2);
      const canvas = el('canvas', { width: Math.floor(viewport.width * dpr), height: Math.floor(viewport.height * dpr) });
      canvas.style.width = `${Math.floor(viewport.width)}px`;
      canvas.style.height = `${Math.floor(viewport.height)}px`;
      holder.classList.remove('is-loading');
      holder.innerHTML = '';
      holder.style.width = canvas.style.width;
      holder.style.height = canvas.style.height;
      holder.append(canvas);
      const cctx = canvas.getContext('2d', { alpha: false });
      await page.render({
        canvasContext: cctx,
        viewport,
        transform: dpr !== 1 ? [dpr, 0, 0, dpr, 0, 0] : null,
      }).promise;

      try {
        const tl = el('div', { class: 'pdf-textlayer' });
        tl.style.setProperty('--scale-factor', String(s));
        tl.style.width = canvas.style.width;
        tl.style.height = canvas.style.height;
        holder.append(tl);
        const textContent = await page.getTextContent();
        await pdfjs.renderTextLayer({ textContentSource: textContent, container: tl, viewport }).promise;
        tl.style.pointerEvents = 'auto';
        tl.style.opacity = '1';
        tl.querySelectorAll('span').forEach((sp) => { sp.style.color = 'transparent'; });
      } catch { /* text layer is a bonus, never fatal */ }

      holder.append(el('span', { class: 'pdf-page-num', text: `${i} / ${total}` }));
      holder.dataset.w = String(base.width);
      holder.dataset.h = String(base.height);
      page.cleanup();
      live.add(i);
      liveOrder.push(i);
      trimPages(i);
    } catch (err) {
      holder.classList.remove('is-loading');
      holder.innerHTML = `<div style="padding:30px;color:var(--red);font-size:12px">第 ${i} 页渲染失败：${esc(err.message)}</div>`;
    } finally {
      pendingPages.delete(i);
    }
  }

  for (let i = 1; i <= total; i++) {
    const holder = el('div', { class: 'pdf-page is-loading', style: { width: '620px', height: '860px' } },
      el('div', { class: 'spinner' }),
    );
    pages.push(holder);
    stage.append(holder);
  }

  const io = new IntersectionObserver((entries) => {
    for (const en of entries) {
      if (!en.isIntersecting) continue;
      const idx = pages.indexOf(en.target) + 1;
      renderPage(idx);
      pageInput.value = String(idx);
      pageLabel.innerHTML = `${icon('pdf')}<b>${idx}</b> / ${total} 页`;
    }
  }, { root: body, rootMargin: '600px 0px' });
  pages.forEach((p) => io.observe(p));
  renderPage(1);
  pageLabel.innerHTML = `${icon('pdf')}<b>1</b> / ${total} 页`;

  function goTo(n) {
    renderPage(n);
    pages[n - 1]?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    pageInput.value = String(n);
  }

  async function rescaleAll() {
    for (const idx of liveOrder.slice()) releasePage(idx);
    for (let i = 1; i <= total; i++) {
      const holder = pages[i - 1];
      const w = Number(holder.dataset.w || 620);
      const avail = body.clientWidth - 56;
      const s = fitMode === 'width' ? clamp(avail / w, 0.2, 6) : scale;
      holder.style.width = `${Math.floor(w * s)}px`;
      holder.style.height = `${Math.floor(Number(holder.dataset.h || 860) * s)}px`;
      holder.classList.add('is-loading');
      holder.innerHTML = '<div class="spinner"></div>';
    }
    const visible = pages.findIndex((p) => {
      const r = p.getBoundingClientRect();
      const br = body.getBoundingClientRect();
      return r.bottom > br.top && r.top < br.bottom;
    });
    const start = visible >= 0 ? visible + 1 : 1;
    for (let i = start; i <= Math.min(start + 2, total); i++) await renderPage(i);
  }

  const zoomRange = el('input', {
    class: 'range', type: 'range', min: '30', max: '400', value: '120', style: { width: '96px' },
    oninput: (e) => { scale = Number(e.target.value) / 100; fitMode = 'free'; zoomLabel.textContent = `${e.target.value}%`; fitBtn.classList.remove('is-on'); rescaleAll(); },
  });
  const zoomLabel = el('span', { text: '120%', style: { minWidth: '40px' } });
  const fitBtn = el('button', {
    class: 'btn btn-sm is-on', html: `${icon('fit')}<span>适应宽度</span>`,
    onclick: () => { fitMode = 'width'; fitBtn.classList.add('is-on'); rescaleAll(); },
  });

  toolbar.append(
    el('span', { class: 'chip is-accent', html: `${icon('pdf')}<span>PDF</span>` }),
    el('button', { class: 'icon-btn', html: icon('arrow-up'), title: '上一页', onclick: () => goTo(clamp(Number(pageInput.value) - 1, 1, total)) }),
    pageInput, pageLabel,
    el('button', { class: 'icon-btn', html: icon('arrow-down'), title: '下一页', onclick: () => goTo(clamp(Number(pageInput.value) + 1, 1, total)) }),
    el('span', { class: 'spacer' }),
    el('button', { class: 'icon-btn', html: icon('zoom-out'), title: '缩小', onclick: () => { scale = clamp(scale / 1.2, 0.3, 4); fitMode = 'free'; fitBtn.classList.remove('is-on'); zoomRange.value = String(Math.round(scale * 100)); zoomLabel.textContent = `${Math.round(scale * 100)}%`; rescaleAll(); } }),
    zoomRange, zoomLabel,
    el('button', { class: 'icon-btn', html: icon('zoom-in'), title: '放大', onclick: () => { scale = clamp(scale * 1.2, 0.3, 4); fitMode = 'free'; fitBtn.classList.remove('is-on'); zoomRange.value = String(Math.round(scale * 100)); zoomLabel.textContent = `${Math.round(scale * 100)}%`; rescaleAll(); } }),
    fitBtn,
  );

  let resizeTimer = null;
  const ro = new ResizeObserver(() => {
    if (fitMode !== 'width') return;
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(rescaleAll, 220);
  });
  ro.observe(body);

  return {
    outline: Array.from({ length: Math.min(total, 200) }, (_, i) => ({ level: 1, text: `第 ${i + 1} 页`, kind: 'key', page: i + 1 })),
    goTo,
    dispose() {
      io.disconnect();
      ro.disconnect();
      clearTimeout(resizeTimer);
      // Release the canvases explicitly: removing the pane drops the DOM but a
      // canvas keeps its backing store until the GC runs, which on a long
      // document means a few hundred MB lingering after the tab is closed.
      for (const holder of pages) {
        const canvas = holder.querySelector('canvas');
        if (canvas) { canvas.width = 0; canvas.height = 0; }
      }
      liveOrder.length = 0;
      live.clear();
      pendingPages.clear();
      doc.destroy();
    },
  };
}

/* ============================================================ docx */
export async function renderDocx(ctx) {
  const { container } = ctx;
  const toolbar = el('div', { class: 'pane-toolbar' });
  const body = el('div', { class: 'viewer-body' });
  container.append(el('div', { class: 'viewer' }, toolbar, body));
  body.append(el('div', { class: 'loading-block' }, el('div', { class: 'spinner spinner-lg' }), el('div', { text: '正在解析 Word 文档…' })));

  await loadScript('vendor/mammoth.browser.min.js');
  const buf = await ctx.getBuffer();
  if (ctx.signal.aborted) return { dispose() {} };
  const result = await window.mammoth.convertToHtml(
    { arrayBuffer: buf },
    {
      styleMap: [
        "p[style-name='Title'] => h1:fresh",
        "p[style-name='Subtitle'] => h2:fresh",
        "p[style-name='Heading 1'] => h1:fresh",
        "p[style-name='Heading 2'] => h2:fresh",
        "p[style-name='Heading 3'] => h3:fresh",
        "p[style-name='Heading 4'] => h4:fresh",
        "p[style-name='标题 1'] => h1:fresh",
        "p[style-name='标题 2'] => h2:fresh",
        "p[style-name='标题 3'] => h3:fresh",
        "r[style-name='Strong'] => strong",
        "r[style-name='Emphasis'] => em",
      ],
    },
  );
  if (ctx.signal.aborted) return { dispose() {} };

  const DOMPurify = (await import('../../vendor/purify.es.mjs')).default;
  const clean = DOMPurify.sanitize(result.value, { ADD_ATTR: ['target', 'rel'], FORBID_TAGS: ['script', 'style', 'iframe'] });
  body.innerHTML = '';
  const article = el('div', { class: 'docx-body', html: clean || '<p style="color:var(--txt-3)">文档为空。</p>' });
  body.append(article);

  const outline = [];
  article.querySelectorAll('h1,h2,h3,h4').forEach((h, i) => {
    h.id = `docx-h-${i}`;
    outline.push({ level: Number(h.tagName[1]), text: h.textContent.trim(), id: h.id, kind: `h${Number(h.tagName[1])}` });
  });
  article.querySelectorAll('a[href]').forEach((a) => { a.target = '_blank'; a.rel = 'noopener noreferrer'; });
  article.querySelectorAll('img').forEach((img) => { img.loading = 'lazy'; });
  ctx.reportStats?.({ words: (article.textContent || '').replace(/\s/g, '').length });

  toolbar.append(
    el('span', { class: 'chip is-accent', html: `${icon('doc')}<span>Word</span>` }),
    el('span', { class: 'tb-label', html: `${icon('layers')}<b>${outline.length}</b> 个标题 · ${fmtBytes(ctx.meta?.size || 0)}` }),
  );

  if (result.messages?.length) {
    const warns = result.messages.filter((m) => m.type === 'warning').slice(0, 3);
    if (warns.length) {
      body.prepend(el('div', { class: 'hint-bar', html: `${icon('alert')}<span>解析提示：${esc(warns.map((w) => w.message).join('；'))}</span>` }));
    }
  }

  return {
    outline,
    scrollTop: () => body.scrollTop,
    restoreScroll: (v) => { body.scrollTop = v; },
    dispose() {},
  };
}

/* ============================================================ pptx */
export async function renderPptx(ctx) {
  const { container } = ctx;
  const toolbar = el('div', { class: 'pane-toolbar' });
  const body = el('div', { class: 'viewer-body' });
  const slides = el('div', { class: 'slides' });
  body.append(slides);
  container.append(el('div', { class: 'viewer' }, toolbar, body));
  slides.append(el('div', { class: 'loading-block' }, el('div', { class: 'spinner spinner-lg' }), el('div', { text: '正在解析演示文稿…' })));

  const { unzipSync, strFromU8 } = await import('../../vendor/fflate/browser.js');
  const buf = await ctx.getBuffer();
  if (ctx.signal.aborted) return { dispose() {} };
  let files;
  try {
    files = unzipSync(new Uint8Array(buf));
  } catch (err) {
    slides.innerHTML = '';
    slides.append(el('div', { class: 'info-card' },
      el('div', { class: 'big-ico', html: icon('alert') }),
      el('h3', { text: '无法解析这个演示文稿' }),
      el('p', { text: `${err.message}。旧版 .ppt 二进制格式不受支持，请另存为 .pptx 后重试。` }),
    ));
    return { dispose() {} };
  }

  const parser = new DOMParser();
  const slideNames = Object.keys(files)
    .filter((n) => /^ppt\/slides\/slide\d+\.xml$/.test(n))
    .sort((a, b) => Number(a.match(/\d+/)[0]) - Number(b.match(/\d+/)[0]));

  slides.innerHTML = '';
  const outline = [];
  const MIME_BY_EXT = { png: 'image/png', jpg: 'image/jpeg', jpeg: 'image/jpeg', gif: 'image/gif', bmp: 'image/bmp', webp: 'image/webp', svg: 'image/svg+xml', emf: 'image/emf', wmf: 'image/wmf' };

  function relsFor(slideName) {
    const idx = slideName.match(/slide(\d+)\.xml$/)[1];
    const relPath = `ppt/slides/_rels/slide${idx}.xml.rels`;
    const map = new Map();
    if (!files[relPath]) return map;
    const xml = parser.parseFromString(strFromU8(files[relPath]), 'application/xml');
    xml.querySelectorAll('Relationship').forEach((r) => {
      map.set(r.getAttribute('Id'), r.getAttribute('Target'));
    });
    return map;
  }

  function resolveMedia(target) {
    const clean = target.replace(/^\.\.\//, 'ppt/').replace(/^\//, '');
    return files[clean] ? clean : null;
  }

  function toDataUrl(key) {
    const ext = key.split('.').pop().toLowerCase();
    const mime = MIME_BY_EXT[ext];
    if (!mime || mime === 'image/emf' || mime === 'image/wmf') return null;
    let bin = '';
    const bytes = files[key];
    const chunk = 0x8000;
    for (let i = 0; i < bytes.length; i += chunk) bin += String.fromCharCode.apply(null, bytes.subarray(i, i + chunk));
    return `data:${mime};base64,${btoa(bin)}`;
  }

  slideNames.forEach((slideName, i) => {
    const xml = parser.parseFromString(strFromU8(files[slideName]), 'application/xml');
    const rels = relsFor(slideName);
    const shapes = [...xml.getElementsByTagName('p:sp')];
    let title = '';
    const paragraphs = [];
    const images = [];

    for (const sp of shapes) {
      const ph = sp.getElementsByTagName('p:ph')[0];
      const phType = ph?.getAttribute('type') || '';
      const texts = [...sp.getElementsByTagName('a:p')].map((p) => {
        const runs = [...p.getElementsByTagName('a:t')].map((t) => t.textContent).join('');
        const lvl = Number(p.getElementsByTagName('a:pPr')[0]?.getAttribute('lvl') || 0);
        return { text: runs, lvl };
      }).filter((p) => p.text.trim());
      if (!texts.length) continue;
      if ((phType === 'title' || phType === 'ctrTitle') && !title) { title = texts.map((t) => t.text).join(' '); continue; }
      if (phType === 'sldNum' || phType === 'ftr' || phType === 'dt') continue;
      paragraphs.push(...texts);
    }

    [...xml.getElementsByTagName('a:blip')].forEach((blip) => {
      const rid = blip.getAttribute('r:embed') || blip.getAttribute('r:link');
      const target = rels.get(rid);
      if (!target) return;
      const key = resolveMedia(target);
      if (!key) return;
      const url = toDataUrl(key);
      if (url) images.push(url);
    });

    if (!title) title = paragraphs[0]?.text || `幻灯片 ${i + 1}`;
    const card = el('div', { class: 'slide-card' },
      el('div', { class: 'slide-head' },
        el('span', { class: 'slide-num', text: String(i + 1) }),
        el('span', { text: `${paragraphs.length} 段文本 · ${images.length} 张图片` }),
      ),
    );
    const cardBody = el('div', { class: 'slide-body' });
    cardBody.append(el('h3', { class: 'slide-title', text: title }));
    if (paragraphs.length) {
      const textBox = el('div', { class: 'slide-text' });
      let list = null;
      for (const p of paragraphs) {
        if (p.lvl > 0 || /^[•·\-–]/.test(p.text)) {
          if (!list) { list = el('ul'); textBox.append(list); }
          list.append(el('li', { text: p.text.replace(/^[•·\-–]\s*/, '') }));
        } else {
          list = null;
          textBox.append(el('p', { text: p.text }));
        }
      }
      cardBody.append(textBox);
    }
    if (images.length) {
      const strip = el('div', { style: { display: 'flex', gap: '8px', flexWrap: 'wrap', marginTop: '14px' } });
      images.slice(0, 8).forEach((src) => {
        strip.append(el('img', {
          src, style: { maxWidth: '260px', maxHeight: '180px', borderRadius: '6px', border: '1px solid var(--line)', cursor: 'zoom-in' },
          onclick: () => window.open(src, '_blank', 'noopener'),
        }));
      });
      cardBody.append(strip);
    }
    card.append(cardBody);

    const noteIdx = slideName.match(/slide(\d+)\.xml$/)[1];
    const noteKey = `ppt/notesSlides/notesSlide${noteIdx}.xml`;
    if (files[noteKey]) {
      const nxml = parser.parseFromString(strFromU8(files[noteKey]), 'application/xml');
      const noteText = [...nxml.getElementsByTagName('a:t')].map((t) => t.textContent).join(' ').trim();
      if (noteText && noteText !== String(i + 1)) {
        cardBody.append(el('div', { class: 'slide-notes', html: `<b>备注</b>${esc(noteText)}` }));
      }
    }
    slides.append(card);
    outline.push({ level: 1, text: `${i + 1}. ${title}`, kind: 'h2', slide: i + 1 });
  });

  if (!slideNames.length) {
    slides.append(el('div', { class: 'info-card' },
      el('div', { class: 'big-ico', html: icon('ppt') }),
      el('h3', { text: '未找到幻灯片内容' }),
      el('p', { text: '这个文件可能不是标准的 OOXML 演示文稿。' }),
    ));
  }

  toolbar.append(
    el('span', { class: 'chip is-accent', html: `${icon('ppt')}<span>演示文稿</span>` }),
    el('span', { class: 'tb-label', html: `${icon('layers')}<b>${slideNames.length}</b> 页 · ${fmtBytes(ctx.meta?.size || 0)}` }),
  );

  return {
    outline,
    scrollTop: () => body.scrollTop,
    restoreScroll: (v) => { body.scrollTop = v; },
    dispose() {},
  };
}

/* ============================================================ html */
export async function renderHtml(ctx) {
  const { container, path, name } = ctx;
  const toolbar = el('div', { class: 'pane-toolbar' });
  const body = el('div', { class: 'viewer-body', style: { overflow: 'hidden', background: '#fff' } });
  container.append(el('div', { class: 'viewer' }, toolbar, body));

  const src = path ? `/preview/${path.replace(/\\/g, '/')}` : null;
  let frame;
  if (src) {
    frame = el('iframe', {
      class: 'html-frame',
      src,
      sandbox: 'allow-scripts allow-forms allow-popups allow-modals allow-downloads',
      referrerpolicy: 'no-referrer',
      title: name,
    });
  } else {
    frame = el('iframe', {
      class: 'html-frame',
      srcdoc: ctx.text || '',
      sandbox: 'allow-scripts allow-forms allow-popups allow-modals',
      title: name,
    });
  }
  body.append(frame);

  let zoom = 100;
  const zoomRange = el('input', {
    class: 'range', type: 'range', min: '40', max: '200', value: '100', style: { width: '96px' },
    oninput: (e) => {
      zoom = Number(e.target.value);
      frame.style.width = `${10000 / zoom}%`;
      frame.style.height = `${10000 / zoom}%`;
      frame.style.transform = `scale(${zoom / 100})`;
      frame.style.transformOrigin = '0 0';
      zoomLabel.textContent = `${zoom}%`;
    },
  });
  const zoomLabel = el('span', { text: '100%', style: { minWidth: '40px' } });

  toolbar.append(
    el('span', { class: 'chip is-accent', html: `${icon('html')}<span>HTML 实时预览</span>` }),
    el('span', { class: 'tb-label', html: `${icon('lock')}<span>沙箱隔离运行</span>` }),
    el('span', { class: 'spacer' }),
    zoomRange, zoomLabel,
    el('button', {
      class: 'btn btn-sm', html: `${icon('refresh')}<span>重载</span>`,
      onclick: () => { if (src) frame.src = `${src}?t=${Date.now()}`; else frame.srcdoc = ctx.getText(); },
    }),
    el('button', {
      class: 'btn btn-sm', html: `${icon('code')}<span>查看源码</span>`,
      onclick: () => ctx.setMode('source'),
    }),
  );

  return { dispose() { try { frame.src = 'about:blank'; } catch { /* noop */ } } };
}

/* ============================================================ notebook */
export async function renderNotebook(ctx) {
  const { container, text } = ctx;
  const toolbar = el('div', { class: 'pane-toolbar' });
  const body = el('div', { class: 'viewer-body' });
  const nb = el('div', { class: 'nb' });
  body.append(nb);
  container.append(el('div', { class: 'viewer' }, toolbar, body));

  let data;
  try { data = JSON.parse(text); } catch (err) {
    nb.append(el('div', { class: 'json-error', text: `Notebook 解析失败：${err.message}` }));
    return { dispose() {} };
  }
  const cells = data.cells || [];
  const { marked } = await import('../../vendor/marked.esm.js');
  const DOMPurify = (await import('../../vendor/purify.es.mjs')).default;
  const { highlight } = await import('../hl.js');
  const outline = [];

  for (let i = 0; i < cells.length; i++) {
    const cell = cells[i];
    const src = Array.isArray(cell.source) ? cell.source.join('') : String(cell.source || '');
    const type = cell.cell_type;
    const card = el('div', { class: 'nb-cell' });
    card.append(el('div', { class: 'nb-cell-head' },
      el('span', { class: 'nb-idx', text: `[${i + 1}]` }),
      el('span', { text: type === 'markdown' ? 'Markdown' : type === 'code' ? `Code · ${data.metadata?.language_info?.name || 'python'}` : type }),
      el('span', { class: 'spacer' }),
      cell.execution_count ? el('span', { text: `执行 #${cell.execution_count}` }) : null,
    ));

    if (type === 'markdown') {
      const html = DOMPurify.sanitize(marked.parse(src));
      const box = el('div', { class: 'nb-md' }, el('div', { class: 'md-body', html }));
      card.append(box);
      const h = box.querySelector('h1,h2,h3');
      if (h) outline.push({ level: Number(h.tagName[1]), text: h.textContent.trim(), kind: `h${Number(h.tagName[1])}`, cell: i });
      else if (src.trim()) outline.push({ level: 3, text: src.trim().split('\n')[0].slice(0, 60), kind: 'h3', cell: i });
    } else {
      const pre = el('div', { class: 'nb-src' });
      const hl = await highlight(src, data.metadata?.language_info?.name || 'python');
      pre.innerHTML = hl || esc(src);
      card.append(pre);
      outline.push({ level: 3, text: src.trim().split('\n')[0].slice(0, 60) || `代码单元 ${i + 1}`, kind: 'fn', cell: i });
    }

    for (const out of cell.outputs || []) {
      const box = el('div', { class: `nb-out${out.output_type === 'error' ? ' is-error' : ''}` });
      if (out.output_type === 'stream') {
        box.append(el('div', { class: 'nb-out-label', text: out.name || 'stdout' }), el('pre', { text: Array.isArray(out.text) ? out.text.join('') : out.text }));
      } else if (out.output_type === 'error') {
        box.append(el('div', { class: 'nb-out-label', text: `${out.ename}: ${out.evalue}` }), el('pre', { text: (out.traceback || []).join('\n').replace(/\u001b\[[0-9;]*m/g, '') }));
      } else {
        const d = out.data || {};
        if (d['image/png']) box.append(el('img', { src: `data:image/png;base64,${Array.isArray(d['image/png']) ? d['image/png'].join('') : d['image/png']}` }));
        else if (d['text/html']) box.append(el('div', { html: DOMPurify.sanitize(Array.isArray(d['text/html']) ? d['text/html'].join('') : d['text/html']) }));
        else if (d['text/plain']) box.append(el('pre', { text: Array.isArray(d['text/plain']) ? d['text/plain'].join('') : d['text/plain'] }));
        else if (d['application/json']) box.append(el('pre', { text: JSON.stringify(d['application/json'], null, 2) }));
      }
      if (box.childNodes.length) card.append(box);
    }
    nb.append(card);
  }

  const codeCount = cells.filter((c) => c.cell_type === 'code').length;
  toolbar.append(
    el('span', { class: 'chip is-accent', html: `${icon('notebook')}<span>Jupyter Notebook</span>` }),
    el('span', { class: 'tb-label', html: `${icon('layers')}<b>${cells.length}</b> 个单元 · ${codeCount} 代码 / ${cells.length - codeCount} 文本` }),
  );

  return {
    outline,
    scrollTop: () => body.scrollTop,
    restoreScroll: (v) => { body.scrollTop = v; },
    dispose() {},
  };
}