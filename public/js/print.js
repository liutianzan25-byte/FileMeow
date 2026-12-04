/* Print preview renderer.
 *
 * The main process opens this page inside a small preview window, hands it the
 * content through window.__peekPrintStart(payload), waits until
 * window.__peekPrintReady is true and then shows the system print dialog for
 * this window. Payload shapes:
 *   { html: '<rendered markup>' }        markdown / plain text / csv table
 *   { path: 'C:\\...\\file.pdf' }        PDF (rendered page-by-page here)
 */

const params = new URLSearchParams(location.search);
const TYPE = params.get('type') === 'pdf' ? 'pdf' : 'html';
const TITLE = params.get('title') || '打印预览';

const root = document.getElementById('print-root');
const MAX_PDF_PAGES = 300;

document.title = `${TITLE} · 打印预览`;

window.__peekPrintReady = false;
window.__peekPrintError = null;

function esc(s) {
  return String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}

function waitForImages(scope) {
  const images = [...scope.querySelectorAll('img')];
  if (!images.length) return Promise.resolve();
  return Promise.all(images.map((img) => {
    if (img.complete) return Promise.resolve();
    return new Promise((resolve) => {
      img.addEventListener('load', resolve, { once: true });
      img.addEventListener('error', resolve, { once: true });
    });
  }));
}

function nextFrame() {
  return new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve)));
}

async function renderPdf(path) {
  const pdfjs = await import('../vendor/pdfjs/pdf.min.mjs');
  pdfjs.GlobalWorkerOptions.workerSrc = new URL('../vendor/pdfjs/pdf.worker.min.mjs', import.meta.url).href;

  root.innerHTML = '<div class="print-loading">正在读取 PDF…</div>';
  const res = await fetch(`/api/raw?path=${encodeURIComponent(path)}`);
  if (!res.ok) throw new Error(`无法读取 PDF（${res.status}）`);
  const buf = await res.arrayBuffer();
  const doc = await pdfjs.getDocument({ data: new Uint8Array(buf), isEvalSupported: false }).promise;
  const total = doc.numPages;
  const pages = Math.min(total, MAX_PDF_PAGES);

  const stage = document.createElement('div');
  stage.className = 'pdf-print-stage';
  root.replaceChildren(stage);

  const loading = document.createElement('div');
  loading.className = 'print-loading';
  loading.textContent = `正在准备打印页面… 0 / ${pages}`;
  stage.append(loading);

  for (let i = 1; i <= pages; i++) {
    loading.textContent = `正在准备打印页面… ${i} / ${pages}`;
    const page = await doc.getPage(i);
    // 2x the PDF point size ≈ 144 DPI: sharp on paper, small enough to keep
    // the preview window responsive for normal documents.
    const viewport = page.getViewport({ scale: 2 });
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.floor(viewport.width));
    canvas.height = Math.max(1, Math.floor(viewport.height));
    const ctx = canvas.getContext('2d', { alpha: false });
    ctx.fillStyle = '#ffffff';
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    await page.render({ canvasContext: ctx, viewport }).promise;
    page.cleanup();

    const section = document.createElement('section');
    section.className = 'pdf-print-page';
    const img = document.createElement('img');
    img.className = 'pdf-print-img';
    img.alt = `第 ${i} 页`;
    img.src = canvas.toDataURL('image/jpeg', 0.92);
    section.append(img);
    stage.append(section);
    // Yield to the event loop so the preview window stays responsive.
    if (i % 4 === 0) await new Promise((r) => setTimeout(r, 0));
  }

  loading.remove();
  if (total > pages) {
    const note = document.createElement('div');
    note.className = 'print-note';
    note.style.cssText = 'margin:12px 0;color:#8a6d3b;font-size:12px';
    note.textContent = `文件共 ${total} 页，为保证打印速度仅准备了前 ${pages} 页。`;
    stage.append(note);
  }
  doc.destroy();
}

async function start(payload) {
  try {
    if (!payload || typeof payload !== 'object') throw new Error('缺少打印内容');
    if (TYPE === 'pdf') {
      if (typeof payload.path !== 'string' || !payload.path) throw new Error('缺少 PDF 路径');
      await renderPdf(payload.path);
    } else {
      if (typeof payload.html !== 'string') throw new Error('缺少打印内容');
      root.innerHTML = payload.html;
    }
    await waitForImages(document);
    await nextFrame();
    await nextFrame();
    window.__peekPrintReady = true;
  } catch (err) {
    window.__peekPrintError = String((err && err.message) || err);
    root.innerHTML = `<div class="print-error">打印内容准备失败：${esc((err && err.message) || err)}</div>`;
    window.__peekPrintReady = true;
  }
}

window.__peekPrintStart = (payload) => { start(payload); };
