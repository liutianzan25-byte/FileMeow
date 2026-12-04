/* FileMeow lite chrome — Slides (GenOffice slides / Konva engine).
   One single-row toolbar laid over the left end of the native command band.
   The bar's height and the ribbon's left padding are measured at runtime, so the
   FileMeow save/undo/redo buttons and 开始/插入 tabs sit exactly on the native
   ribbon's line instead of on a hard-coded 48px strip.
   Only the commands the app needs stay here: save/undo/redo + 开始/插入 tabs.
   Font/paragraph/list/highlight formatting and the normal insert commands live
   in the native ribbon (Home / Insert). */
(() => {
  if (window.__fpLite === 'slides') return;
  window.__fpLite = 'slides';

  const TABS = ['开始', '插入'];

  const saveIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="M3 2.5h7.5L13 5v8.5H3z"/><path d="M5.5 2.5v3.5h5V2.5M5.5 13.5V9h5v4.5"/></svg>';
  const undoIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="M6 4 2.5 7.5 6 11"/><path d="M2.5 7.5H10a3.5 3.5 0 0 1 0 7H8"/></svg>';
  const redoIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="m10 4 3.5 3.5L10 11"/><path d="M13.5 7.5H6a3.5 3.5 0 0 0 0 7h2"/></svg>';

  const all = () => [...document.querySelectorAll('button, [role="button"]')].filter((b) => !b.closest('#fp-office-bar'));
  const byAria = (prefix) => all().find((b) => (b.getAttribute('aria-label') || '').startsWith(prefix)) || null;
  const byText = (text) => all().find((b) => (b.textContent || '').trim() === text) || null;
  const saveButton = () => byAria('保存') || byText('保存');
  const undoButton = () => byAria('撤销') || byText('撤销');
  const redoButton = () => byAria('恢复') || byAria('重做') || byText('恢复') || byText('重做');
  const nativeTabs = () => [...document.querySelectorAll('.ribbon-tabs > button')].filter((b) => {
    if (b.classList.contains('qa-btn')) return false;
    const label = (b.textContent || '').trim();
    return Boolean(label) && label !== '文件';
  });
  const tabButton = (name) => nativeTabs().find((b) => (b.textContent || '').trim() === name) || null;

  function injectCss() {
    if (document.getElementById('__fp_lite_css')) return;
    const css = document.createElement('style');
    css.id = '__fp_lite_css';
    css.textContent = `
      .ribbon-tabs { display: none !important; }
      .ribbon-mode-cluster { display: none !important; }
      .ribbon-collapse-btn, .ribbon-expand-btn { display: none !important; }
      [data-fp-hide="1"] { display: none !important; }
      #root { margin-top: 0 !important; height: 100% !important; }
      /* FileMeow keeps the ribbon to the same 33px band as the tab/path bars. */
      .ribbon { height: 33px !important; min-height: 33px !important; max-height: 33px !important; padding-left: var(--fp-bar-w, 200px) !important; box-sizing: border-box !important; }
      .ribbon-body { height: 33px !important; min-height: 33px !important; max-height: 33px !important; padding: 2px 0 !important; align-items: center !important; box-sizing: border-box !important; }
      /* The native band reserves a 5px horizontal-scrollbar lane even when it never
         scrolls; inside the extra-flat FileMeow band that lane ate the bottom of the
         command row and pushed every command up ~2.5px (font combos: 0.5px above the
         bar vs 4.5px below). Hide the lane: the groups still scroll by wheel, and the
         band's 2px/2px padding then centres everything symmetrically. */
      .ribbon-body::-webkit-scrollbar { display: none !important; width: 0 !important; height: 0 !important; }
      /* Remove the native group gutters: the separator line plus its 6px side
         margins left a wide hole between 插入 and the font controls and between
         the 字体/段落 groups. The internal mini separators are removed as well. */
      .ribbon-body > .ribbon-sep { display: none !important; }
      .ribbon-body .rb-mini-sep { display: none !important; }
      .ribbon-group { align-items: center !important; }
      .ribbon-group-items { height: 30px !important; align-items: center !important; }
      /* Font name/size comboboxes: 26px (down from 28) so they no longer fill the
         band; the hidden lane + 2px/2px body padding centre them with equal 3.5px gaps. */
      .rb-font-btn { height: 26px !important; }
      /* A mounted slide show / presenter view is a full-screen black stage that must
         stay clean. The body class is toggled by syncShowState() (MutationObserver);
         the :has() twins keep the very first painted frame free of the bar too. */
      body.fp-presenting #fp-office-bar,
      body:has(.slideshow) #fp-office-bar,
      body:has(.presenter) #fp-office-bar { display: none !important; }
      #fp-office-bar {
        position: fixed; top: 0; left: 0; z-index: 2147483000;
        height: var(--fp-bar-h, 33px);
        display: flex; align-items: center; gap: 2px;
        /* Mirror .ribbon-body's vertical padding at runtime so the bar's content centre
           line is exactly the ribbon icons' centre line. */
        padding: var(--fp-bar-pt, 5px) 0 var(--fp-bar-pb, 1px) 6px;
        box-sizing: border-box;
        background: var(--chrome-bg, var(--surface, #1e1e1e));
        color: var(--text, #e4e4e4);
        border-bottom: 1px solid var(--border-strong, #3a3a3a);
        font: 12.5px/1 "Segoe UI", "Microsoft YaHei", sans-serif; user-select: none;
      }
      #fp-office-bar .fp-ico {
        width: 26px; height: 26px; padding: 0; border: 0; border-radius: 4px;
        background: transparent; color: inherit; cursor: pointer; flex: none;
        display: inline-flex; align-items: center; justify-content: center;
      }
      #fp-office-bar .fp-ico:hover { background: var(--bg-hover, #333); }
      /* Flat tabs matching the ribbon: full-height hit area + a 2px underline for the
         active tab, no pill background (the old pill read like a pasted-on layer). */
      #fp-office-bar .fp-tab {
        align-self: stretch; display: inline-flex; align-items: center;
        padding: 0 9px; border: 0; border-radius: 0; background: transparent;
        border-bottom: 2px solid transparent; box-sizing: border-box;
        color: var(--text-secondary, #a0a0a0); cursor: pointer; font: inherit; white-space: nowrap;
      }
      #fp-office-bar .fp-tab:hover { color: var(--text, #e4e4e4); }
      #fp-office-bar .fp-tab.on {
        background: transparent; color: var(--accent, #52c082);
        border-bottom-color: var(--accent, #52c082);
      }
      #fp-office-bar .fp-sep { width: 1px; height: 16px; margin: 0 4px; background: var(--border, #3a3a3a); flex: none; }
    `;
    document.head.appendChild(css);
  }

  function syncActive() {
    const active = nativeTabs().find((b) => b.classList.contains('active'));
    const name = active ? (active.textContent || '').trim() : '';
    for (const tab of document.querySelectorAll('#fp-office-bar .fp-tab')) {
      tab.classList.toggle('on', tab.dataset.fpTab === name);
    }
  }

  /**
   * While a slide show (.slideshow) or presenter view (.presenter) is mounted, the
   * app paints a full-screen black stage. The FileMeow bar sits at z-index 2147483000
   * and would float over it, so hide it for the duration of the show and restore it
   * as soon as the show unmounts. A MutationObserver makes the toggle synchronous
   * with the show's React commit (body class lands before the next paint).
   */
  function syncShowState() {
    const showing = Boolean(document.querySelector('.slideshow, .presenter'));
    if (document.body.classList.contains('fp-presenting') !== showing) {
      document.body.classList.toggle('fp-presenting', showing);
    }
  }

  /**
   * Match the FileMeow bar to the native ribbon: measured height (it changes between
   * compact/full ribbon layouts), mirrored body padding (shared vertical centre line)
   * and the measured bar width published for `.ribbon { padding-left }`.
   */
  let chrome = { h: 0, w: 0, pt: '', pb: '' };
  function syncChrome() {
    const bar = document.getElementById('fp-office-bar');
    const ribbonEl = document.querySelector('.ribbon');
    if (!bar || !ribbonEl) return;
    const h = Math.round(ribbonEl.getBoundingClientRect().height * 10) / 10;
    if (h <= 0) return;
    const body = ribbonEl.querySelector('.ribbon-body');
    const bodyStyle = body ? getComputedStyle(body) : null;
    const style = document.documentElement.style;
    if (h !== chrome.h) {
      chrome.h = h;
      style.setProperty('--fp-bar-h', h + 'px');
    }
    const pt = bodyStyle ? bodyStyle.paddingTop : '';
    if (pt && pt !== chrome.pt) {
      chrome.pt = pt;
      style.setProperty('--fp-bar-pt', pt);
    }
    const pb = bodyStyle ? bodyStyle.paddingBottom : '';
    if (pb && pb !== chrome.pb) {
      chrome.pb = pb;
      style.setProperty('--fp-bar-pb', pb);
    }
    const w = Math.ceil(bar.getBoundingClientRect().width);
    if (w > 0 && w !== chrome.w) {
      chrome.w = w;
      style.setProperty('--fp-bar-w', w + 'px');
    }
  }

  function dispatchCompact() {
    try {
      window.dispatchEvent(new KeyboardEvent('keydown', { key: 'k', code: 'KeyK', ctrlKey: true, altKey: true, bubbles: true }));
    } catch { /* ignore */ }
  }

  function pressTab(name) {
    const btn = tabButton(name);
    if (!btn) return;
    const root = document.querySelector('.ribbon-collapsible');
    const collapsed = Boolean(root && root.classList.contains('ribbon-collapsed'));
    if (!collapsed && btn.classList.contains('active')) return;
    btn.click();
    setTimeout(() => {
      if (root && !root.classList.contains('ribbon-collapsed') && !root.classList.contains('ribbon-compact')) dispatchCompact();
      syncActive();
      syncChrome();
    }, 80);
  }

  function buildBar() {
    if (document.getElementById('fp-office-bar')) return true;
    if (!document.querySelector('.ribbon')) return false;
    injectCss();

    const bar = document.createElement('div');
    bar.id = 'fp-office-bar';
    bar.innerHTML = `
      <button class="fp-ico" data-fp="save" title="保存 (Ctrl+S)" aria-label="保存">${saveIcon}</button>
      <button class="fp-ico" data-fp="undo" title="撤销 (Ctrl+Z)" aria-label="撤销">${undoIcon}</button>
      <button class="fp-ico" data-fp="redo" title="重做 (Ctrl+Y)" aria-label="重做">${redoIcon}</button>
      <span class="fp-sep"></span>
      ${TABS.map((t) => `<button class="fp-tab" data-fp-tab="${t}">${t}</button>`).join('')}
    `;
    document.body.appendChild(bar);

    bar.querySelector('[data-fp="save"]').addEventListener('click', () => { window.__fpSave(); });
    bar.querySelector('[data-fp="undo"]').addEventListener('click', () => undoButton()?.click());
    bar.querySelector('[data-fp="redo"]').addEventListener('click', () => redoButton()?.click());
    for (const tab of bar.querySelectorAll('.fp-tab')) {
      tab.addEventListener('click', () => pressTab(tab.dataset.fpTab));
    }

    window.__fpSave = () => {
      try { document.activeElement?.blur?.(); } catch { /* ignore */ }
      const b = saveButton();
      if (!b) return false;
      b.click();
      return true;
    };

    window.addEventListener('keydown', (event) => {
      if (!(event.ctrlKey || event.metaKey) || event.altKey) return;
      const target = event.target;
      if (target instanceof HTMLElement && (target.isContentEditable || /^(INPUT|TEXTAREA)$/.test(target.tagName))) return;
      const key = String(event.key || '').toLowerCase();
      if (key === 'z' && !event.shiftKey) {
        event.preventDefault();
        event.stopPropagation();
        undoButton()?.click();
      } else if (key === 'y' || (key === 'z' && event.shiftKey)) {
        event.preventDefault();
        event.stopPropagation();
        redoButton()?.click();
      }
    }, true);

    syncActive();
    syncChrome();
    syncShowState();
    // React mounts/unmounts the show's full-screen stage on the app root: watch the
    // whole body so the bar hides with the show's first painted frame and returns
    // as soon as the stage is removed (presenter <-> show switches included).
    if (typeof MutationObserver === 'function') {
      new MutationObserver(syncShowState).observe(document.body, { childList: true, subtree: true });
    }
    if (typeof ResizeObserver === 'function' && document.querySelector('.ribbon')) {
      const ro = new ResizeObserver(() => syncChrome());
      ro.observe(document.querySelector('.ribbon'));
    }
    window.addEventListener('resize', syncChrome);
    if (document.fonts?.ready) document.fonts.ready.then(syncChrome).catch(() => {});
    // fallback poll: covers show-state changes the observer cannot see (e.g. an
    // overlay that re-renders without touching the body child list)
    setInterval(() => { syncActive(); syncShowState(); }, 700);
    setTimeout(() => { syncChrome(); window.dispatchEvent(new Event('resize')); }, 400);
    setTimeout(() => { syncChrome(); window.dispatchEvent(new Event('resize')); }, 1500);
    return true;
  }

  let tries = 0;
  const timer = setInterval(() => {
    tries += 1;
    if (buildBar() || tries > 120) clearInterval(timer);
  }, 400);
})();
