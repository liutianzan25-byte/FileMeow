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
  // Word stores margins in twips: 1cm = 1440/2.54 ≈ 567 twips. The 567 divisor
  // matches the preset hints the engine shows (1080 twips → 1.9cm, not 1.91).
  const TWIPS_PER_CM = 567;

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
    // FileMeow does not expose paragraph borders; the button (and its split
    // wrap) are removed instead of being left as a dead, wide gap.
    '.ribbon-body button[aria-label^="段落边框"]',
    '.ribbon-body button[data-tip^="段落边框"]',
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

  /* Character-format commands that Word puts next to B/I/U. The first three are
     text glyphs built the same way the engine builds its own B/I/U buttons
     (bold 15px Segoe UI), so the row reads as one set; the painter stays an
     icon because a paintbrush has no letter form. They sit inline at normal
     widths and are inhaled one by one into the ⋯ as the band narrows. */
  const FMT_GLYPHS = {
    sup: '<span class="fp-glyph">x<i class="fp-idx fp-sup">2</i></span>',
    sub: '<span class="fp-glyph">x<i class="fp-idx fp-sub">2</i></span>',
    strike: '<span class="fp-glyph"><s>S</s></span>',
    // brush with a sparkle (the shape the user supplied) — the painter is the
    // same glyph in the Word and Slides bands
    painter: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m14.62 17.9-10.68-2.91"></path><path d="M18.38 2.62a1 1 0 1 1 3 3L17.36 9.64a.5.5 0 0 0 0 .71l.94.94a2.41 2.41 0 0 1 0 3.41l-.94.94a.5.5 0 0 1-.71 0L8.35 7.35a.5.5 0 0 1 0-.71l.94-.94a2.41 2.41 0 0 1 3.41 0l.94.94a.5.5 0 0 0 .71 0z"></path><path d="M9 8c-1.8 2.71-3.97 3.46-6.58 3.95a.51.51 0 0 0-.3.82l7.32 8.88a1 1 0 0 0 1.18.2C12.74 20.41 16 16.79 16 15"></path><path d="M18.3 15.3c.25 1.45.8 2 2.25 2.25-1.45.25-2 .8-2.25 2.25-.25-1.45-.8-2-2.25-2.25 1.45-.25 2-.8 2.25-2.25z" stroke-width="1.5"></path></svg>',
    // eraser with an × (the second shape the user supplied): clears character
    // formatting and sits directly right of the painter
    eraser: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><g transform="rotate(-45 12 12)"><rect x="6.2" y="7.6" width="11.6" height="8.8" rx="2"></rect><path d="M12.2 7.6v8.8"></path></g><path d="M3.6 20.2h8.2"></path><path d="m16.8 16.4 3.8 3.8M20.6 16.4l-3.8 3.8"></path></svg>',
  };
  /* the same chain-link glyph the Slides band uses for 链接: 引用与导航 holds
     hyperlink / bookmark / cross-reference, so the two apps read alike */
  const REF_ICON = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M10.35 13.65 13.65 10.35"></path><path d="M11.31 7.59 13.38 5.52a3.59 3.59 0 0 1 5.1 5.1l-2.07 2.07"></path><path d="M12.69 16.41 10.62 18.48a3.59 3.59 0 0 1-5.1-5.1l2.07-2.07"></path></svg>';
  /* 页面设置: a sheet of paper with a gear in the middle (the block holds
     页边距 / 页码 / 页眉 / 页脚 / 纸张大小 / 纸张方向). The button is the same
     40x34 box as the native 插入空白页 / 图片 / 批注 blocks, but the glyph is drawn
     at 22px so its ink (12.7x17.3) matches those 28px engine icons (11.5x17.5)
     instead of towering over them. */
  const PAGE_SETUP_ICON = '<svg class="fp-page-ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round" stroke-linecap="round" aria-hidden="true">'
    + '<path d="M5.5 2.6h8.1l4.8 4.8v13.1a1 1 0 0 1-1 1h-11.9a1 1 0 0 1-1-1V3.6a1 1 0 0 1 1-1z"/>'
    + '<path d="M13.6 2.6v4.8h4.8"/>'
    + '<g transform="translate(12.2 15)" stroke-width="1.45">'
    + '<circle r="2.05"/>'
    + '<path d="M0-3.45v-1.05M0 3.45v1.05M-3.45 0h-1.05M3.45 0h1.05M-2.44-2.44l-.74-.74M2.44 2.44l.74.74M2.44-2.44l.74-.74M-2.44 2.44l-.74.74"/>'
    + '</g></svg>';

  /* Bullet glyphs for the paragraph group's split button: the engine never
     updates the main icon after the caret menu switches the symbol, so FileMeow
     repaints it from the chosen style. */
  const BULLET_ICONS = {
    dot: PPT_LIST_ICON,
    square: `<svg ${PPT_ICON_ATTRS}><rect x="3.9" y="5.7" width="2.7" height="2.7" fill="currentColor" stroke="none"></rect><rect x="3.9" y="11.2" width="2.7" height="2.7" fill="currentColor" stroke="none"></rect><rect x="3.9" y="16.7" width="2.7" height="2.7" fill="currentColor" stroke="none"></rect><path d="M 9.63 7.05 h 9.48 M 9.63 12.55 h 9.48 M 9.63 18.05 h 9.48"></path></svg>`,
    check: `<svg ${PPT_ICON_ATTRS}><path d="M 3.7 7.5 L 5.3 9.1 L 7.9 5.7 M 3.7 12.7 L 5.3 14.3 L 7.9 10.9 M 3.7 17.9 L 5.3 19.5 L 7.9 16.1"></path><path d="M 10.4 7.2 h 9.2 M 10.4 12.5 h 9.2 M 10.4 17.8 h 9.2"></path></svg>`,
    number: `<svg ${PPT_ICON_ATTRS}><text x="2.6" y="8.9" font-size="7.6" fill="currentColor" stroke="none" font-family="Segoe UI, Arial, sans-serif">1</text><text x="2.6" y="14.2" font-size="7.6" fill="currentColor" stroke="none" font-family="Segoe UI, Arial, sans-serif">2</text><text x="2.6" y="19.5" font-size="7.6" fill="currentColor" stroke="none" font-family="Segoe UI, Arial, sans-serif">3</text><path d="M 9.63 7.05 h 9.48 M 9.63 12.4 h 9.48 M 9.63 17.75 h 9.48"></path></svg>`,
  };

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
  let marginDlg = null;
  let marginAnchor = null;
  let marginOpen = false;
  let marginOriginal = null;
  let marginShown = null;

  /** sync the overlay bar height and publish its measured width for .ribbon */
  function syncChrome() {
    const bar = barEl();
    const ribbon = ribbonEl();
    if (!bar || !ribbon) return;
    // the picture band is re-flowed into the same 33px row, so the bar keeps
    // the native row's height in every mode
    const h = pictureMode() ? DEFAULT_BAR_H : Math.ceil(ribbon.getBoundingClientRect().height);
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
      /* a hidden split wrap would still reserve its 42px; drop the whole wrap */
      .ribbon-body .rb-split-wrap:has(> button[aria-label^="段落边框"]),
      .ribbon-body .rb-split-wrap:has(> button[data-tip^="段落边框"]) { display: none !important; }
      /* bookmark / cross-reference live in the merged 引用 dropdown (the native
         buttons stay in the DOM, they are only hidden once the dropdown exists) */
      body.fp-ref-ready .ribbon-body button[data-tip^="书签"],
      body.fp-ref-ready .ribbon-body button[data-tip^="交叉引用"] { display: none !important; }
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
      /* the 2px/2px body padding + hidden scroll lane centre the native 28px
         combos on the band's line, so they keep their engine height */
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
      #fp-office-bar .fp-tab[hidden] { display: none !important; }
      /* below this width the 图片 tab would take the last 45px the band needs to
         keep its 字体 字号 颜色 高亮 ⋯ set; the tab is hidden and a double click
         on the picture opens the same strip (see the dblclick handler) */
      @media (max-width: 619px) {
        #fp-office-bar .fp-tab[data-fp-tab="图片"] { display: none !important; }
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

      /* FileMeow bar menus (page setup / references / the ⋯ --------------- */
      .fp-menu {
        position: fixed; z-index: 2147483002; min-width: 168px; padding: 5px;
        border-radius: 8px; box-sizing: border-box;
        background: var(--surface, #fff); color: var(--text, #242424);
        border: 1px solid var(--border-strong, #d9d9d9);
        box-shadow: var(--shadow-menu, 0 8px 24px rgba(0, 0, 0, .18));
        font: 12px/1 "Segoe UI", "Microsoft YaHei", sans-serif; user-select: none;
        display: flex; flex-direction: column; gap: 1px;
      }
      .fp-menu[hidden] { display: none !important; }
      .fp-menu-item {
        display: flex; align-items: center; gap: 8px; height: 28px; padding: 0 9px;
        border: 0; border-radius: 5px; background: transparent; color: inherit;
        font: inherit; text-align: left; cursor: pointer; white-space: nowrap;
      }
      .fp-menu-item:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-menu-item .fp-mi-key { margin-left: auto; color: var(--text-secondary, #8a8f98); font-size: 11px; }
      .fp-menu-item .fp-mi-tick { width: 12px; flex: none; color: var(--accent, #185abd); }
      .fp-menu-sep { height: 1px; margin: 4px 6px; background: var(--border, #e3e6ea); }
      .fp-menu-label { padding: 4px 9px 2px; color: var(--text-secondary, #8a8f98); font-size: 11px; }
      /* 页边距 → 自定义: the 页面设置 block lives on the 插入 tab, while the
         engine's own margin dialog is mounted by the 开始 band and disappears
         the moment the tab switches. This small four-field dialog applies the
         same section object the presets do, so it works from 插入 and saves the
         custom values into <w:pgMar>. */
      .fp-margin-dlg {
        position: fixed; z-index: 2147483002; width: 268px; padding: 10px 12px 11px;
        border-radius: 8px; box-sizing: border-box;
        background: var(--surface, #fff); color: var(--text, #242424);
        border: 1px solid var(--border-strong, #d9d9d9);
        box-shadow: var(--shadow-menu, 0 8px 24px rgba(0, 0, 0, .18));
        font: 12px/1 "Segoe UI", "Microsoft YaHei", sans-serif; user-select: none;
      }
      .fp-margin-dlg[hidden] { display: none !important; }
      .fp-margin-dlg h4 { margin: 0 0 9px; font-size: 12px; font-weight: 600; }
      .fp-margin-grid { display: grid; grid-template-columns: auto 1fr auto 1fr; gap: 7px 6px; align-items: center; }
      .fp-margin-grid label { color: var(--text-secondary, #8a8f98); font-size: 11px; }
      .fp-margin-grid input {
        width: 100%; height: 26px; padding: 0 6px; box-sizing: border-box; text-align: right;
        border: 1px solid var(--border-strong, #d9d9d9); border-radius: 4px;
        background: var(--surface, #fff); color: inherit; font: inherit; outline: none;
      }
      .fp-margin-grid input:focus { border-color: var(--accent, #185abd); }
      .fp-margin-unit { grid-column: 1 / -1; color: var(--text-secondary, #8a8f98); font-size: 11px; }
      .fp-margin-actions { display: flex; justify-content: flex-end; gap: 6px; margin-top: 10px; }
      .fp-margin-actions button {
        height: 27px; padding: 0 13px; border-radius: 5px; cursor: pointer;
        border: 1px solid var(--border-strong, #d9d9d9); background: transparent; color: inherit;
        font: inherit;
      }
      .fp-margin-actions .ok { background: var(--accent, #185abd); border-color: var(--accent, #185abd); color: #fff; }
      /* format painter: crosshair while armed, panel hint removed on use */
      body.fp-painter-armed .doc-page, body.fp-painter-armed .ProseMirror { cursor: crosshair !important; }
      /* the merged 引用与导航 control sits in the native 链接 group and is
         icon-only (paperclip): its name is the tooltip, so the group stays 28px
         wide instead of the old 链接 + 引用 pair. */
      .fp-ref-wrap { display: inline-flex; align-items: center; height: 30px; flex: none; }
      .fp-ref-btn {
        width: 28px; height: 26px; padding: 0; border: 0; border-radius: 5px; background: transparent;
        color: var(--text, #242424); cursor: pointer; flex: none;
        display: inline-flex; align-items: center; justify-content: center;
      }
      .fp-ref-btn:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-ref-btn.is-open { background: var(--pressed, #e6e6e6); }
      .fp-ref-btn svg { width: 17px; height: 17px; }
      /* 链接 (hyperlink) moved into that dropdown: the native column with 链接 /
         书签 / 交叉引用 is replaced by the single paperclip button. */
      body.fp-ref-ready .ribbon-group:has(.fp-ref-wrap) .rb-col { display: none !important; }
      /* 页面 menu (header/footer + paper) merged into the native 页码 group.
         Icon only, in the same 40x34 box as the native 插入空白页 / 图片 / 批注
         blocks next to it: the four characters "页面设置" are never shown, at any
         window width (the tooltip and aria-label still name it). The 22px glyph
         matches their 28px engine icons' ink instead of looking oversized. */
      .fp-page-wrap { display: inline-flex; align-items: center; height: 30px; flex: none; }
      .fp-page-btn {
        width: 40px; height: 34px; padding: 0; border: 0; border-radius: 5px; background: transparent;
        color: var(--text, #242424); cursor: pointer; white-space: nowrap; flex: none;
        display: inline-flex; align-items: center; justify-content: center;
      }
      .fp-page-btn:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-page-btn.is-open { background: var(--pressed, #e6e6e6); }
      .fp-page-btn .fp-page-ico { width: 22px; height: 22px; flex: none; display: block; }

      /* character-format buttons that ride along with B/I/U ------------------ */
      .fp-fmt-icons {
        display: inline-flex; align-items: center; gap: 2px; height: 30px; flex: none;
      }
      .fp-fmt-ico {
        width: 28px; height: 30px; padding: 0; border: 0; border-radius: 4px;
        background: transparent; color: inherit; cursor: pointer; flex: none;
        display: inline-flex; align-items: center; justify-content: center;
        font: 700 15px/1 "Segoe UI", -apple-system, "Microsoft YaHei", sans-serif;
      }
      .fp-fmt-ico:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-fmt-ico.on { background: var(--pressed, #e6e6e6); color: var(--accent, #185abd); }
      .fp-fmt-ico svg { width: 18px; height: 18px; }
      /* the glyph buttons are built like the engine's own B/I/U: bold Segoe UI
         with a small raised/lowered index and a struck capital S */
      .fp-fmt-ico .fp-glyph { display: inline-block; line-height: 1; font: inherit; }
      .fp-fmt-ico .fp-glyph .fp-idx { font-style: normal; font-size: 9.5px; font-weight: 700; position: relative; }
      .fp-fmt-ico .fp-glyph .fp-sup { top: -5px; }
      .fp-fmt-ico .fp-glyph .fp-sub { top: 3px; }
      .fp-fmt-ico .fp-glyph s { text-decoration-thickness: 1.6px; }

      /* ---- native sizes, unified gaps -------------------------------------
         The band keeps the size the engine gave every control; FileMeow no
         longer squeezes it. A narrow window makes the band *shed* commands
         instead: the character-format buttons fold one after another into a ⋯ that sits right after 删除线, then the paragraph blocks fold into the
         段落 button. Only the gaps are forced to one value — the engine mixed
         0/1/2/4/6px paddings, separators and margins, which read as uneven
         holes once the band is flat. */
      .ribbon-body .ribbon-group { padding-left: 1px !important; padding-right: 1px !important; }
      .ribbon-body .ribbon-group-items { gap: 2px !important; }
      .ribbon-body .rb-row { gap: 2px !important; }
      .ribbon-body .rb-drop-wrap { margin: 0 !important; }
      .ribbon-body .rb-split-wrap { margin: 0 !important; }
      /* 上标/下标 ride together right after the 段落 button; the pair folds as
         one unit, never one icon at a time */
      .fp-sup-wrap { display: inline-flex; align-items: center; gap: 2px; height: 30px; flex: none; }
      /* what the band keeps when everything else has been swallowed. The slot is
         always reserved (visibility, not display): the first command that folds
         swaps its 28px for the ⋯, so it really disappears alone instead of
         paying for the ⋯'s width and taking the next command with it. */
      .fp-band-more { margin-left: 1px; display: inline-flex !important; visibility: hidden; }
      body.fp-has-ellipsis .fp-band-more { visibility: visible; }
      /* the ⋯ that swallows the character-format commands */
      .fp-ellipsis {
        display: none; width: 28px; height: 30px; padding: 0; border: 0; border-radius: 4px;
        background: transparent; color: inherit; cursor: pointer; flex: none;
        align-items: center; justify-content: center;
      }
      body.fp-has-ellipsis .fp-ellipsis { display: inline-flex; }
      /* the 插入 tab folds whole groups into its own ⋯ at the end of the band */
      .fp-ellipsis-insert { display: none !important; margin-left: 2px; }
      body.fp-insert-more .fp-ellipsis-insert { display: inline-flex !important; }
      .fp-ellipsis:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-ellipsis.is-open { background: var(--pressed, #e6e6e6); }
      .fp-ellipsis .fp-dots { display: inline-flex; gap: 2.5px; }
      .fp-ellipsis .fp-dots i { display: block; width: 3px; height: 3px; border-radius: 50%; background: currentColor; }
      .fp-ellipsis.fp-pulse .fp-dots i { animation: fp-dot 280ms ease-out; }
      .fp-ellipsis.fp-pulse .fp-dots i:nth-child(2) { animation-delay: 45ms; }
      .fp-ellipsis.fp-pulse .fp-dots i:nth-child(3) { animation-delay: 90ms; }
      @keyframes fp-dot {
        0% { transform: scale(1); opacity: .55; }
        42% { transform: scale(2.1); opacity: 1; }
        100% { transform: scale(1); opacity: 1; }
      }
      /* a command that has been swallowed is gone from the band */
      .fp-collapsed { display: none !important; }
      /* a command in flight is lifted out of the flow so the band closes behind
         it while the ghost keeps flying into the ⋯ (or out of it) */
      .fp-flying { position: fixed !important; margin: 0 !important; z-index: 2147483003 !important; pointer-events: none !important; }
      /* a 插入 group is folded as its individual buttons (clones in the band, so
         they inherit the exact engine styling): the 33px ghost must not join the
         flex layout, and the real group is hidden while its clones play out */
      .fp-ghost { position: fixed !important; margin: 0 !important; z-index: 2147483003 !important; pointer-events: none !important; }
      .fp-ghosted { visibility: hidden !important; }
      /* the 段落 panel grows one row per folded block */
      .fp-para-drop { flex-direction: column; align-items: stretch; gap: 3px; padding: 6px; }
      .fp-para-row { display: flex; align-items: center; gap: 2px; }
      .fp-para-label { padding: 0 4px 0 2px; color: var(--text-secondary, #8a8f98); font-size: 11px; flex: none; }
      .fp-para-text {
        height: 26px; min-width: 30px; padding: 0 7px; border: 0; border-radius: 4px; background: transparent;
        color: var(--text, #242424); cursor: pointer; flex: none;
        font: 12px/1 "Segoe UI", "Microsoft YaHei", sans-serif;
      }
      .fp-para-text:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-para-text.on { background: var(--accent-soft, #e8f1fb); color: var(--accent, #185abd); }
      /* ---- the band model -------------------------------------------------
         FileMeow's 开始 tab keeps the native sizes in one fixed order:
           字体 字号 颜色 高亮 B I U S 🖌 • ¶ x² x₂ ⋯         页边距 moved into 插入 → 页面设置 and 行距 into the 段落 dropdown, so the
         two native controls are removed from the band (they would otherwise sit
         between 段落 and 上标 and break the right-to-left fold). */
      body.fp-band .ribbon-body .ribbon-group:has(.rb-big[aria-label^="页边距"]),
      body.fp-band .ribbon-body .ribbon-group:has(.rb-big[data-tip^="页边距"]) { display: none !important; }
      body.fp-band .ribbon-body .rb-split-wrap:has(> button[aria-label^="行距"]) { display: none !important; }
      /* 插入形状 is gone: the shape gallery and the shape-format contextual band
         are not part of FileMeow's Word chrome (the engine keeps the node in its
         React tree, so it is hidden here and ignored by the insert menu). */
      body.fp-no-shapes .ribbon-body .rb-split-wrap:has(> button[data-tip^="插入形状"]),
      body.fp-no-shapes .ribbon-body .rb-split-wrap:has(> button[aria-label^="插入形状"]),
      body.fp-no-shapes .ribbon-body button[data-tip^="插入形状"],
      body.fp-no-shapes .ribbon-body button[aria-label^="插入形状"] { display: none !important; }
      /* The engine's contextual tools (形状格式 / 表格工具) render a two-row
         76px .table-ribbon-body inside the 33px FileMeow row: the rows are
         clipped above and spill over the document. FileMeow keeps its
         single-row 开始/插入 band instead; the tab guard below returns to it the
         moment the engine tries to switch, and this hides the frame in between.
         The one exception is 图片格式, which is re-flowed into the same row. */
      body.fp-band:not(.fp-pic-band) .ribbon-body .table-ribbon-body { display: none !important; }

      /* ---- contextual 图片格式 band ---------------------------------------
         Selecting a picture adds the engine's 图片格式 tab. Its native band is
         laid out in two 38px rows; FileMeow's chrome is one 33px row, so the
         band's groups are re-flowed into that single row instead of growing the
         bar. Every engine control and handler stays: 裁剪 / 替换图片 / 旋转 /
         翻转 / 环绕文字 / 对齐 / 高度 / 宽度 / 锁定纵横比 / 重置大小. */
      body.fp-pic-band .ribbon-body { padding: 0 !important; align-items: stretch !important; }
      body.fp-pic-band .ribbon-body .table-ribbon-body {
        display: flex !important; align-items: center;
        width: 100%; min-width: 0 !important; max-width: 100%;
        height: 33px !important;
        overflow-x: auto !important; overflow-y: hidden !important;
        background: var(--surface, #fff);
      }
      body.fp-pic-band .ribbon-body .table-ribbon-body::-webkit-scrollbar { display: none !important; height: 0 !important; }
      body.fp-pic-band .table-ribbon-body .ribbon-group { flex-direction: row; align-items: center; height: 30px; }
      body.fp-pic-band .table-ribbon-body .table-tool-group { flex-direction: row; align-items: center; height: 30px; }
      body.fp-pic-band .table-ribbon-body .table-tool-row { display: flex; align-items: center; gap: 3px; }
      body.fp-pic-band .table-ribbon-body .table-size-inputs { flex-direction: row !important; gap: 4px; }
      body.fp-pic-band .table-ribbon-body .table-size-inputs label { flex-direction: row !important; align-items: center !important; flex: none; white-space: nowrap; }
      body.fp-pic-band .table-ribbon-body .table-size-inputs .len-input { width: 78px; height: 26px; }
      body.fp-pic-band .table-ribbon-body .rb-col { flex-direction: row; gap: 2px; }
      body.fp-pic-band .table-ribbon-body .rb-big { height: 32px; padding-top: 0; padding-bottom: 0; }
      body.fp-pic-band .table-ribbon-body .rb-small { width: 28px; height: 28px; padding: 0; justify-content: center; }
      body.fp-pic-band .table-ribbon-body .rb-small svg { width: 18px; height: 18px; }
      body.fp-pic-band .table-ribbon-body .rb-small > span { display: none; }
      /* 页码: the native page-number command is one row of the 页面设置 menu */
      body.fp-band .ribbon-group:has(.fp-page-wrap) .rb-split-wrap:has(> button.rb-big[aria-label^="页码"]) { width: 0 !important; padding: 0 !important; overflow: visible !important; }
      body.fp-band .ribbon-group:has(.fp-page-wrap) .rb-split-wrap:has(> button.rb-big[aria-label^="页码"]) > button.rb-big,
      body.fp-band .ribbon-group:has(.fp-page-wrap) .rb-split-wrap:has(> button.rb-big[data-tip^="页码"]) > button.rb-big { display: none !important; }
      /* a row whose commands are all hidden must not reserve its 2px gap */
      .fp-hide { display: none !important; }
      /* the last few pixels before the window's minimum width: the band packs a
         little tighter (still one uniform gap) so the last command keeps fitting
         instead of being clipped or scrolled out of sight. The FileMeow bar
         itself never changes — 保存 / 撤销 / 重做 / 开始 / 插入 stay put. */
      body.fp-tight .ribbon-body .ribbon-group { padding-left: 0 !important; padding-right: 0 !important; }
      body.fp-tight .ribbon-body .ribbon-group-items { gap: 1px !important; }
      body.fp-tight .ribbon-body .rb-row { gap: 1px !important; }
      body.fp-tight .fp-fmt-icons { gap: 1px; }
      body.fp-tight .fp-sup-wrap { gap: 1px; }
      /* measuring pass runs without transitions so the layout reads exact sizes */
      body.fp-measuring *, body.fp-measuring *::before { transition: none !important; animation: none !important; }
    `;
    document.head.appendChild(css);
  }

  /* the tab the user last chose in FileMeow's bar. A contextual tab clears the
     highlight from both of our tabs, so the guard cannot read it back from the
     DOM when that happens; this remembers it. */
  let wantedTab = '开始';

  const pictureMode = () => document.body.classList.contains('fp-pic-band');
  const pictureTabButton = () => tabButton('图片格式');
  let picHintShown = false;

  /* 图片格式 is the one contextual tab FileMeow keeps: it carries the complete
     native picture toolset (crop / rotate / wrap / exact size). The 图片 tab in
     the bar exists exactly while the engine mounts that tab (i.e. while a
     picture is selected) and opens that band in the same 33px row. */
  function syncPictureTab() {
    const tab = document.querySelector('#fp-office-bar .fp-tab[data-fp-tab="图片"]');
    if (!tab) return;
    const exists = !!pictureTabButton();
    if (tab.hidden === exists) {
      tab.hidden = !exists;
      // the bar just changed width: the native band starts after it, so the
      // fold model has to be re-measured
      scheduleLayout();
    }
    if (!exists) {
      picHintShown = false;
      if (pictureMode()) leavePictureMode();
    } else if (!pictureMode() && !picHintShown && tab.getClientRects().length === 0) {
      // the tab is hidden by the minimum-width rule: point at the double click
      picHintShown = true;
      showHint('双击图片可打开图片格式工具');
    }
  }

  /* double click a picture opens the same 图片格式 band. It is the entry at the
     minimum width, where the 图片 tab would push the band's ⋯ out of the window,
     and a handy shortcut everywhere else. */
  function pictureDblClick(event) {
    const target = event.target;
    if (!(target instanceof Element)) return;
    if (!target.closest('.doc-page img, .ProseMirror img')) return;
    if (!pictureTabButton()) return;
    event.preventDefault();
    event.stopPropagation();
    pressTab('图片');
  }

  function enterPictureMode() {
    if (pictureMode()) return;
    closeParaPanel();
    closeMenu();
    closeMarginDialog();
    settleMotion();
    document.body.classList.add('fp-pic-band');
    stage = -1;
    quietUntil = nowMs() + 900;
    syncChrome();
    for (const tab of document.querySelectorAll('#fp-office-bar .fp-tab')) {
      tab.classList.toggle('on', tab.dataset.fpTab === '图片');
    }
  }

  function leavePictureMode() {
    if (!pictureMode()) return;
    document.body.classList.remove('fp-pic-band');
    stage = -1;
    quietUntil = nowMs() + 900;
    syncChrome();
    scheduleLayout(true);
  }

  function syncActive() {
    const active = nativeTabs().find((b) => b.classList.contains('active'));
    const name = active ? (active.textContent || '').trim() : '';
    if (name === '开始' || name === '插入') {
      wantedTab = name;
      if (pictureMode()) leavePictureMode();
    }
    // the engine auto-activates 图片格式 the moment a picture is clicked; that is
    // not FileMeow's picture mode, so the user's own tab stays lit until the 图片
    // tab is actually pressed (the guard switches the band back meanwhile)
    const shown = name === '图片格式' && !pictureMode() ? wantedTab : name;
    for (const tab of document.querySelectorAll('#fp-office-bar .fp-tab')) {
      tab.classList.toggle('on', tab.dataset.fpTab === (shown === '图片格式' ? '图片' : shown));
    }
  }

  /* ---- contextual tabs ---------------------------------------------------
     Selecting an image makes the engine add 图片格式 as a third tab and switch
     to it. That tab's band is a two-row 76px .table-ribbon-body; FileMeow
     re-flows it into its 33px row and gives it its own 图片 tab (see above).
     Every other contextual tab (形状格式 / 表格工具) is still refused: as soon
     as the engine activates one, FileMeow clicks the user's own tab back. The
     switch does not deselect the picture, so its resize handles stay usable. */
  let tabGuardAt = 0;
  let tabGuardBusy = false;
  function enforceBandTab() {
    if (tabGuardBusy) return;
    const active = nativeTabs().find((b) => b.classList.contains('active'));
    const name = active ? (active.textContent || '').trim() : '';
    if (name === '开始' || name === '插入') return;
    // FileMeow's own 图片 tab owns the 图片格式 band: it is the one contextual
    // tab we keep, rendered as the dedicated strip below the bar
    if (name === '图片格式' && pictureMode()) return;
    if (nowMs() - tabGuardAt < 200) return;
    const want = wantedTab;
    const btn = tabButton(want);
    if (!btn) return;
    tabGuardAt = nowMs();
    tabGuardBusy = true;
    try { btn.click(); } catch { /* ignore */ }
    setTimeout(() => {
      tabGuardBusy = false;
      syncActive();
      ensureBand();
      scheduleLayout(true);
    }, 80);
  }

  /* 插入形状 is not part of FileMeow's Word chrome. The engine renders the
     block from its React tree, so it is hidden by CSS (removing a React-owned
     node would break the band's reconciliation) and any click that still
     reaches it is swallowed here; the insert menu filters it out as well. */
  function blockShapeInsertion(event) {
    const btn = event.target instanceof Element ? event.target.closest('.ribbon-body button') : null;
    if (!btn || !/^插入形状/.test(labelOf(btn))) return;
    event.preventDefault();
    event.stopImmediatePropagation();
  }

  /** the formatting-marks toggle is removed: never let persisted state show ¶ */
  function forceMarksHidden() {
    const btn = nativeParaButton('显示/隐藏编辑标记');
    if (!btn) return;
    const on = btn.classList.contains('active') || btn.getAttribute('aria-pressed') === 'true';
    if (on) btn.click();
  }

  /* ---- one popup policy --------------------------------------------------
     The ⋯ menu and the 段落 panel are the band's two floating surfaces. Their
     outside-click listeners used to be registered per open inside a
     setTimeout; with the menu open and a folded command picked from it, the two
     could disagree about what was open and leave a panel on screen anchored to
     a button that had moved (or closed and instantly reopened). There is now a
     single capture listener for both, a guard window so the gesture that opens
     a popup cannot close it again, and opening one always closes the other. */
  let paraAnchor = null;
  let popupGuard = 0;
  const nowMs = () => (window.performance?.now?.() || Date.now());
  function guardPopup() { popupGuard = nowMs() + 250; }

  function closeParaPanel() {
    if (!paraOpen) return;
    paraOpen = false;
    if (paraPanel) paraPanel.hidden = true;
    paraAnchor?.classList.remove('is-open');
    paraAnchor = null;
  }

  function closeMarginDialog() {
    if (!marginOpen) return;
    marginOpen = false;
    if (marginDlg) marginDlg.hidden = true;
    marginAnchor = null;
  }

  function popupOutside(event) {
    if (nowMs() < popupGuard) return;
    const target = event.target;
    const inMenu = menuEl && !menuEl.hidden && (menuEl.contains(target) || menuAnchor?.contains(target));
    const inPara = paraOpen && (paraPanel?.contains(target) || paraAnchor?.contains(target));
    const inMargin = marginOpen && marginDlg?.contains(target);
    if (inMenu || inPara || inMargin) return;
    closeMenu();
    closeParaPanel();
    closeMarginDialog();
  }

  function popupKey(event) {
    if (event.key !== 'Escape') return;
    closeMenu();
    closeParaPanel();
    closeMarginDialog();
  }

  function syncParaActive() {
    if (!paraPanel) return;
    for (const [key, label] of ALIGN_ITEMS) {
      const native = nativeParaButton(label);
      const item = paraPanel.querySelector(`[data-para="${key}"]`);
      if (item && native) item.classList.toggle('on', native.classList.contains('active'));
    }
  }

  /** dispatch the full pointer sequence so the engine's own menus react */
  function tap(el) {
    if (!el) return;
    const rect = el.getBoundingClientRect();
    const opts = {
      bubbles: true, cancelable: true, view: window, button: 0,
      clientX: Math.round(rect.left + rect.width / 2),
      clientY: Math.round(rect.top + rect.height / 2),
    };
    el.dispatchEvent(new PointerEvent('pointerdown', { ...opts, buttons: 1 }));
    el.dispatchEvent(new MouseEvent('mousedown', { ...opts, buttons: 1 }));
    el.dispatchEvent(new PointerEvent('pointerup', { ...opts, buttons: 0 }));
    el.dispatchEvent(new MouseEvent('mouseup', { ...opts, buttons: 0 }));
    el.dispatchEvent(new MouseEvent('click', { ...opts, buttons: 0 }));
  }

  /** 行距 presets: the engine's own split menu holds them, so click through it */
  const LINE_SPACINGS = ['1.0', '1.15', '1.5', '2.0', '2.5', '3.0'];
  function setLineSpacing(value) {
    const wrap = splitIn(paraGroup(), '行距');
    const caret = wrap?.querySelector('.rb-caret-inline') || wrap?.querySelector('svg.rb-caret-svg');
    if (!wrap || !caret) return false;
    tap(caret);
    setTimeout(() => {
      const option = [...wrap.querySelectorAll('button')]
        .find((b) => (b.textContent || '').trim() === value);
      if (option) option.click();
      setTimeout(closeParaPanel, 40);
    }, 90);
    return true;
  }

  function paraRow() {
    const row = document.createElement('div');
    row.className = 'fp-para-row';
    return row;
  }

  function paraLabel(text) {
    const label = document.createElement('span');
    label.className = 'fp-para-label';
    label.textContent = text;
    return label;
  }

  function paraItem(key, label, iconHtml) {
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
  }

  function paraText(key, label, run, isOn) {
    const item = document.createElement('button');
    item.type = 'button';
    item.className = 'fp-para-text' + (isOn ? ' on' : '');
    item.dataset.para = key;
    item.textContent = label;
    item.title = label;
    item.addEventListener('click', (event) => {
      event.preventDefault();
      event.stopPropagation();
      run();
    });
    return item;
  }

  /* The 段落 panel: alignment/indent and line spacing. The bullet glyphs stay
     where they belong, on the 项目符号 split button right next to the panel's
     anchor: repeating the same four presets inside the panel made one command
     appear twice side by side. 行距 lives here because the native 行距 split is
     removed from the band, so the panel is the same at every width — what
     changes with the width is only whether the 段落 button itself is still on
     the band or has been swallowed by the ⋯ */
  function renderParaPanel() {
    const panel = paraPanel;
    if (!panel) return;
    panel.innerHTML = '';
    const align = paraRow();
    for (const [key, label] of ALIGN_ITEMS) align.append(paraItem(key, label, PPT_ALIGN_ICONS[key]));
    align.append(Object.assign(document.createElement('span'), { className: 'fp-para-sep' }));
    for (const [key, label] of INDENT_ITEMS) align.append(paraItem(key, label));
    panel.append(align);
    const spacing = paraRow();
    spacing.append(paraLabel('行距'));
    for (const value of LINE_SPACINGS) {
      spacing.append(paraText(`ls-${value}`, value, () => setLineSpacing(value)));
    }
    panel.append(spacing);
  }

  function buildParaPanel() {
    const panel = document.createElement('div');
    panel.className = 'fp-para-drop';
    panel.hidden = true;
    document.body.appendChild(panel);
    return panel;
  }

  /** put the panel under `btn`; close it when the button has been folded away */
  function positionParaPanel(btn) {
    if (!paraPanel || paraPanel.hidden || !btn) return false;
    if (!btn.isConnected || btn.getBoundingClientRect().width < 1) { closeParaPanel(); return false; }
    const rect = btn.getBoundingClientRect();
    paraPanel.style.left = '0px';
    paraPanel.style.top = '0px';
    const panelRect = paraPanel.getBoundingClientRect();
    paraPanel.style.left = `${Math.round(clamp(rect.left, 6, window.innerWidth - panelRect.width - 8))}px`;
    paraPanel.style.top = `${Math.round(rect.bottom + 5)}px`;
    return true;
  }

  /** open the paragraph panel under `anchor` (the 段落 button, or the ⋯ when
      the 段落 button has already been folded away) */
  function openParaPanel(anchor) {
    const btn = anchor || paraBtnEl() || ellipsisEl();
    if (!btn || !btn.isConnected) return false;
    closeMenu();
    closeParaPanel();
    closeMarginDialog();
    if (!paraPanel) paraPanel = buildParaPanel();
    renderParaPanel();
    syncParaActive();
    paraPanel.hidden = false;
    paraAnchor = btn;
    paraOpen = true;
    positionParaPanel(btn);
    btn.classList.add('is-open');
    guardPopup();
    return true;
  }

  /* ============================================================ band model
     The 开始 tab is rebuilt into one fixed row:
       字体 字号 颜色 高亮 B I U 删除线 格式刷 清除格式 项目符号 段落 上标 下标 ⋯     颜色/高亮 are moved left of 粗体, 删除线 格式刷 become one wrap right of
     下划线 and the 段落 group gets our 段落 button, the 上标/下标 wrap and the
     ⋯ that swallows everything. All of it is idempotent: the engine re-renders
     its ribbon (React) and drops/moves the injected nodes, so the poll re-runs
     this and only fixes what drifted. */
  let fmtWrap = null;
  let supWrap = null;
  let moreBtn = null;
  let pageWrap = null;

  const labelOf = (el) => (el?.getAttribute('aria-label') || el?.getAttribute('data-tip') || '').trim();
  const splitByLabel = (label) => [...document.querySelectorAll('.ribbon-body .rb-split-wrap')]
    .find((w) => labelOf(w.querySelector('button')).startsWith(label)) || null;

  function makeFmtButton(key, glyph, label, title, run) {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'fp-fmt-ico';
    btn.dataset.fpFmt = key;
    btn.title = title;
    btn.setAttribute('aria-label', label);
    btn.innerHTML = glyph;
    btn.addEventListener('click', (event) => {
      event.preventDefault();
      event.stopPropagation();
      run();
      syncFormatIcons();
    });
    return btn;
  }

  function ensureBand() {
    document.body.classList.add('fp-band');
    const underline = nativeFmtBtn('下划线');
    const row = underline?.parentElement || null;
    if (!row) {
      // 插入 tab: the band has no character-format row at all
      fmtWrap = null;
      supWrap = null;
      if (paraWrap) { closeParaPanel(); paraWrap = null; }
      if (moreBtn && !moreBtn.isConnected) moreBtn = null;
      return;
    }
    /* 删除线 + 格式刷 + 清除格式 directly right of 下划线 */
    let fw = row.querySelector('.fp-fmt-icons');
    if (!fw) {
      fw = document.createElement('span');
      fw.className = 'fp-fmt-icons';
      fw.append(
        makeFmtButton('strike', FMT_GLYPHS.strike, '删除线', '删除线 (Ctrl+5)', () => toggleStrike()),
        makeFmtButton('painter', FMT_GLYPHS.painter, '格式刷', '格式刷 (Ctrl+Shift+C)', () => armFormatPainter()),
        makeFmtButton('eraser', FMT_GLYPHS.eraser, '清除格式', '清除格式 (Ctrl+Space)', () => clearFormatting()),
      );
    }
    if (fw.parentElement !== row || fw.previousElementSibling !== underline) row.insertBefore(fw, underline.nextSibling);
    fmtWrap = fw;

    /* 颜色 then 高亮, immediately before 粗体 */
    const bold = nativeFmtBtn('加粗');
    const colorWrap = splitByLabel('字体颜色');
    const highlightWrap = splitByLabel('文本突出显示颜色');
    if (bold && colorWrap && highlightWrap && bold.parentElement === row) {
      if (highlightWrap.nextElementSibling !== bold || colorWrap.nextElementSibling !== highlightWrap) {
        row.insertBefore(colorWrap, bold);
        row.insertBefore(highlightWrap, bold);
      }
    }

    /* the paragraph group: bullets | 段落 | 上标 下标 | ⋯ */
    const group = groupByLabel('段落');
    const items = group?.querySelector('.ribbon-group-items');
    if (!items) {
      if (paraWrap) { closeParaPanel(); paraWrap = null; }
      return;
    }
    if (!paraWrap || !paraWrap.isConnected) {
      paraWrap = document.createElement('span');
      paraWrap.className = 'fp-para-wrap';
      paraWrap.innerHTML = `<button type="button" class="fp-para-btn" title="段落" aria-label="段落">${PPT_PARAGRAPH_ICON}${PPT_CARET_ICON}</button>`;
      paraWrap.querySelector('.fp-para-btn').addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        if (paraOpen) closeParaPanel();
        else openParaPanel();
      });
    }
    const bulletRow = items.querySelector('.rb-row');
    if (bulletRow) {
      if (paraWrap.parentElement !== items || paraWrap.previousElementSibling !== bulletRow) items.insertBefore(paraWrap, bulletRow.nextSibling);
    } else if (paraWrap.parentElement !== items) {
      items.insertBefore(paraWrap, items.firstChild);
    }

    if (!supWrap || !supWrap.isConnected) {
      supWrap = document.createElement('span');
      supWrap.className = 'fp-sup-wrap';
      supWrap.append(
        makeFmtButton('sup', FMT_GLYPHS.sup, '上标', '上标 (Ctrl+Shift+=)', () => toggleVertAlign('superscript')),
        makeFmtButton('sub', FMT_GLYPHS.sub, '下标', '下标 (Ctrl+=)', () => toggleVertAlign('subscript')),
      );
    }
    if (supWrap.parentElement !== items || supWrap.previousElementSibling !== paraWrap) items.insertBefore(supWrap, paraWrap.nextSibling);

    if (!moreBtn || !moreBtn.isConnected) {
      moreBtn = document.createElement('button');
      moreBtn.type = 'button';
      moreBtn.className = 'fp-ellipsis fp-band-more';
      moreBtn.title = '更多文字格式';
      moreBtn.setAttribute('aria-label', '更多文字格式');
      moreBtn.innerHTML = '<span class="fp-dots"><i></i><i></i><i></i></span>';
      moreBtn.addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        openMenu(moreBtn, formatMenuItems());
      });
    }
    if (moreBtn.parentElement !== items || moreBtn.previousElementSibling !== supWrap) items.insertBefore(moreBtn, supWrap.nextSibling);

    /* the engine's second row (alignment / line spacing / borders) is empty
       once its buttons are hidden: an empty flex row would still add a gap */
    for (const r of items.querySelectorAll('.rb-row')) {
      if (r === bulletRow) continue;
      const used = [...r.children].some((c) => c.offsetWidth >= 1);
      r.classList.toggle('fp-hide', !used);
    }
    syncFormatIcons();
  }

  /* The list split button has two hit areas: the left one toggles bullets, the
     right one picks the glyph. The engine repaints its own icon only for the
     default case, so picking 方框 / 打勾 / 数字 left the left button showing the
     circle. Track the chosen style and repaint the main button from it. */
  let bulletStyle = 'dot';
  const BULLET_STYLE_BY_LABEL = [
    ['圆点', 'dot'], ['方框', 'square'], ['打勾', 'check'], ['数字', 'number'],
  ];

  function bulletMainButton() {
    const group = groupByLabel('段落');
    if (!group) return null;
    return [...group.querySelectorAll('.rb-split-wrap > button.rb-icon')]
      .find((b) => (b.getAttribute('aria-label') || '').startsWith('项目符号')) || null;
  }

  function paintBulletIcon() {
    const main = bulletMainButton();
    if (!main) return;
    const icon = BULLET_ICONS[bulletStyle] || BULLET_ICONS.dot;
    const current = main.querySelector('svg')?.getAttribute('data-fp-bullet');
    if (current === bulletStyle) return;
    main.innerHTML = icon.replace('<svg ', `<svg data-fp-bullet="${bulletStyle}" `);
  }

  function watchBulletMenu() {
    if (watchBulletMenu.done) return;
    watchBulletMenu.done = true;
    document.addEventListener('click', (event) => {
      const item = event.target instanceof Element ? event.target.closest('.list-quick-menu button') : null;
      if (!item) return;
      const text = (item.textContent || '').trim();
      const hit = BULLET_STYLE_BY_LABEL.find(([label]) => text.includes(label));
      if (!hit) return;
      bulletStyle = hit[1];
      setTimeout(paintBulletIcon, 60);
      setTimeout(paintBulletIcon, 320);
    }, true);
  }

  /* ============================================================ editor bridge
     FileMeow's bar adds a few commands the engine itself has no visible button
     for: superscript/subscript, strikethrough, clear formatting, format painter,
     header/footer editing and page setup. Everything is applied through the
     document editor (ProseMirror) / the page-setup React props, so it goes
     through the same model, undo history and save path as native commands. */
  const editorApi = () => window.__aidocs?.editor || null;
  const inHfMode = () => !!document.querySelector('.page-hf-editing');

  function ribbonButton(label) {
    const wanted = String(label);
    return [...document.querySelectorAll('.ribbon-body button')].find((b) => {
      const text = (b.textContent || '').trim();
      const tip = (b.getAttribute('data-tip') || b.getAttribute('title') || b.getAttribute('aria-label') || '').trim();
      return text === wanted || tip === wanted || tip.startsWith(wanted);
    }) || null;
  }

  /* write a docTextStyle attribute over the selection (or stored marks) while
     preserving every other run property the mark already carries */
  function mutateTextStyle(mutate) {
    const ed = editorApi();
    const markType = ed?.schema?.marks?.docTextStyle;
    if (!ed || !markType) return false;
    const { from, to } = ed.state.selection;
    const attrsFor = (existing) => {
      const base = existing ? { ...existing.attrs } : {};
      return mutate(base);
    };
    if (from === to) {
      const marks = ed.state.storedMarks || ed.state.selection.$from.marks();
      const existing = marks.find((m) => m.type === markType) || null;
      const attrs = attrsFor(existing);
      const next = marks.filter((m) => m.type !== markType);
      if (attrs !== null) next.push(markType.create(attrs));
      ed.view.dispatch(ed.state.tr.setStoredMarks(next));
      return true;
    }
    const tr = ed.state.tr;
    ed.state.doc.nodesBetween(from, to, (node, pos) => {
      if (!node.isText) return;
      const start = Math.max(pos, from);
      const end = Math.min(pos + node.nodeSize, to);
      if (start >= end) return;
      const existing = node.marks.find((m) => m.type === markType) || null;
      const attrs = attrsFor(existing);
      tr.removeMark(start, end, markType);
      if (attrs !== null) tr.addMark(start, end, markType.create(attrs));
    });
    ed.view.dispatch(tr);
    return true;
  }

  function currentVertAlign() {
    const ed = editorApi();
    if (!ed) return null;
    const marks = ed.state.storedMarks || ed.state.selection.$from.marks();
    return marks.find((m) => m.type.name === 'docTextStyle')?.attrs?.vertAlign || null;
  }

  function toggleVertAlign(kind) {
    const active = currentVertAlign() === kind;
    return mutateTextStyle((attrs) => {
      if (active) { delete attrs.vertAlign; return attrs; }
      return { ...attrs, vertAlign: kind };
    });
  }

  function hasMark(name) {
    const ed = editorApi();
    if (!ed) return false;
    const marks = ed.state.storedMarks || ed.state.selection.$from.marks();
    return marks.some((m) => m.type.name === name);
  }

  function toggleStrike() {
    const ed = editorApi();
    if (!ed) return false;
    ed.chain().focus().toggleMark('strike').run();
    return true;
  }

  function clearFormatting() {
    const ed = editorApi();
    if (!ed) return false;
    ed.chain().focus().unsetAllMarks().run();
    return true;
  }

  /* format painter: remember the character marks at the cursor and apply them
     to the next non-empty selection (Esc cancels) */
  let painterMarks = null;
  let painterHandler = null;
  let painterKeyHandler = null;
  let painterTimer = 0;

  function marksAtSelection() {
    const ed = editorApi();
    if (!ed) return [];
    const { from, to, $from } = ed.state.selection;
    if (from === to) return ($from.marks() || []).map((m) => m.toJSON());
    let found = null;
    ed.state.doc.nodesBetween(from, to, (node) => {
      if (found || !node.isText) return undefined;
      found = node.marks.map((m) => m.toJSON());
      return false;
    });
    return found || [];
  }

  function disarmFormatPainter() {
    const ed = editorApi();
    painterMarks = null;
    document.body.classList.remove('fp-painter-armed');
    clearTimeout(painterTimer);
    if (ed && painterHandler) { try { ed.off('selectionUpdate', painterHandler); } catch { /* ignore */ } }
    if (painterKeyHandler) { document.removeEventListener('keydown', painterKeyHandler, true); painterKeyHandler = null; }
    painterHandler = null;
  }

  function armFormatPainter() {
    const ed = editorApi();
    if (!ed) return false;
    const marks = marksAtSelection();
    if (!marks.length) {
      showHint('格式刷：请先把光标放在有格式的文字中');
      return false;
    }
    disarmFormatPainter();
    painterMarks = marks;
    document.body.classList.add('fp-painter-armed');
    showHint('格式刷已就绪：选中要应用格式的文字（Esc 取消）');
    painterHandler = ({ editor }) => {
      const { from, to } = editor.state.selection;
      if (from === to) return;
      clearTimeout(painterTimer);
      painterTimer = setTimeout(() => {
        const captured = painterMarks;
        if (!captured) return;
        const tr = editor.state.tr;
        tr.removeMark(from, to);
        for (const json of captured) {
          const type = editor.schema.marks[json.type];
          if (type) tr.addMark(from, to, type.create(json.attrs));
        }
        editor.view.dispatch(tr);
        disarmFormatPainter();
      }, 160);
    };
    ed.on('selectionUpdate', painterHandler);
    painterKeyHandler = (event) => {
      if (event.key !== 'Escape') return;
      disarmFormatPainter();
    };
    document.addEventListener('keydown', painterKeyHandler, true);
    return true;
  }

  let hintEl = null;
  let hintTimer = 0;
  function showHint(text) {
    if (!hintEl) {
      hintEl = document.createElement('div');
      hintEl.className = 'fp-hint';
      hintEl.style.cssText = 'position:fixed;left:50%;bottom:56px;transform:translateX(-50%);z-index:2147483003;padding:7px 14px;border-radius:999px;background:rgba(20,24,28,.92);color:#fff;font:12px/1 "Segoe UI","Microsoft YaHei",sans-serif;box-shadow:0 8px 22px rgba(0,0,0,.35);pointer-events:none;';
      document.body.appendChild(hintEl);
    }
    hintEl.textContent = text;
    hintEl.style.display = '';
    clearTimeout(hintTimer);
    hintTimer = setTimeout(() => { if (hintEl) hintEl.style.display = 'none'; }, 2600);
  }

  /* ============================================================ page setup
     The engine keeps the section (paper size, orientation, margins) in the app
     shell's React state; the toolbar component receives it as `section` and
     applies a whole replacement object through `onSection`. The earlier code
     looked for a `list/set/current` store that this engine build no longer
     exposes, so every paper command ended in "页面设置暂不可用". Walking the
     fiber tree for the component that owns `section` + `onSection` gives the
     same path the native 布局 tab uses, and it saves into <w:pgSz>/<w:pgMar>. */
  function findSectionProps() {
    const roots = [document.getElementById('root'), document.querySelector('.app'), document.body];
    for (const root of roots) {
      if (!root) continue;
      const key = Object.keys(root).find((k) => k.startsWith('__reactContainer') || k.startsWith('__reactFiber'));
      if (!key || !root[key]) continue;
      let found = null;
      const seen = new Set();
      const walk = (fiber, depth) => {
        if (!fiber || typeof fiber !== 'object' || seen.has(fiber) || depth > 90 || found) return;
        seen.add(fiber);
        for (const props of [fiber.memoizedProps, fiber.alternate && fiber.alternate.memoizedProps]) {
          if (props && typeof props === 'object' && props.section
            && typeof props.section.pageWidth === 'number' && typeof props.onSection === 'function') {
            found = props;
            return;
          }
        }
        walk(fiber.child, depth + 1);
        walk(fiber.sibling, depth + 1);
      };
      walk(root[key], 0);
      if (found) return found;
    }
    return null;
  }

  function currentSection() {
    const props = findSectionProps();
    if (!props) return null;
    const s = props.section;
    return {
      pageWidth: s.pageWidth,
      pageHeight: s.pageHeight,
      orientation: s.orientation,
      marginTop: s.marginTop,
      marginRight: s.marginRight,
      marginBottom: s.marginBottom,
      marginLeft: s.marginLeft,
    };
  }

  /** replace the section (the engine takes a complete object, like its own
      margins/paper dropdowns do) */
  function applySection(patch) {
    const props = findSectionProps();
    if (!props || !props.section) { showHint('页面设置暂不可用，请稍后重试'); return false; }
    const next = { ...props.section, ...patch };
    try {
      props.onSection(next);
    } catch (err) {
      showHint('页面设置失败：' + String((err && err.message) || err));
      return false;
    }
    return true;
  }

  const PAPER_SIZES = [
    ['A4', 11906, 16838],
    ['A3', 16838, 23811],
    ['A5', 8391, 11906],
    ['Letter', 12240, 15840],
    ['Legal', 12240, 20160],
  ];

  function applyMargins(top, bottom, left, right) {
    const ok = applySection({ marginTop: top, marginBottom: bottom, marginLeft: left, marginRight: right, marginTopFixed: undefined, marginBottomFixed: undefined });
    if (ok) showHint(`页边距：上 ${cm(top)} · 下 ${cm(bottom)} · 左 ${cm(left)} · 右 ${cm(right)}`);
    return ok;
  }

  /** 自定义: FileMeow's own four-field margin dialog. 页面设置 lives on the 插入
      tab, and the engine's margin dialog is owned by the 开始 band (it unmounts
      the moment the tab switches), so the dialog is built here and applies the
      same section object the presets apply — custom values save into <w:pgMar>
      through the very same onSection call. */
  function cmValue(twips) {
    return (twips / TWIPS_PER_CM).toFixed(2);
  }

  function buildMarginDialog() {
    const dlg = document.createElement('div');
    dlg.className = 'fp-margin-dlg';
    dlg.hidden = true;
    dlg.innerHTML = `
      <h4>自定义页边距</h4>
      <div class="fp-margin-grid">
        <label for="fp-m-top">上</label><input id="fp-m-top" data-m="top" type="number" step="0.01" min="0" max="50">
        <label for="fp-m-bottom">下</label><input id="fp-m-bottom" data-m="bottom" type="number" step="0.01" min="0" max="50">
        <label for="fp-m-left">左</label><input id="fp-m-left" data-m="left" type="number" step="0.01" min="0" max="50">
        <label for="fp-m-right">右</label><input id="fp-m-right" data-m="right" type="number" step="0.01" min="0" max="50">
        <span class="fp-margin-unit">单位：厘米</span>
      </div>
      <div class="fp-margin-actions">
        <button type="button" data-act="cancel">取消</button>
        <button type="button" class="ok" data-act="ok">确定</button>
      </div>`;
    dlg.addEventListener('click', (event) => {
      const btn = event.target instanceof Element ? event.target.closest('button') : null;
      if (!btn) return;
      event.preventDefault();
      event.stopPropagation();
      if (btn.dataset.act === 'ok') confirmMarginDialog();
      else closeMarginDialog();
    });
    dlg.addEventListener('keydown', (event) => {
      if (event.key === 'Enter') { event.preventDefault(); confirmMarginDialog(); }
      else if (event.key === 'Escape') { event.preventDefault(); closeMarginDialog(); }
    });
    document.body.appendChild(dlg);
    return dlg;
  }

  function positionMarginDialog() {
    if (!marginDlg || marginDlg.hidden) return;
    marginDlg.style.left = '0px';
    marginDlg.style.top = '0px';
    const rect = marginAnchor?.isConnected ? marginAnchor.getBoundingClientRect() : null;
    const anchor = rect && rect.width > 0 ? rect : null;
    const box = marginDlg.getBoundingClientRect();
    const left = clamp(anchor ? anchor.left : (window.innerWidth - box.width) / 2, 8, window.innerWidth - box.width - 8);
    const top = clamp(anchor ? anchor.bottom + 6 : 70, 36, window.innerHeight - box.height - 8);
    marginDlg.style.left = `${Math.round(left)}px`;
    marginDlg.style.top = `${Math.round(top)}px`;
  }

  function confirmMarginDialog() {
    if (!marginDlg) return;
    const keys = ['top', 'bottom', 'left', 'right'];
    const raw = keys.map((key) => marginDlg.querySelector(`[data-m="${key}"]`).value.trim());
    const values = raw.map((v) => Number.parseFloat(v));
    if (values.some((v) => !Number.isFinite(v) || v < 0 || v > 50)) {
      showHint('页边距请输入 0 到 50 厘米之间的数值');
      return;
    }
    // a field the user did not touch keeps its exact twips value: the shown cm
    // is rounded to 2 decimals, so re-deriving it would drift by a few twips
    const twips = keys.map((key, i) =>
      (marginShown?.[key] === raw[i] ? marginOriginal[key] : Math.round(values[i] * TWIPS_PER_CM)));
    const [top, bottom, left, right] = twips;
    closeMarginDialog();
    applyMargins(top, bottom, left, right);
  }

  function openCustomMargins() {
    const sec = currentSection();
    if (!sec) { showHint('页面设置暂不可用，请稍后重试'); return false; }
    closeMenu();
    closeParaPanel();
    if (!marginDlg) marginDlg = buildMarginDialog();
    marginOriginal = { top: sec.marginTop, bottom: sec.marginBottom, left: sec.marginLeft, right: sec.marginRight };
    marginShown = {};
    for (const [key, twips] of Object.entries(marginOriginal)) {
      const shown = cmValue(twips);
      marginShown[key] = shown;
      marginDlg.querySelector(`[data-m="${key}"]`).value = shown;
    }
    marginAnchor = pageWrap?.querySelector('.fp-page-btn') || null;
    marginDlg.hidden = false;
    marginOpen = true;
    positionMarginDialog();
    marginDlg.querySelector('[data-m="top"]')?.focus();
    guardPopup();
    return true;
  }

  function applyPaper(name, width, height) {
    const sec = currentSection();
    const landscape = sec?.orientation === 'landscape';
    const ok = applySection({
      pageWidth: landscape ? height : width,
      pageHeight: landscape ? width : height,
    });
    if (ok) showHint(`${name} · ${landscape ? '横向' : '纵向'} 已应用`);
    return ok;
  }

  function applyOrientation(orientation) {
    const sec = currentSection();
    if (!sec || sec.orientation === orientation) return true;
    const ok = applySection({ orientation, pageWidth: sec.pageHeight, pageHeight: sec.pageWidth });
    if (ok) showHint(orientation === 'landscape' ? '横向' : '纵向');
    return ok;
  }

  /** 页码: the native page-number dropdown (positions + 设置页码格式 + 移除页码)
      still exists in the 页码 group, hidden behind the 页面设置 block; clicking
      its button opens that panel inside the same group. */
  function openNativePageNumber() {
    const btn = [...document.querySelectorAll('.ribbon-body button.rb-big')]
      .find((b) => ((b.getAttribute('aria-label') || b.getAttribute('data-tip') || '').trim()) === '页码');
    if (!btn) { showHint('页码命令暂不可用'); return false; }
    setTimeout(() => { try { btn.click(); } catch { /* ignore */ } }, 40);
    return true;
  }

  /* ============================================================ header/footer */
  function findHfAccess() {
    if (window.__fpHfAccess) return window.__fpHfAccess;
    const roots = [document.getElementById('root'), document.querySelector('.app'), document.body];
    for (const root of roots) {
      if (!root) continue;
      const key = Object.keys(root).find((k) => k.startsWith('__reactContainer') || k.startsWith('__reactFiber'));
      if (!key || !root[key]) continue;
      let found = null;
      const seen = new Set();
      const walk = (fiber, depth) => {
        if (!fiber || typeof fiber !== 'object' || seen.has(fiber) || depth > 80 || found) return;
        seen.add(fiber);
        const props = fiber.memoizedProps;
        if (props && typeof props === 'object' && props.hfAccess
          && typeof props.hfAccess.read === 'function' && typeof props.hfAccess.set === 'function') {
          found = props.hfAccess;
          return;
        }
        walk(fiber.child, depth + 1);
        walk(fiber.sibling, depth + 1);
      };
      walk(root[key], 0);
      if (found) { window.__fpHfAccess = found; return found; }
    }
    return null;
  }

  function dblclickElement(el) {
    const rect = el.getBoundingClientRect();
    const opts = {
      bubbles: true, cancelable: true, view: window, button: 0,
      clientX: Math.round(rect.left + Math.min(24, rect.width / 2)),
      clientY: Math.round(rect.top + rect.height / 2),
    };
    el.dispatchEvent(new MouseEvent('mousedown', opts));
    el.dispatchEvent(new MouseEvent('mouseup', opts));
    el.dispatchEvent(new MouseEvent('click', opts));
    el.dispatchEvent(new MouseEvent('dblclick', opts));
  }

  function pickHfZone(kind) {
    const zones = [...document.querySelectorAll('.page-hf-' + kind)].filter((z) => z.getBoundingClientRect().height > 0);
    if (!zones.length) return null;
    const mid = window.innerHeight / 2;
    let best = null;
    for (const zone of zones) {
      const r = zone.getBoundingClientRect();
      const d = Math.abs((r.top + r.bottom) / 2 - mid);
      if (!best || d < best.d) best = { zone, d };
    }
    return best?.zone || null;
  }

  function openHeaderFooter(kind) {
    closeMenu();
    if (inHfMode()) {
      const target = ribbonButton(kind === 'footer' ? '转至页脚' : '页眉');
      target?.click();
      return !!target;
    }
    let zone = pickHfZone(kind === 'footer' ? 'footer' : 'header');
    if (!zone) {
      // The document has no header/footer part yet. Create an empty one through
      // the engine's header/footer access, then open it for editing (the same
      // double-click a page header area would do). A single space keeps the
      // part alive; the user can type over it.
      const hf = findHfAccess();
      if (hf && typeof hf.set === 'function') {
        try { hf.set(kind === 'footer' ? 'footer' : 'header', 'default', ' '); } catch { /* read-only */ }
        setTimeout(() => {
          const created = pickHfZone(kind === 'footer' ? 'footer' : 'header');
          if (created) {
            dblclickElement(created);
            if (kind === 'footer') setTimeout(() => ribbonButton('转至页脚')?.click(), 700);
          }
        }, 350);
        return true;
      }
      showHint('格式刷：请先把光标放在有格式的文字中');
      return false;
    }
    dblclickElement(zone);
    if (kind === 'footer') setTimeout(() => ribbonButton('转至页脚')?.click(), 700);
    return true;
  }

  function closeHeaderFooter() {
    closeMenu();
    const btn = document.querySelector('.hf-close') || ribbonButton('关闭页眉和页脚');
    btn?.click();
    return !!btn;
  }

  /* ============================================================ menus */
  let menuEl = null;
  let menuAnchor = null;

  function closeMenu() {
    if (menuEl) menuEl.hidden = true;
    if (menuAnchor) menuAnchor.classList.remove('is-open');
    menuAnchor = null;
  }

  /** items: [{label, hint?, checked?, run}] | '-' | {section: '…'} */
  function openMenu(anchor, items) {
    if (!anchor || !anchor.isConnected) return;
    if (menuAnchor === anchor && menuEl && !menuEl.hidden) { closeMenu(); return; }
    closeMenu();
    closeParaPanel();
    closeMarginDialog();
    if (!menuEl) {
      menuEl = document.createElement('div');
      menuEl.className = 'fp-menu';
      menuEl.hidden = true;
      document.body.appendChild(menuEl);
    }
    menuEl.innerHTML = '';
    for (const item of items) {
      if (item === '-') { menuEl.append(Object.assign(document.createElement('div'), { className: 'fp-menu-sep' })); continue; }
      if (item.section) {
        const label = document.createElement('div');
        label.className = 'fp-menu-label';
        label.textContent = item.section;
        menuEl.append(label);
        continue;
      }
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'fp-menu-item';
      const tick = document.createElement('span');
      tick.className = 'fp-mi-tick';
      tick.textContent = item.checked ? '✓' : '';
      btn.append(tick);
      const text = document.createElement('span');
      text.textContent = item.label;
      btn.append(text);
      if (item.hint) {
        const hint = document.createElement('span');
        hint.className = 'fp-mi-key';
        hint.textContent = item.hint;
        btn.append(hint);
      }
      btn.addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        closeMenu();
        try { item.run?.(); } catch (err) { console.warn('[filemeow] menu action failed', err); }
      });
      menuEl.append(btn);
    }
    menuEl.hidden = false;
    menuAnchor = anchor;
    anchor.classList.add('is-open');
    positionMenu();
    guardPopup();
  }

  /** keep an open menu glued to its (possibly just moved) anchor */
  function positionMenu() {
    if (!menuEl || menuEl.hidden || !menuAnchor) return;
    if (!menuAnchor.isConnected || menuAnchor.getBoundingClientRect().width < 1) { closeMenu(); return; }
    const rect = menuAnchor.getBoundingClientRect();
    const menuRect = menuEl.getBoundingClientRect();
    menuEl.style.left = `${Math.round(clamp(rect.left, 6, window.innerWidth - menuRect.width - 8))}px`;
    menuEl.style.top = `${Math.round(rect.bottom + 5)}px`;
  }

  /** a relayout moved the band: follow the anchor instead of closing the popup
      (closing on every stage change made the ⋯ menu flash shut while the user
      was already reaching for an item) */
  function refreshPopups() {
    if (menuAnchor) positionMenu();
    if (paraOpen && paraAnchor) positionParaPanel(paraAnchor);
    if (marginOpen) positionMarginDialog();
  }

  function nativeActive(prefix) {
    const btn = ribbonButton(prefix);
    return !!btn && (btn.classList.contains('active') || btn.getAttribute('aria-pressed') === 'true');
  }

  /* ⋯ menu: exactly the commands that are folded right now, in their band
     order, so the menu always matches what the user is missing. 上标 and 下标
     are one control and fold as one step, so the pair shows up together;
     项目符号 and 段落 both open the paragraph panel. */
  const FMT_MENU_ROWS = [
    { id: 'bold', label: '粗体', hint: 'Ctrl+B', isOn: () => nativeActive('加粗'), run: () => ribbonButton('加粗')?.click() },
    { id: 'italic', label: '斜体', hint: 'Ctrl+I', isOn: () => nativeActive('倾斜'), run: () => ribbonButton('倾斜')?.click() },
    { id: 'underline', label: '下划线', hint: 'Ctrl+U', isOn: () => nativeActive('下划线'), run: () => ribbonButton('下划线')?.click() },
    { id: 'strike', label: '删除线', hint: 'Ctrl+5', isOn: () => hasMark('strike'), run: toggleStrike },
    { id: 'painter', label: '格式刷', hint: 'Ctrl+Shift+C', isOn: () => document.body.classList.contains('fp-painter-armed'), run: armFormatPainter },
    { id: 'eraser', label: '清除格式', hint: 'Ctrl+Space', run: clearFormatting },
  ];

  const isFolded = (id) => {
    const unit = UNITS.find((u) => u.id === id);
    const els = unit ? unitEls(unit) : [];
    return !els.length || els.every((el) => el.classList.contains('fp-collapsed'));
  };

  function formatMenuItems() {
    const items = FMT_MENU_ROWS
      .filter((row) => isFolded(row.id))
      .map((row) => ({ label: row.label, hint: row.hint, checked: row.isOn ? !!row.isOn() : false, run: row.run }));
    if (isFolded('bullets') || isFolded('para')) {
      items.push('-', { label: '段落…', hint: '对齐 / 行距', run: () => openParaPanel(moreBtn) });
    }
    if (isFolded('valign')) {
      items.push({ label: '上标', hint: 'Ctrl+Shift+=', checked: currentVertAlign() === 'superscript', run: () => toggleVertAlign('superscript') });
      items.push({ label: '下标', hint: 'Ctrl+=', checked: currentVertAlign() === 'subscript', run: () => toggleVertAlign('subscript') });
    }
    return items;
  }

  /* 插入 → 页面设置: 页边距 / 页码 / 页眉 / 页脚 / 纸张大小 / 纸张方向 in one menu */
  const cm = (twips) => `${(twips / TWIPS_PER_CM).toFixed(2).replace(/0$/, '')}cm`;

  const MARGIN_PRESETS = [
    ['普通', 1440, 1440, 1440, 1440],
    ['窄', 720, 720, 720, 720],
    ['适中', 1440, 1440, 1080, 1080],
    ['宽', 1440, 1440, 2880, 2880],
  ];

  function pageSetupMenuItems() {
    const sec = currentSection();
    const landscape = sec?.orientation === 'landscape';
    const items = [{ section: '页边距' }];
    for (const [label, top, bottom, left, right] of MARGIN_PRESETS) {
      items.push({
        label,
        hint: `上下 ${cm(top)} · 左右 ${cm(left)}`,
        checked: !!sec && sec.marginTop === top && sec.marginBottom === bottom && sec.marginLeft === left && sec.marginRight === right,
        run: () => applyMargins(top, bottom, left, right),
      });
    }
    const customMargins = !!sec && !MARGIN_PRESETS.some(([, top, bottom, left, right]) =>
      sec.marginTop === top && sec.marginBottom === bottom && sec.marginLeft === left && sec.marginRight === right);
    items.push({ label: '自定义', hint: '上 / 下 / 左 / 右', checked: customMargins, run: openCustomMargins });
    items.push('-', { label: '页码', hint: '插入 / 移除', run: openNativePageNumber });
    items.push({ label: '编辑页眉', run: () => openHeaderFooter('header') });
    items.push({ label: '编辑页脚', run: () => openHeaderFooter('footer') });
    if (inHfMode()) items.push({ label: '关闭页眉页脚', run: closeHeaderFooter });
    items.push('-', { section: '纸张大小' });
    for (const [name, w, h] of PAPER_SIZES) {
      const width = landscape ? h : w;
      const height = landscape ? w : h;
      items.push({
        label: name,
        checked: !!sec && sec.pageWidth === width && sec.pageHeight === height,
        run: () => applyPaper(name, w, h),
      });
    }
    items.push('-', { section: '纸张方向' });
    items.push({ label: '纵向', checked: !landscape, run: () => applyOrientation('portrait') });
    items.push({ label: '横向', checked: !!landscape, run: () => applyOrientation('landscape') });
    return items;
  }

  /** the tab's group label (aria or the label element) */
  const groupLabelOf = (group) => (group.getAttribute('aria-label') || group.querySelector('.ribbon-group-label')?.textContent || '').trim();

  /** merged 引用与导航 dropdown inside the native 链接 group */
  function groupByLabel(label) {
    return [...document.querySelectorAll('.ribbon-body .ribbon-group')].find((g) => groupLabelOf(g) === label) || null;
  }

  /* ---- the 插入 tab's own ⋯ -------------------------------------------- */
  function ensureInsertMore() {
    const body = document.querySelector('.ribbon-body');
    if (!body) return null;
    let btn = body.querySelector('.fp-ellipsis-insert');
    if (!btn) {
      btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'fp-ellipsis fp-ellipsis-insert';
      btn.title = '更多插入命令';
      btn.setAttribute('aria-label', '更多插入命令');
      btn.innerHTML = '<span class="fp-dots"><i></i><i></i><i></i></span>';
      btn.addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        openMenu(btn, insertMenuItems());
      });
    }
    if (btn.parentElement !== body || body.lastElementChild !== btn) body.appendChild(btn);
    insertMore = btn;
    return btn;
  }

  /** everything the folded 插入 groups hold, as plain menu rows */
  function insertMenuItems() {
    const items = [];
    for (const unit of INSERT_UNITS) {
      const group = unit.get();
      if (!group || !group.classList.contains('fp-collapsed')) continue;
      const label = groupLabelOf(group);
      if (items.length) items.push('-');
      if (label === '链接') {
        items.push({ section: '引用与导航' });
        items.push({ label: '超链接', hint: 'Ctrl+K', run: () => ribbonButton('插入超链接')?.click() });
        items.push({ label: '书签', run: () => ribbonButton('书签')?.click() });
        items.push({ label: '交叉引用', run: () => ribbonButton('交叉引用')?.click() });
        continue;
      }
      if (label === '页码') {
        for (const item of pageSetupMenuItems()) items.push(item);
        continue;
      }
      items.push({ section: label });
      for (const button of group.querySelectorAll('button')) {
        const tip = (button.getAttribute('data-tip') || button.getAttribute('aria-label') || '').trim();
        if (!tip || /^插入形状/.test(tip)) continue;
        const short = tip.split(/[（(:：]/)[0].trim().slice(0, 14) || tip;
        items.push({ label: short, run: () => button.click() });
      }
    }
    if (!items.length) items.push({ label: '没有可折叠的命令', run: () => {} });
    return items;
  }

  /** 引用与导航: one chain-link button (the Slides 链接 glyph) replacing
      the native 链接 / 书签 / 交叉引用 column */
  let refWrap = null;
  function ensureRefControl() {
    const items = groupByLabel('链接')?.querySelector('.ribbon-group-items');
    if (!items) { refWrap = null; return; }
    let wrap = items.querySelector('.fp-ref-wrap');
    if (!wrap) {
      wrap = document.createElement('span');
      wrap.className = 'fp-ref-wrap';
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'fp-ref-btn';
      btn.title = '引用与导航';
      btn.setAttribute('aria-label', '引用与导航');
      btn.innerHTML = REF_ICON;
      btn.addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        btn.classList.add('is-open');
        openMenu(btn, [
          { label: '超链接', hint: 'Ctrl+K', run: () => ribbonButton('插入超链接')?.click() },
          { label: '书签', run: () => ribbonButton('书签')?.click() },
          { label: '交叉引用', run: () => ribbonButton('交叉引用')?.click() },
        ]);
      });
      wrap.append(btn);
      items.appendChild(wrap);
    }
    refWrap = wrap;
    document.body.classList.add('fp-ref-ready');
  }

  /** 插入 → 页面设置: one block with a sheet-of-paper + gear icon that holds
      页边距 / 页码 / 页眉 / 页脚 / 纸张大小 / 纸张方向. It replaces the 页码
      button (the native one stays in the DOM behind it, so its own dropdown
      still opens from the 页码 row of the menu). */
  function ensurePageSetupBlock() {
    const items = groupByLabel('页码')?.querySelector('.ribbon-group-items');
    if (!items) { pageWrap = null; return; }
    let wrap = items.querySelector('.fp-page-wrap');
    if (!wrap) {
      wrap = document.createElement('span');
      wrap.className = 'fp-page-wrap';
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'fp-page-btn';
      btn.title = '页面设置：页边距、页码、页眉页脚、纸张大小与方向';
      btn.setAttribute('aria-label', '页面设置');
      btn.setAttribute('aria-haspopup', 'menu');
      btn.innerHTML = PAGE_SETUP_ICON;
      btn.addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        openMenu(btn, pageSetupMenuItems());
      });
      wrap.append(btn);
    }
    // our button first, the native (collapsed) 页码 wrap right after it, so the
    // native page-number dropdown opens under this block
    if (items.firstElementChild !== wrap) items.insertBefore(wrap, items.firstElementChild);
    pageWrap = wrap;
  }

  function syncFormatIcons() {
    const vert = currentVertAlign();
    const strike = hasMark('strike');
    const painter = document.body.classList.contains('fp-painter-armed');
    for (const btn of document.querySelectorAll('.ribbon-body .fp-fmt-ico')) {
      let on = false;
      if (btn.dataset.fpFmt === 'sup') on = vert === 'superscript';
      else if (btn.dataset.fpFmt === 'sub') on = vert === 'subscript';
      else if (btn.dataset.fpFmt === 'strike') on = strike;
      else if (btn.dataset.fpFmt === 'painter') on = painter;
      btn.classList.toggle('on', on);
    }
  }

  /* ============================================================ responsive band
     The band keeps the engine's native sizes; when the window gets narrow it
     sheds commands right to left — 上标/下标 leave as one pair. The ladder is
     exactly the order the row shows:
       上标+下标 → 段落 → 项目符号 → 清除格式 → 格式刷 → 删除线 → 下划线 → 斜体 → 粗体
     and what is left at the narrowest width is 字体 字号 颜色 高亮 ⋯. Folding is
     an inhale (the command snaps into the ⋯ from the last third of its old
     spiral), unfolding is a bubble (it springs back out), and the commands that
     stay are FLIP-animated so the band closes behind the ghost. */
  let stage = -1;
  let layoutAvail = 0;
  let layoutTimer = 0;
  let layoutFree = 0;
  let quietUntil = 0;
  let bandWait = 0;
  /* px of slack required before a folded command is allowed back out, so a
     window dragged to the exact threshold does not flicker between two stages */
  const UNFOLD_SLACK = 12;

  /* ---- what folds, in which order --------------------------------------- */
  const fmtEl = (key) => document.querySelector(`.ribbon-body .fp-fmt-ico[data-fp-fmt="${key}"]`) || null;
  const nativeFmtBtn = (label) => [...document.querySelectorAll('.ribbon-body button.rb-icon')]
    .find((b) => (b.getAttribute('aria-label') || b.getAttribute('data-tip') || '').startsWith(label)) || null;
  const paraGroup = () => groupByLabel('段落');
  function splitIn(group, label) {
    if (!group) return null;
    return [...group.querySelectorAll('.rb-split-wrap')].find((w) => {
      const b = w.querySelector('button');
      return b && ((b.getAttribute('aria-label') || b.getAttribute('data-tip') || '').startsWith(label));
    }) || null;
  }

  /* the fold ladder (right → left). 上标/下标 are the two halves of one control:
     they leave the band together and come back together, so the row can never
     show just one of them (x² already swallowed by the ⋯ while x₂ still stands
     there). 段落 and 项目符号 fold separately, and 清除格式 folds right after the
     格式刷 it sits beside. */
  const UNITS = [
    { id: 'valign', els: () => [fmtEl('sup'), fmtEl('sub')] },
    { id: 'para', get: () => paraWrap },
    { id: 'bullets', get: () => splitIn(paraGroup(), '项目符号') },
    { id: 'eraser', get: () => fmtEl('eraser') },
    { id: 'painter', get: () => fmtEl('painter') },
    { id: 'strike', get: () => fmtEl('strike') },
    { id: 'underline', get: () => nativeFmtBtn('下划线') },
    { id: 'italic', get: () => nativeFmtBtn('倾斜') },
    { id: 'bold', get: () => nativeFmtBtn('加粗') },
  ];
  const MAX_STAGE = UNITS.length;
  /* a ladder step owns every element of one control: most controls are a single
     button, 上标/下标 is a pair, and the 插入 ladder's steps are whole groups */
  const unitEls = (unit) => (unit.els ? unit.els().filter(Boolean) : [unit.get()].filter(Boolean));
  /* the 插入 tab has no font group, so its own commands fold the same way: whole
     groups disappear from the right end into the ⋯ and their buttons move into
     the ellipsis menu one group per step */
  const INSERT_GROUPS = ['符号', '页码', '批注', '链接', '插图', '表格', '页面'];
  const INSERT_UNITS = INSERT_GROUPS.map((label) => ({ id: 'g-' + label, group: label, get: () => groupByLabel(label) }));

  /* the active tab decides the model; read it from FileMeow's own tab strip so
     the answer is right the instant a tab is clicked (the native band and the
     插入 groups are re-rendered a moment later) */
  const insertMode = () => {
    const own = document.querySelector('#fp-office-bar .fp-tab.on');
    if (own) return own.dataset.fpTab === '插入';
    return (document.querySelector('.ribbon-tabs > button.active')?.textContent || '').trim() === '插入';
  };
  const units = () => (insertMode() ? INSERT_UNITS : UNITS);
  const maxStage = () => (insertMode() ? INSERT_UNITS.length : MAX_STAGE);
  const foldCount = (n) => Math.min(n, maxStage());

  const paraBtnEl = () => paraWrap?.querySelector('.fp-para-btn') || null;
  const ellipsisEl = () => (moreBtn && moreBtn.isConnected ? moreBtn : null);
  let insertMore = null;
  const insertMoreEl = () => {
    if (!insertMore || !insertMore.isConnected) insertMore = ensureInsertMore();
    return insertMore;
  };

  function applyStageClasses(n) {
    const count = foldCount(n);
    const list = units();
    for (let i = 0; i < list.length; i++) {
      for (const el of unitEls(list[i])) {
        if (el.classList.contains('fp-flying')) continue;
        el.classList.toggle('fp-collapsed', i < count);
      }
    }
    document.body.classList.toggle('fp-has-ellipsis', !insertMode() && n >= 1);
    document.body.classList.toggle('fp-insert-more', insertMode() && n >= 1);
    document.body.dataset.fpStage = String(n);
  }

  /* ---- motion -----------------------------------------------------------
     The research on wesjones/overflow (three-state items) and animate-ui
     (spring params) points at one rule: commit the layout first, then animate
     transform/opacity only. So a folding command is lifted out of the flow with
     position:fixed (it keeps its painted spot and the band closes behind it),
     then it is inhaled into the sink with a small anticipation, a spiral and a
     blur; unfolding plays the same thing backwards with a spring overshoot. */
  const SPRING_POP = 'linear(0, 0.012 1.6%, 0.044 3.1%, 0.093 4.7%, 0.154 6.2%, 0.61 15.6%, 0.747 18.8%, 0.862 21.9%, 0.952 25%, 1.018 28.1%, 1.061 31.2%, 1.092 35.9%, 1.086 43.8%, 0.992 71.9%, 1)';
  const SPRING_SOFT = 'linear(0, 0.011 1.6%, 0.042 3.1%, 0.087 4.7%, 0.207 7.8%, 0.55 15.6%, 0.671 18.8%, 0.773 21.9%, 0.856 25%, 0.92 28.1%, 0.984 32.8%, 1.026 39.1%, 1)';
  const HAS_LINEAR = typeof CSS !== 'undefined' && !!CSS.supports && CSS.supports('animation-timing-function', 'linear(0, 1)');
  const POP_EASE = HAS_LINEAR ? SPRING_POP : 'cubic-bezier(.34,1.56,.64,1)';
  const SOFT_EASE = HAS_LINEAR ? SPRING_SOFT : 'cubic-bezier(.25,.8,.35,1)';
  const calmMotion = () => !!(window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches);
  /* bumped whenever a resize cancels the motion in flight: a cancelled inhale
     must not run its completion (it would re-hide a command the new stage has
     already brought back) */
  let motionGen = 0;

  /* the point a fold aims at. Only a *visible* sink may be used: a detached
     anchor, or the hidden paragraph button, reports a 0x0 box at (0,0), and the
     FileMeow bar sits at the far left of the window -- aiming a ghost at either
     makes it spiral across the whole command row ("icons flash to the front"
     while the window is being narrowed). When the sink is momentarily missing
     the fallback is the visible end of the band, which is where the ⋯ lives. */
  function holeRect() {
    const visible = (el) => {
      if (!el || !el.isConnected) return null;
      const rect = el.getBoundingClientRect();
      return rect.width > 0 && rect.height > 0 ? rect : null;
    };
    const hole = visible(insertMode() ? insertMoreEl() : ellipsisEl());
    if (hole) return hole;
    const btn = visible(paraBtnEl());
    if (btn) return btn;
    const band = document.querySelector('.ribbon-body');
    const rect = band ? band.getBoundingClientRect() : null;
    if (!rect) return { left: 0, top: 0, width: 0, height: 0 };
    const w = 28;
    const h = 30;
    return {
      left: Math.max(rect.left, rect.right - w - 1),
      top: rect.top + (rect.height - h) / 2,
      width: w,
      height: h,
    };
  }

  /* A 插入 group is a whole block (two or three buttons). Folding it as one wide
     ghost made it whip upward around the ⋯ while the 开始 tab folded a single
     28px icon at a time, so the two tabs did not read alike. A group therefore
     folds as its individual visible buttons: exact clones are parked at the same
     screen spot (inside .ribbon-body, so every engine rule still applies) and
     each one is inhaled on its own, while the group's space collapses at once. */
  function leafPieces(el) {
    if (!el || !el.classList || !el.classList.contains('ribbon-group')) return [el];
    const items = el.querySelector('.ribbon-group-items');
    if (!items) return [el];
    return [...items.children].filter((child) => {
      const rect = child.getBoundingClientRect();
      return rect.width >= 2 && rect.height >= 2;
    });
  }

  function makeGhost(leaf, rect) {
    const band = document.querySelector('.ribbon-body');
    if (!band) return null;
    const ghost = leaf.cloneNode(true);
    ghost.classList.add('fp-ghost');
    ghost.setAttribute('aria-hidden', 'true');
    ghost.removeAttribute('id');
    for (const node of ghost.querySelectorAll('[id]')) node.removeAttribute('id');
    ghost.style.cssText = `position:fixed;left:${rect.left}px;top:${rect.top}px;width:${rect.width}px;height:${rect.height}px;margin:0;box-sizing:border-box;z-index:2147483003;pointer-events:none;`;
    band.appendChild(ghost);
    return ghost;
  }

  /* a wide ghost still rotates around an origin that sits far away; keep the
     swing proportional to the icon size so a 100px block does not arc across
     the whole command row */
  function swing(width, base) {
    return -Math.min(Math.abs(base), (Math.abs(base) * 30) / Math.max(30, width || 30));
  }

  /* The inhale only plays the *tail* of the old spiral: the anticipation pop and
     the first two thirds of the shrink are gone, so a command that folds while
     its neighbours are already moving does not linger in the band and bundle up
     with them. The element starts at the pose the old animation had at ~66% and
     lands in the ⋯ in ~100ms. */
  function inhale(el, at, hole, delay, done) {
    const gen = motionGen;
    const ox = hole.left + hole.width / 2 - at.left;
    const oy = hole.top + hole.height / 2 - at.top;
    const rot = swing(at.width, 34);
    const rot2 = swing(at.width, 55);
    el.style.transformOrigin = `${ox}px ${oy}px`;
    const anim = trackAnim(el.animate([
      { transform: `scale(.42) rotate(${rot}deg)`, opacity: .55, filter: 'blur(1.2px)', offset: 0, easing: 'cubic-bezier(.55,0,.85,.35)' },
      { transform: `scale(.05) rotate(${rot2}deg)`, opacity: 0, filter: 'blur(2.5px)', offset: 1 },
    ], { duration: 110, delay, fill: 'forwards' }));
    const finish = () => {
      try { anim.cancel(); } catch { /* ignore */ }
      el.style.transformOrigin = '';
      if (gen === motionGen) done?.();
    };
    anim.finished.then(finish, finish);
  }

  function bubble(el, hole, delay, done) {
    const gen = motionGen;
    const at = el.getBoundingClientRect();
    const ox = hole.left + hole.width / 2 - at.left;
    const oy = hole.top + hole.height / 2 - at.top;
    const rot = swing(at.width, 42);
    el.style.transformOrigin = `${ox}px ${oy}px`;
    const move = trackAnim(el.animate([
      { transform: `scale(.06) rotate(${rot}deg)` },
      { transform: 'scale(1) rotate(0deg)' },
    ], { duration: 340, delay, easing: POP_EASE, fill: 'backwards' }));
    const fade = trackAnim(el.animate([
      { opacity: 0, filter: 'blur(2px)' },
      { opacity: 1, filter: 'blur(0px)' },
    ], { duration: 200, delay, easing: 'cubic-bezier(.2,.8,.3,1)', fill: 'backwards' }));
    const finish = () => {
      try { move.cancel(); } catch { /* ignore */ }
      try { fade.cancel(); } catch { /* ignore */ }
      el.style.transformOrigin = '';
      if (gen === motionGen) done?.();
    };
    move.finished.then(finish, finish);
  }

  /* every animation the stage machinery starts is registered here. A resize can
     land in the middle of a fold or unfold; measuring the band while those
     transforms are still running reads back their animated positions as if they
     were real, and the next fold then starts from the wrong spot. */
  const stageAnims = new Set();
  function trackAnim(anim) {
    if (!anim) return anim;
    stageAnims.add(anim);
    const drop = () => stageAnims.delete(anim);
    anim.finished.then(drop, drop);
    return anim;
  }

  function settleMotion() {
    motionGen += 1;
    for (const anim of [...stageAnims]) { try { anim.cancel(); } catch { /* ignore */ } }
    stageAnims.clear();
    for (const el of document.querySelectorAll('.ribbon-body .fp-flying')) {
      for (const anim of el.getAnimations()) { try { anim.cancel(); } catch { /* ignore */ } }
      el.classList.remove('fp-flying');
      el.style.transformOrigin = '';
      el.style.left = el.style.top = el.style.width = el.style.height = '';
      el.classList.add('fp-collapsed');
    }
    // group folds animate clones: a cancelled fold must not leave one behind,
    // nor leave the real group invisible
    for (const ghost of document.querySelectorAll('.ribbon-body .fp-ghost')) {
      for (const anim of ghost.getAnimations()) { try { anim.cancel(); } catch { /* ignore */ } }
      ghost.remove();
    }
    for (const el of document.querySelectorAll('.ribbon-body .fp-ghosted')) el.classList.remove('fp-ghosted');
    // a cancelled inhale/bubble leaves its origin behind: it is inert, but the
    // next lift should start from a clean element
    for (const el of document.querySelectorAll('.ribbon-body [style*="transform-origin"]')) {
      el.style.transformOrigin = '';
    }
  }

  function pulseHole() {
    const hole = ellipsisEl();
    if (!hole || !hole.getBoundingClientRect().width) return;
    hole.classList.remove('fp-pulse');
    void hole.offsetWidth;
    hole.classList.add('fp-pulse');
    setTimeout(() => hole.classList.remove('fp-pulse'), 460);
  }

  /** the elements whose horizontal move is FLIP-animated during a stage change */
  function flipTargets() {
    const out = new Set();
    for (const group of document.querySelectorAll('.ribbon-body .ribbon-group')) out.add(group);
    if (fmtWrap?.parentElement) for (const child of fmtWrap.parentElement.children) out.add(child);
    const group = paraGroup();
    if (group) for (const child of group.querySelectorAll('.ribbon-group-items > *')) out.add(child);
    if (insertMode() && insertMore?.isConnected) out.add(insertMore);
    return [...out];
  }

  function flipNeighbours(before) {
    /* A fixed-position ghost is only fixed to the viewport while none of its
       ancestors is transformed: one FLIP translate on `.fp-fmt-icons` or on a
       `.ribbon-group` re-parents the ghost into that box, and it gets painted
       at (ancestor + its viewport coordinates) -- usually right out of the
       window. Never animate an element that is holding a ghost. */
    const ghosts = [...document.querySelectorAll('.ribbon-body .fp-flying')];
    const holdsGhost = (el) => ghosts.some((ghost) => el !== ghost && el.contains(ghost));
    const deltas = new Map();
    for (const [el, rect] of before) {
      if (!el.isConnected) continue;
      if (holdsGhost(el)) continue;
      if (el.classList.contains('fp-flying')) continue;
      // a command that was hidden when the "before" snapshot was taken (the ⋯
      // only exists from stage 1 on) has a 0x0 rect: FLIP would slide it in all
      // the way from the left edge of the window
      if (rect.width < 1 || rect.height < 1) continue;
      deltas.set(el, rect.left - el.getBoundingClientRect().left);
    }
    const moved = [...deltas].filter(([, dx]) => Math.abs(dx) >= .5).map(([el]) => el);
    for (const [el, dx] of deltas) {
      if (Math.abs(dx) < .5) continue;
      if (moved.some((other) => other !== el && other.contains(el))) continue;
      trackAnim(el.animate([{ transform: `translateX(${dx}px)` }, { transform: 'translateX(0)' }],
        { duration: 230, easing: SOFT_EASE, fill: 'none' }));
    }
  }

  /** fold/unfold to `next` stage, animating the difference from the current one */
  function applyStage(next, prev, instant) {
    const noAnim = instant || calmMotion();
    const count = foldCount(next);
    const list = units();
    const hiding = [];
    const showing = [];
    for (let i = 0; i < list.length; i++) {
      for (const el of unitEls(list[i])) {
        const hidden = el.classList.contains('fp-collapsed');
        if (!hidden && i < count) hiding.push(el);
        else if (hidden && i >= count) showing.push(el);
      }
    }
    const targets = noAnim ? [] : flipTargets().filter((el) =>
      !hiding.includes(el) && !showing.includes(el) && !hiding.some((hidden) => el.contains(hidden)));
    const before = new Map();
    if (!noAnim) for (const el of targets) before.set(el, el.getBoundingClientRect());
    const spots = new Map();
    const ghosts = new Map();
    if (!noAnim) {
      for (const el of hiding) {
        // a group folds its individual buttons (clones below); a single command
        // is lifted in place exactly as before
        if (el.classList.contains('ribbon-group')) {
          const pieces = leafPieces(el).map((leaf) => ({ leaf, rect: leaf.getBoundingClientRect() }))
            .filter((piece) => piece.rect.width && piece.rect.height);
          if (pieces.length) { spots.set(el, pieces); continue; }
        }
        const rect = el.getBoundingClientRect();
        if (!rect.width) continue;
        spots.set(el, rect);
        el.classList.add('fp-flying');
        el.style.left = `${rect.left}px`;
        el.style.top = `${rect.top}px`;
        el.style.width = `${rect.width}px`;
        el.style.height = `${rect.height}px`;
      }
      for (const el of hiding) {
        const pieces = spots.get(el);
        if (!Array.isArray(pieces)) continue;
        const made = pieces.map(({ leaf, rect }) => ({ ghost: makeGhost(leaf, rect), rect })).filter((x) => x.ghost);
        if (made.length) ghosts.set(el, made);
      }
    }
    for (let i = 0; i < list.length; i++) {
      for (const el of unitEls(list[i])) {
        if (el.classList.contains('fp-flying')) continue;
        el.classList.toggle('fp-collapsed', i < count);
      }
    }
    stage = next;
    document.body.classList.toggle('fp-has-ellipsis', !insertMode() && next >= 1);
    document.body.classList.toggle('fp-insert-more', insertMode() && next >= 1);
    document.body.dataset.fpStage = String(next);
    if (paraOpen && paraAnchor && !paraAnchor.isConnected) closeParaPanel();
    if (noAnim) return;
    const hole = holeRect();
    hiding.forEach((el, i) => {
      const clones = ghosts.get(el);
      if (clones) {
        // one button at a time, with the same rhythm the 开始 tab uses
        clones.forEach(({ ghost }, j) => {
          inhale(ghost, ghost.getBoundingClientRect(), hole, i * 18 + j * 14, () => ghost.remove());
        });
        return;
      }
      inhale(el, spots.get(el) || el.getBoundingClientRect(), hole, i * 18, () => {
        el.classList.remove('fp-flying');
        el.style.left = el.style.top = el.style.width = el.style.height = '';
        el.classList.add('fp-collapsed');
      });
    });
    showing.forEach((el, i) => {
      const delay = Math.max(0, showing.length - 1 - i) * 28;
      if (el.classList.contains('ribbon-group')) {
        const pieces = leafPieces(el).map((leaf) => ({ leaf, rect: leaf.getBoundingClientRect() }))
          .filter((piece) => piece.rect.width && piece.rect.height);
        if (pieces.length) {
          const made = pieces.map(({ leaf, rect }) => makeGhost(leaf, rect)).filter(Boolean);
          if (made.length) {
            // hide the real buttons for the duration of the bubble, or the group
            // would appear instantly underneath its own ghosts
            el.classList.add('fp-ghosted');
            let left = made.length;
            const finish = () => {
              if (left > 0 && --left === 0) el.classList.remove('fp-ghosted');
            };
            made.forEach((ghost, j) => bubble(ghost, hole, delay + j * 20, () => { ghost.remove(); finish(); }));
            return;
          }
        }
      }
      bubble(el, hole, delay);
    });
    flipNeighbours(before);
    if (hiding.length) pulseHole();
  }

  /** width of the visible native command content (independent of the scroll
      container and of the groups that a folding stage has hidden) */
  function nativeWidth() {
    let left = Infinity;
    let right = -Infinity;
    for (const group of document.querySelectorAll('.ribbon-body .ribbon-group')) {
      const rect = group.getBoundingClientRect();
      if (rect.width < 1) continue;
      left = Math.min(left, rect.left);
      right = Math.max(right, rect.right);
    }
    // the 插入 tab's ⋯ is a direct child of the band, not a group: it still
    // takes room, so the measurement has to include it or the last group would
    // be clipped behind it
    const insertEllipsis = document.querySelector('.ribbon-body > .fp-ellipsis-insert');
    if (insertEllipsis) {
      const rect = insertEllipsis.getBoundingClientRect();
      if (rect.width >= 1) {
        left = Math.min(left, rect.left);
        right = Math.max(right, rect.right);
      }
    }
    return right > left ? Math.round(right - left) : 0;
  }

  /* Resizing used to debounce every relayout by 110ms, so a slow drag from a
     narrow window left the band fully folded until the mouse was released --
     the icons only "jumped out" after the drag. The resize path now throttles
     instead: the first frame lays out at once and the rest follow every ~80ms,
     so the ladder walks with the window edge. */
  let layoutAt = 0;
  function scheduleLayout(force, live) {
    const run = () => {
      layoutTimer = 0;
      layoutAt = nowMs();
      try { relayout(force); } catch (err) { window.__fpLayoutError = String((err && err.stack) || err); }
    };
    if (live) {
      const wait = Math.max(0, 80 - (nowMs() - layoutAt));
      if (layoutTimer && wait > 0) return;
      clearTimeout(layoutTimer);
      layoutTimer = setTimeout(run, wait);
      return;
    }
    clearTimeout(layoutTimer);
    layoutTimer = setTimeout(run, force ? 0 : 110);
  }

  function relayout(force) {
    const bar = barEl();
    const body = document.querySelector('.ribbon-body');
    if (!bar || !body) return;
    if (pictureMode()) {
      // the picture band is the engine's own re-flowed band: the 开始/插入
      // ladder does not own it, and measuring it would fold commands that are
      // not there
      settleMotion();
      syncChrome();
      return;
    }
    /* the click on a tab and the re-render of the band are two different
       moments: measuring in between would size the new model against the old
       tab's DOM (all groups missing → a bogus stage 0). Wait for the band that
       belongs to the active tab, then measure. */
    const startBand = !!body.querySelector('.rb-select.rb-font-family');
    if (startBand === insertMode()) {
      if (bandWait++ < 25) scheduleLayout();
      return;
    }
    bandWait = 0;
    const avail = window.innerWidth;
    const firstRun = stage < 0;
    /* a tab switch lands on the state that already fits: replaying the fold
       animation there would animate commands that were never visible */
    const quiet = firstRun || nowMs() < quietUntil;
    layoutAvail = avail;
    // the tight packing changes the band width, so it has to be decided before
    // anything is measured
    document.body.classList.toggle('fp-tight', avail < 640);
    // a command still in flight must not take part in the measurement, and a
    // stale transform would be read back as a real position
    settleMotion();
    if (insertMode()) ensureInsertMore();
    // a re-render can drop the injected anchors for a moment; measuring then
    // would fold into nothing (the ghost would streak to the left of the band)
    if (!insertMode() && (!moreBtn || !moreBtn.isConnected || !paraWrap || !paraWrap.isConnected)) {
      ensureBand();
      if (!moreBtn || !moreBtn.isConnected || !paraWrap || !paraWrap.isConnected) {
        if (bandWait++ < 25) scheduleLayout();
        return;
      }
    }
    document.body.classList.add('fp-measuring');
    const freeNow = () => avail - Math.ceil(bar.getBoundingClientRect().width) - 2;
    const max = maxStage();
    const widths = [];
    let target = max;
    try {
      for (let n = 0; n <= max; n++) {
        applyStageClasses(n);
        void body.offsetWidth;
        widths.push(nativeWidth());
      }
      for (let n = 0; n <= max; n++) {
        if (widths[n] <= freeNow()) { target = n; break; }
      }
      // nothing can be folded here: keep stage 0 instead of pretending to fold
      // commands that do not exist on this tab
      if (widths[max] >= widths[0] - 1) target = 0;
    } finally {
      // never leave the band in the measuring state, even if a node vanished
      // mid-pass (the engine re-rendered the ribbon)
      document.body.classList.remove('fp-measuring');
    }
    const prev = firstRun ? 0 : stage;
    // hysteresis: a folded command only comes back when the band has slack
    if (!firstRun && target < prev && widths[target] > freeNow() - UNFOLD_SLACK) target = prev;
    applyStageClasses(prev);
    if (target !== prev && !quiet) refreshPopups();
    applyStage(target, prev, quiet);
    layoutFree = freeNow();
    document.body.dataset.fpDensity = String(target);
    window.__fpLastLayout = { avail, free: freeNow(), widths, target, prev };
    syncChrome();
  }

  function dispatchCompact() {
    try {
      window.dispatchEvent(new KeyboardEvent('keydown', { key: 'k', code: 'KeyK', ctrlKey: true, altKey: true, bubbles: true }));
    } catch { /* ignore */ }
  }

  /* Unsaved-dot support for the main process. GenOffice's own "modified" flag
     only ever goes true, so undoing back to the saved text used to leave the
     amber dot on the tab. The hash is recomputed only after an editor
     transaction and compared by the main process with the last clean state. */
  let docHashCache = null;
  let docHashStale = true;
  function hashString(text) {
    let h = 0x811c9dc5;
    for (let i = 0; i < text.length; i++) {
      h ^= text.charCodeAt(i);
      h = (h + ((h << 1) + (h << 4) + (h << 7) + (h << 8) + (h << 24))) >>> 0;
    }
    return text.length.toString(36) + ':' + h.toString(36);
  }
  function hookDocHash() {
    const ed = window.__aidocs?.editor;
    if (!ed || ed.__fpHashHooked) return;
    ed.__fpHashHooked = true;
    const invalidate = () => { docHashStale = true; };
    try { ed.on('update', invalidate); } catch { /* older engine */ }
    try { ed.on('transaction', invalidate); } catch { /* older engine */ }
  }
  window.__fpDocHash = () => {
    const ed = window.__aidocs?.editor;
    if (!ed?.state?.doc) return null;
    hookDocHash();
    if (docHashStale || docHashCache === null) {
      try { docHashCache = hashString(JSON.stringify(ed.state.doc.toJSON())); } catch { return null; }
      docHashStale = false;
    }
    return docHashCache;
  };

  function pressTab(name) {
    const picture = name === '图片';
    const btn = tabButton(picture ? '图片格式' : name);
    if (!btn) return;
    closeParaPanel();
    closeMenu();
    closeMarginDialog();
    const root = document.querySelector('.ribbon-collapsible');
    const collapsed = Boolean(root && root.classList.contains('ribbon-collapsed'));
    if (!picture && !collapsed && btn.classList.contains('active') && !pictureMode()) return;
    // the bar's own tab highlight follows the click immediately, so the band
    // model (开始 ↔ 插入 ↔ 图片) is already the new one when the band is rebuilt
    for (const tab of document.querySelectorAll('#fp-office-bar .fp-tab')) {
      tab.classList.toggle('on', tab.dataset.fpTab === (picture ? '图片' : name));
    }
    if (picture) {
      enterPictureMode();
    } else {
      leavePictureMode();
      wantedTab = name;
    }
    // already active (the engine auto-switched before the guard ran): clicking
    // it again would collapse the native band instead of opening the strip
    if (!btn.classList.contains('active')) btn.click();
    // switching tabs is not a resize: the new band appears in the state that
    // already fits, with no fold/unfold animation
    stage = -1;
    quietUntil = nowMs() + 900;
    setTimeout(() => {
      if (root && !root.classList.contains('ribbon-collapsed') && !root.classList.contains('ribbon-compact')) dispatchCompact();
      syncActive();
      // the band re-renders with the new tab's groups: re-measure after it settles
      syncChrome();
      ensureBand();
      ensureRefControl();
      ensurePageSetupBlock();
      scheduleLayout(true);
    }, 80);
    setTimeout(syncChrome, 180);
    setTimeout(syncChrome, 380);
    setTimeout(() => scheduleLayout(true), 420);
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
        ensureBand();
        ensureRefControl();
        ensurePageSetupBlock();
        setTimeout(syncChrome, 60);
        setTimeout(syncChrome, 200);
      });
      observer.observe(root, { attributes: true, attributeFilter: ['class'] });
    }
    // React re-renders the command band on tab/format changes; re-attach the
    // merged controls if one of those renders replaced them.
    const body = document.querySelector('.ribbon-body');
    if (body && typeof MutationObserver !== 'undefined') {
      const observer = new MutationObserver(() => {
        if (!pictureMode()) {
          ensureBand();
          ensureRefControl();
          ensurePageSetupBlock();
        }
        syncChrome();
      });
      observer.observe(body, { childList: true, subtree: true });
    }
    // the contextual 图片格式 / 形状格式 / 表格工具 tab: only 图片格式 may own the
    // band (through FileMeow's own 图片 tab); everything else switches back
    const tabs = document.querySelector('.ribbon-tabs');
    if (tabs && typeof MutationObserver !== 'undefined') {
      const observer = new MutationObserver(() => { syncActive(); syncPictureTab(); enforceBandTab(); });
      observer.observe(tabs, { attributes: true, attributeFilter: ['class'], childList: true, subtree: true });
    }
  }

  /* FileMeow's chrome is a single 33px row, so the native band must stay in the
     engine's "compact" ribbon mode. A previously expanded ("full") mode leaves
     the native command groups two rows tall and they spill over the document,
     so force compact on startup. */
  function ribbonIsCompact() {
    const root = document.querySelector('.ribbon-collapsible');
    return !!root && root.classList.contains('ribbon-compact');
  }

  function forceRibbonCompact() {
    if (!ribbonEl() || ribbonIsCompact()) return;
    const root = document.querySelector('.ribbon-collapsible');
    if (root && root.classList.contains('ribbon-collapsed')) {
      root.querySelector('.ribbon-expand-btn')?.click();
      setTimeout(() => { if (!ribbonIsCompact()) dispatchCompact(); }, 200);
    } else {
      dispatchCompact();
    }
    setTimeout(() => {
      if (!ribbonIsCompact()) dispatchCompact();
      syncChrome();
    }, 500);
    setTimeout(syncChrome, 900);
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
      <button class="fp-tab fp-tab-pic" data-fp-tab="图片" title="图片格式" aria-label="图片格式" hidden>图片</button>
      <span class="fp-sep"></span>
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

    // Word-style shortcuts for the commands added by FileMeow's own menus.
    window.addEventListener('keydown', (event) => {
      if (!(event.ctrlKey || event.metaKey) || event.altKey || event.isComposing) return;
      const target = event.target;
      if (target instanceof HTMLElement && /^(INPUT|TEXTAREA)$/.test(target.tagName)) return;
      const key = String(event.key || '');
      let handled = true;
      if (event.shiftKey && (key === '=' || key === '+' || event.code === 'Equal')) toggleVertAlign('superscript');
      else if (!event.shiftKey && key === '=') toggleVertAlign('subscript');
      else if (!event.shiftKey && (key === '5' || event.code === 'Digit5')) toggleStrike();
      else if (key === ' ' || event.code === 'Space') clearFormatting();
      else if (event.shiftKey && key.toLowerCase() === 'c') armFormatPainter();
      else handled = false;
      if (!handled) return;
      event.preventDefault();
      event.stopPropagation();
    }, true);
    forceMarksHidden();

    window.addEventListener('resize', () => { syncChrome(); scheduleLayout(false, true); });
    watchRibbon();
    window.__fpRelayout = () => { try { relayout(true); return window.__fpLastLayout; } catch (err) { return { error: String((err && err.stack) || err) }; } };
    /* one outside-click / Escape / scroll policy for both popups (see
       popupOutside): registered once, never per open */
    document.addEventListener('pointerdown', popupOutside, true);
    document.addEventListener('keydown', popupKey, true);
    document.addEventListener('click', blockShapeInsertion, true);
    document.addEventListener('dblclick', pictureDblClick, true);
    // at the minimum width the 图片格式 band is wider than the window: a normal
    // wheel over it scrolls the band sideways (its scrollbar stays hidden)
    document.addEventListener('wheel', (event) => {
      const strip = event.target instanceof Element ? event.target.closest('.table-ribbon-body') : null;
      if (!strip || strip.scrollWidth <= strip.clientWidth + 2) return;
      if (Math.abs(event.deltaY) <= Math.abs(event.deltaX)) return;
      strip.scrollLeft += event.deltaY;
      event.preventDefault();
    }, { passive: false, capture: true });
    window.addEventListener('resize', () => { closeMenu(); closeParaPanel(); closeMarginDialog(); });
    document.addEventListener('scroll', () => { closeMenu(); closeParaPanel(); }, true);
    forceRibbonCompact();
    document.body.classList.add('fp-no-shapes');
    ensureBand();
    ensureRefControl();
    ensurePageSetupBlock();
    enforceBandTab();
    watchBulletMenu();
    syncActive();
    syncPictureTab();
    syncChrome();
    scheduleLayout(true);
    // re-measure after the initial layout/font settle, and keep a cheap poll as
    // a fallback for band changes the observers cannot see (late re-renders)
    let lastWidth = window.innerWidth;
    setInterval(() => {
      syncActive();
      syncPictureTab();
      syncChrome();
      if (!pictureMode()) {
        ensureBand();
        ensureRefControl();
        ensurePageSetupBlock();
        paintBulletIcon();
        syncFormatIcons();
        forceMarksHidden();
      }
      document.body.classList.add('fp-no-shapes');
      enforceBandTab();
      if (window.innerWidth !== lastWidth) { lastWidth = window.innerWidth; scheduleLayout(); }
      // a re-render of the band (React) drops the folded classes: re-apply them
      else if (stage > 0 && document.querySelectorAll('.fp-collapsed').length < foldCount(stage)) scheduleLayout();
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
