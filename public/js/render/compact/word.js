/* FileMeow lite chrome — Word (GenOffice docs engine).
   One single-row toolbar: a compact FileMeow bar is laid over the left end of
   the native command band, so the document gets the whole second row back.
   Keeping only the commands the app needs: save/undo/redo, 开始/插入 tabs,
   font family/size/B/I/U/colors, paragraph basics and insert. Find/replace,
   clipboard, superscript/subscript and font-size stepping are removed.
   The bar width is measured from its own content and published as
   --fp-bar-w, so the native band starts right after the bar instead of after a
   fixed 246px reservation (the old fixed offset left a 45px hole between the
   tabs and the font combo). Paragraph indentation/alignment are merged into a
   single native-looking 段落 dropdown, and the formatting-marks (¶) toggle is
   removed: marks stay hidden. The bar height is measured from the native
   .ribbon at runtime so its buttons sit on the same horizontal line as the
   ribbon's command icons. */
(() => {
  if (window.__fpLite === 'word') return;
  window.__fpLite = 'word';

  const TABS = ['开始', '插入'];
  // initial height before the native ribbon has been measured
  const DEFAULT_BAR_H = 33;

  /* Native paragraph buttons that the merged 段落 dropdown replaces. The marks
     toggle (¶) is removed entirely. Buttons stay in the DOM (React owns them)
     and are hidden with CSS; the dropdown clicks them programmatically so the
     engine keeps applying its normal commands. */
  const HIDDEN_PARA_SELECTORS = [
    '.ribbon-body button[aria-label^="减少缩进量"]',
    '.ribbon-body button[aria-label^="增加缩进量"]',
    '.ribbon-body button[aria-label^="显示/隐藏编辑标记"]',
    '.ribbon-body button[aria-label^="左对齐"]',
    '.ribbon-body button[aria-label^="居中"]',
    '.ribbon-body button[aria-label^="右对齐"]',
    '.ribbon-body button[aria-label^="两端对齐"]',
  ];
  const ALIGN_ITEMS = [
    ['left', '左对齐'],
    ['center', '居中'],
    ['right', '右对齐'],
    ['justify', '两端对齐'],
  ];
  const INDENT_ITEMS = [
    ['dec', '减少缩进量'],
    ['inc', '增加缩进量'],
  ];

  const saveIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="M3 2.5h7.5L13 5v8.5H3z"/><path d="M5.5 2.5v3.5h5V2.5M5.5 13.5V9h5v4.5"/></svg>';
  const undoIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="M6 4 2.5 7.5 6 11"/><path d="M2.5 7.5H10a3.5 3.5 0 0 1 0 7H8"/></svg>';
  const redoIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="m10 4 3.5 3.5L10 11"/><path d="M13.5 7.5H6a3.5 3.5 0 0 0 0 7h2"/></svg>';

  /* Paragraph/list/alignment icon set copied from the slides (PPT) chrome, so
     the Word paragraph area uses exactly the icons the slides ribbon shows. */
  const PPT_ICON_ATTRS = 'width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"';
  const PPT_PARAGRAPH_ICON = `<svg ${PPT_ICON_ATTRS}><path d="M 4.53 5.78 h 14.94 M 4.53 9.51 h 9.96 M 4.53 13.25 h 14.94 M 4.53 16.98 h 9.96"></path></svg>`;
  const PPT_LIST_ICON = `<svg ${PPT_ICON_ATTRS}><circle cx="5.48" cy="6.67" r="1.3" fill="currentColor" stroke="none"></circle><circle cx="5.48" cy="12" r="1.3" fill="currentColor" stroke="none"></circle><circle cx="5.48" cy="17.33" r="1.3" fill="currentColor" stroke="none"></circle><path d="M 9.63 6.67 h 9.48 M 9.63 12 h 9.48 M 9.63 17.33 h 9.48"></path></svg>`;
  const PPT_ALIGN_ICONS = {
    left: `<svg ${PPT_ICON_ATTRS}><path d="M 4.53 5.78 h 14.94 M 4.53 9.51 h 9.96 M 4.53 13.25 h 14.94 M 4.53 16.98 h 9.96"></path></svg>`,
    center: `<svg ${PPT_ICON_ATTRS}><path d="M 4.53 5.78 h 14.94 M 7.02 9.51 h 9.96 M 4.53 13.25 h 14.94 M 7.02 16.98 h 9.96"></path></svg>`,
    right: `<svg ${PPT_ICON_ATTRS}><path d="M 4.53 5.78 h 14.94 M 9.51 9.51 h 9.96 M 4.53 13.25 h 14.94 M 9.51 16.98 h 9.96"></path></svg>`,
    justify: `<svg ${PPT_ICON_ATTRS}><path d="M 4.53 5.78 h 14.94 M 4.53 9.51 h 14.94 M 4.53 13.25 h 14.94 M 4.53 16.98 h 14.94"></path></svg>`,
  };
  const PPT_CARET_ICON = '<svg class="fp-para-caret" width="10" height="10" viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="M5.5 9.25 12 15.75l6.5-6.5" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"></path></svg>';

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
  const nativeParaButton = (label) => [...document.querySelectorAll('.ribbon-body button')].find((b) => {
    const name = b.getAttribute('aria-label') || b.getAttribute('data-tip') || '';
    return name.startsWith(label);
  }) || null;

  /** the native command band whose height the bar must match */
  const ribbonEl = () => document.querySelector('.ribbon');
  const barEl = () => document.getElementById('fp-office-bar');

  let barWidth = 0;
  let paraWrap = null;
  let paraPanel = null;
  let paraOpen = false;

  /** sync the overlay bar height and publish its measured width for .ribbon */
  function syncChrome() {
    const bar = barEl();
    const ribbon = ribbonEl();
    if (!bar || !ribbon) return;
    const h = Math.ceil(ribbon.getBoundingClientRect().height);
    // a fully collapsed ribbon has no command row to align with: keep the
    // previous height rather than shrinking the bar below its buttons
    if (h >= 22 && Math.abs((parseFloat(bar.style.height) || 0) - h) >= 1) {
      bar.style.height = h + 'px';
    }
    const w = Math.ceil(bar.getBoundingClientRect().width);
    if (w > 0 && w !== barWidth) {
      barWidth = w;
      document.documentElement.style.setProperty('--fp-bar-w', w + 'px');
    }
  }

  function clamp(v, lo, hi) {
    return Math.min(hi, Math.max(lo, v));
  }

  function injectCss() {
    if (document.getElementById('__fp_lite_css')) return;
    const css = document.createElement('style');
    css.id = '__fp_lite_css';
    css.textContent = `
      .ribbon-tabs { display: none !important; }
      .ribbon-mode-cluster { display: none !important; }
      .ribbon-collapse-btn, .ribbon-expand-btn { display: none !important; }
      [data-fp-hide="1"] { display: none !important; }
      /* the paragraph commands replaced by the FileMeow 段落 dropdown; the
         formatting-marks toggle (¶) is gone and marks stay hidden. */
      ${HIDDEN_PARA_SELECTORS.join(',\n      ')} { display: none !important; }
      #root { margin-top: 0 !important; height: 100% !important; }
      /* FileMeow keeps the ribbon to the same 33px band as the tab/path bars; the
         native command row only ever renders in compact mode here. The left
         padding is the measured FileMeow bar width (no fixed 246px hole). */
      .ribbon { height: 33px !important; min-height: 33px !important; max-height: 33px !important; padding-left: var(--fp-bar-w, 200px) !important; box-sizing: border-box !important; }
      .ribbon-body { height: 33px !important; min-height: 33px !important; max-height: 33px !important; padding: 2px 0 !important; align-items: center !important; box-sizing: border-box !important; }
      /* The native band reserves a 5px horizontal-scrollbar lane even when it never
         scrolls; inside the extra-flat FileMeow band that lane ate the bottom of the
         command row and pushed every command up ~2.5px (font combos: 0.5px above the
         bar vs 4.5px below). Hide the lane: the groups still scroll by wheel, and the
         band's 2px/2px padding then centres everything symmetrically. */
      .ribbon-body::-webkit-scrollbar { display: none !important; width: 0 !important; height: 0 !important; }
      /* No empty gutters between groups: the native group separators plus their
         6px side margins left wide holes (visible between the tab row and 字体,
         around the underline/highlight/color buttons and between groups). */
      .ribbon-body > .ribbon-sep { display: none !important; }
      .ribbon-body .rb-mini-sep { display: none !important; }
      .ribbon-group { align-items: center !important; }
      .ribbon-group-items { height: 30px !important; align-items: center !important; }
      /* Font family/size combos: 26px (down from 28) so they no longer fill the band;
         the hidden lane + 2px/2px body padding centre them with equal 3.5px gaps. */
      .rb-select { height: 26px !important; }
      .rb-caret.rb-combo-caret { height: 26px !important; }
      #fp-office-bar {
        position: fixed; top: 0; left: 0; height: ${DEFAULT_BAR_H}px; z-index: 2147483000;
        display: flex; align-items: stretch; gap: 2px; padding: 2px 0 1px 8px; box-sizing: border-box;
        background: var(--chrome-bg, var(--surface, #1e1e1e));
        color: var(--text, #e4e4e4);
        border-bottom: 1px solid var(--border, #3a3a3a);
        font: 12.5px/1 "Segoe UI", "Microsoft YaHei", sans-serif; user-select: none;
        white-space: nowrap;
      }
      #fp-office-bar .fp-ico {
        width: 28px; height: 28px; padding: 0; border: 0; border-radius: 5px;
        background: transparent; color: inherit; cursor: pointer; flex: none;
        display: inline-flex; align-items: center; justify-content: center;
      }
      #fp-office-bar .fp-ico:hover { background: var(--bg-hover, #333); }
      #fp-office-bar .fp-tab {
        align-self: stretch; display: inline-flex; align-items: center;
        padding: 0 10px; border: 0; border-radius: 0; background: transparent;
        border-bottom: 2px solid transparent; box-sizing: border-box;
        color: var(--text-secondary, #a0a0a0); cursor: pointer;
        font: inherit; white-space: nowrap; flex: none;
      }
      #fp-office-bar .fp-tab:hover { color: var(--text, #e4e4e4); }
      #fp-office-bar .fp-tab.on {
        background: transparent; color: var(--accent, #52c082);
        border-bottom-color: var(--accent, #52c082);
      }
      #fp-office-bar .fp-sep { width: 1px; height: 16px; margin: 0 5px; background: var(--border, #3a3a3a); flex: none; }

      /* merged 段落 dropdown ------------------------------------------------- */
      .fp-para-wrap { display: inline-flex; align-items: center; height: 30px; flex: none; }
      /* No leftover group-dividers around the merged paragraph commands: the
         indent/align buttons are hidden and their separators used to pile up as
         three stray vertical bars next to the list button. */
      .ribbon-group:has(.fp-para-wrap) .rb-mini-sep { display: none !important; }
      .fp-para-btn {
        height: 28px; padding: 0 5px; border: 0; border-radius: 4px; background: transparent;
        color: var(--text, #242424); cursor: pointer; white-space: nowrap;
        display: inline-flex; align-items: center; gap: 2px;
        font: 12px/1 "Segoe UI", "Microsoft YaHei", sans-serif;
      }
      .fp-para-btn:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-para-btn.is-open { background: var(--pressed, #e6e6e6); }
      .fp-para-btn svg { color: inherit; }
      .fp-para-caret { width: 10px; height: 10px; flex: none; opacity: .8; }
      .fp-para-drop {
        position: fixed; z-index: 2147483001; display: flex; align-items: center; gap: 2px;
        padding: 5px 6px; border-radius: 8px; box-sizing: border-box;
        background: var(--surface, #fff); color: var(--text, #242424);
        border: 1px solid var(--border-strong, #d9d9d9);
        box-shadow: var(--shadow-menu, 0 8px 24px rgba(0, 0, 0, .18));
        font: 12px/1 "Segoe UI", "Microsoft YaHei", sans-serif; user-select: none;
      }
      .fp-para-drop[hidden] { display: none !important; }
      .fp-para-item {
        width: 30px; height: 30px; padding: 0; border: 0; border-radius: 5px; flex: none;
        background: transparent; color: var(--text, #242424); cursor: pointer;
        display: inline-flex; align-items: center; justify-content: center;
      }
      .fp-para-item:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-para-item.on { background: var(--accent-soft, #e8f1fb); color: var(--accent, #185abd); }
      .fp-para-item svg { width: 18px; height: 18px; }
      .fp-para-sep { width: 1px; height: 18px; margin: 0 3px; background: var(--border, #e3e6ea); flex: none; }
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

  /** the formatting-marks toggle is removed: never let persisted state show ¶ */
  function forceMarksHidden() {
    const btn = nativeParaButton('显示/隐藏编辑标记');
    if (!btn) return;
    const on = btn.classList.contains('active') || btn.getAttribute('aria-pressed') === 'true';
    if (on) btn.click();
  }

  function closeParaPanel() {
    if (!paraOpen && !paraPanel) return;
    paraOpen = false;
    if (paraPanel) paraPanel.hidden = true;
    paraWrap?.querySelector('.fp-para-btn')?.classList.remove('is-open');
    document.removeEventListener('pointerdown', paraOutside, true);
    document.removeEventListener('keydown', paraKey, true);
    window.removeEventListener('resize', closeParaPanel);
    document.removeEventListener('scroll', closeParaPanel, true);
  }

  function paraOutside(event) {
    if (paraWrap?.contains(event.target) || paraPanel?.contains(event.target)) return;
    closeParaPanel();
  }

  function paraKey(event) {
    if (event.key === 'Escape') closeParaPanel();
  }

  function syncParaActive() {
    if (!paraPanel) return;
    for (const [key, label] of ALIGN_ITEMS) {
      const native = nativeParaButton(label);
      const item = paraPanel.querySelector(`[data-para="${key}"]`);
      if (item && native) item.classList.toggle('on', native.classList.contains('active'));
    }
  }

  function buildParaPanel() {
    const panel = document.createElement('div');
    panel.className = 'fp-para-drop';
    panel.hidden = true;
    const addItem = (key, label, iconHtml) => {
      const native = nativeParaButton(label);
      const item = document.createElement('button');
      item.type = 'button';
      item.className = 'fp-para-item';
      item.dataset.para = key;
      item.title = label;
      item.setAttribute('aria-label', label);
      item.innerHTML = iconHtml || (native ? native.innerHTML : '');
      item.addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        nativeParaButton(label)?.click();
        closeParaPanel();
        setTimeout(syncParaActive, 120);
      });
      return item;
    };
    for (const [key, label] of ALIGN_ITEMS) panel.append(addItem(key, label, PPT_ALIGN_ICONS[key]));
    const sep = document.createElement('span');
    sep.className = 'fp-para-sep';
    panel.append(sep);
    for (const [key, label] of INDENT_ITEMS) panel.append(addItem(key, label));
    document.body.appendChild(panel);
    return panel;
  }

  function openParaPanel() {
    if (!paraWrap) return;
    if (!paraPanel) paraPanel = buildParaPanel();
    syncParaActive();
    paraPanel.hidden = false;
    const btn = paraWrap.querySelector('.fp-para-btn');
    const rect = btn.getBoundingClientRect();
    paraPanel.style.left = '0px';
    paraPanel.style.top = '0px';
    const panelRect = paraPanel.getBoundingClientRect();
    paraPanel.style.left = `${Math.round(clamp(rect.left, 6, window.innerWidth - panelRect.width - 8))}px`;
    paraPanel.style.top = `${Math.round(rect.bottom + 5)}px`;
    btn.classList.add('is-open');
    paraOpen = true;
    setTimeout(() => {
      if (!paraOpen) return;
      document.addEventListener('pointerdown', paraOutside, true);
      document.addEventListener('keydown', paraKey, true);
      window.addEventListener('resize', closeParaPanel);
      document.addEventListener('scroll', closeParaPanel, true);
    }, 0);
  }

  /** put the merged 段落 dropdown where the hidden indent/align buttons live */
  function ensureParaControl() {
    const group = [...document.querySelectorAll('.ribbon-body .ribbon-group')].find((g) => {
      const label = (g.getAttribute('aria-label') || g.querySelector('.ribbon-group-label')?.textContent || '').trim();
      return label === '段落';
    });
    const items = group?.querySelector('.ribbon-group-items');
    if (!items) {
      if (paraWrap) { closeParaPanel(); paraWrap = null; }
      return;
    }
    let wrap = items.querySelector('.fp-para-wrap');
    if (!wrap) {
      if (paraWrap) closeParaPanel();
      wrap = document.createElement('span');
      wrap.className = 'fp-para-wrap';
      wrap.innerHTML = `<button type="button" class="fp-para-btn" title="段落" aria-label="段落">${PPT_PARAGRAPH_ICON}${PPT_CARET_ICON}</button>`;
      wrap.querySelector('.fp-para-btn').addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        if (paraOpen) closeParaPanel();
        else openParaPanel();
      });
      paraWrap = wrap;
    }
    const anchor = nativeParaButton('减少缩进量') || nativeParaButton('显示/隐藏编辑标记');
    // The engine renders the paragraph commands inside two flex rows:
    //   row1: [bullet split] [sep] [indent-] [indent+] [sep] [¶]
    //   row2: [align x4] [sep] [line spacing] [border]
    // The merged 段落 button sits at the group-items level, between the two
    // rows (after the list button, before line spacing). Inserting it *inside*
    // the engine's row would fight its own row layout (it keeps re-measuring
    // the row), so only ever add it as a sibling of the rows.
    const row = anchor && anchor.parentElement && anchor.parentElement.classList.contains('rb-row')
      ? anchor.parentElement
      : null;
    if (row && row.parentElement === items) {
      if (wrap.parentElement !== items || wrap.previousElementSibling !== row) items.insertBefore(wrap, row.nextSibling);
    } else if (wrap.parentElement !== items || wrap.previousElementSibling !== null) {
      items.insertBefore(wrap, items.firstChild);
    }
    paraWrap = wrap;
  }

  /** use the slides chrome's list icon for Word's bullet button as well */
  function unifyListIcon() {
    const group = [...document.querySelectorAll('.ribbon-body .ribbon-group')].find((g) => {
      const label = (g.getAttribute('aria-label') || g.querySelector('.ribbon-group-label')?.textContent || '').trim();
      return label === '段落';
    });
    if (!group) return;
    const main = [...group.querySelectorAll('.rb-split-wrap > button.rb-icon')].find((b) => (b.getAttribute('aria-label') || '') === '项目符号');
    if (main && !main.innerHTML.includes('5.48')) main.innerHTML = PPT_LIST_ICON;
  }

  function dispatchCompact() {
    try {
      window.dispatchEvent(new KeyboardEvent('keydown', { key: 'k', code: 'KeyK', ctrlKey: true, altKey: true, bubbles: true }));
    } catch { /* ignore */ }
  }

  function pressTab(name) {
    const btn = tabButton(name);
    if (!btn) return;
    closeParaPanel();
    const root = document.querySelector('.ribbon-collapsible');
    const collapsed = Boolean(root && root.classList.contains('ribbon-collapsed'));
    if (!collapsed && btn.classList.contains('active')) return;
    btn.click();
    setTimeout(() => {
      if (root && !root.classList.contains('ribbon-collapsed') && !root.classList.contains('ribbon-compact')) dispatchCompact();
      syncActive();
      // the band re-renders with the new tab's groups: re-measure after it settles
      syncChrome();
      ensureParaControl();
    }, 80);
    setTimeout(syncChrome, 180);
    setTimeout(syncChrome, 380);
  }

  /** ribbon mode changes (compact / expanded / collapsed) resize the band */
  function watchRibbon() {
    syncChrome();
    const ribbon = ribbonEl();
    if (ribbon && typeof ResizeObserver !== 'undefined') {
      try {
        const observer = new ResizeObserver(() => syncChrome());
        observer.observe(ribbon);
      } catch { /* ignore */ }
    }
    const root = document.querySelector('.ribbon-collapsible');
    if (root && typeof MutationObserver !== 'undefined') {
      const observer = new MutationObserver(() => {
        syncChrome();
        ensureParaControl();
        setTimeout(syncChrome, 60);
        setTimeout(syncChrome, 200);
      });
      observer.observe(root, { attributes: true, attributeFilter: ['class'] });
    }
    // React re-renders the command band on tab/format changes; re-attach the
    // merged paragraph control if one of those renders replaced it.
    const body = document.querySelector('.ribbon-body');
    if (body && typeof MutationObserver !== 'undefined') {
      const observer = new MutationObserver(() => {
        ensureParaControl();
        syncChrome();
      });
      observer.observe(body, { childList: true, subtree: true });
    }
  }

  function buildBar() {
    if (document.getElementById('fp-office-bar')) return true;
    if (!ribbonEl()) return false;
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

    // Formatting marks are fixed hidden: swallow Word's mark-toggle shortcut and
    // switch off any state that was restored as "on".
    window.addEventListener('keydown', (event) => {
      if (!event.ctrlKey || !event.shiftKey || event.altKey) return;
      const key = String(event.key || '');
      if (key === '8' || key === '*' || event.code === 'Digit8') {
        event.preventDefault();
        event.stopPropagation();
      }
    }, true);
    forceMarksHidden();

    window.addEventListener('resize', syncChrome);
    watchRibbon();
    ensureParaControl();
    syncActive();
    syncChrome();
    // re-measure after the initial layout/font settle, and keep a cheap poll as
    // a fallback for band changes the observers cannot see (late re-renders)
    setInterval(() => {
      syncActive();
      syncChrome();
      ensureParaControl();
      unifyListIcon();
      forceMarksHidden();
    }, 700);
    setTimeout(() => { window.dispatchEvent(new Event('resize')); }, 400);
    setTimeout(() => { window.dispatchEvent(new Event('resize')); }, 1500);
    setTimeout(syncChrome, 400);
    setTimeout(syncChrome, 1500);
    return true;
  }

  let tries = 0;
  const timer = setInterval(() => {
    tries += 1;
    if (buildBar() || tries > 120) clearInterval(timer);
  }, 400);
})();
