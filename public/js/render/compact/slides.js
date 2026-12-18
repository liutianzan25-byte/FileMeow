/* FileMeow lite chrome — Slides (GenOffice slides / Konva engine).
   One single-row toolbar laid over the left end of the native command band.
   The bar's height and the ribbon's left padding are measured at runtime, so the
   FileMeow save/undo/redo buttons and 开始/插入 tabs sit exactly on the native
   ribbon's line instead of on a hard-coded 48px strip.
   Only the commands the app needs stay here: save/undo/redo + 开始/插入 tabs.
   Font/paragraph/list/highlight formatting and the normal insert commands live
   in the native ribbon (Home / Insert).
   Two GenOffice-only commands are not exposed and are hidden at mount time:
   the picture-format “去除背景” cutout and the thumbnail context menu's “版式”
   internal-layout submenu (see hideNativeOnlyCommands). */
(() => {
  if (window.__fpLite === 'slides') return;
  window.__fpLite = 'slides';

  const TABS = ['开始', '插入'];

  const saveIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="M3 2.5h7.5L13 5v8.5H3z"/><path d="M5.5 2.5v3.5h5V2.5M5.5 13.5V9h5v4.5"/></svg>';
  const undoIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="M6 4 2.5 7.5 6 11"/><path d="M2.5 7.5H10a3.5 3.5 0 0 1 0 7H8"/></svg>';
  const redoIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="m10 4 3.5 3.5L10 11"/><path d="M13.5 7.5H6a3.5 3.5 0 0 0 0 7h2"/></svg>';

  /* The character commands Word puts next to B/I/U, with Word's own glyphs so the
     two bands read as one row: a text glyph for 删除线 and a brush for the format
     painter. */
  const FMT_GLYPHS = {
    strike: '<span class="fp-glyph"><s>S</s></span>',
    // brush with a sparkle, then the eraser-with-× that clears formatting: the
    // exact shapes the Word band uses, so both apps read alike
    painter: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m14.62 17.9-10.68-2.91"></path><path d="M18.38 2.62a1 1 0 1 1 3 3L17.36 9.64a.5.5 0 0 0 0 .71l.94.94a2.41 2.41 0 0 1 0 3.41l-.94.94a.5.5 0 0 1-.71 0L8.35 7.35a.5.5 0 0 1 0-.71l.94-.94a2.41 2.41 0 0 1 3.41 0l.94.94a.5.5 0 0 0 .71 0z"></path><path d="M9 8c-1.8 2.71-3.97 3.46-6.58 3.95a.51.51 0 0 0-.3.82l7.32 8.88a1 1 0 0 0 1.18.2C12.74 20.41 16 16.79 16 15"></path><path d="M18.3 15.3c.25 1.45.8 2 2.25 2.25-1.45.25-2 .8-2.25 2.25-.25-1.45-.8-2-2.25-2.25 1.45-.25 2-.8 2.25-2.25z" stroke-width="1.5"></path></svg>',
    eraser: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><g transform="rotate(-45 12 12)"><rect x="6.2" y="7.6" width="11.6" height="8.8" rx="2"></rect><path d="M12.2 7.6v8.8"></path></g><path d="M3.6 20.2h8.2"></path><path d="m16.8 16.4 3.8 3.8M20.6 16.4l-3.8 3.8"></path></svg>',
  };

  const all = () => [...document.querySelectorAll('button, [role="button"]')].filter((b) => !b.closest('#fp-office-bar'));
  const byAria = (prefix) => all().find((b) => (b.getAttribute('aria-label') || '').startsWith(prefix)) || null;
  const byText = (text) => all().find((b) => (b.textContent || '').trim() === text) || null;
  const saveButton = () => byAria('保存') || byText('保存');
  const undoButton = () => byAria('撤销') || byText('撤销');
  const redoButton = () => byAria('恢复') || byAria('重做') || byText('恢复') || byText('重做');
  const nativeTabs = () => {
    // The engine has shipped both a flat `.ribbon-tabs > button` row and a wrapped
    // one; accept either instead of depending on the direct-child structure.
    const direct = [...document.querySelectorAll('.ribbon-tabs > button')];
    const any = [...document.querySelectorAll('.ribbon-tab')];
    const list = direct.length ? direct : any;
    return list.filter((b) => {
      if (b.classList.contains('qa-btn')) return false;
      const label = (b.textContent || '').trim();
      return Boolean(label) && label !== '文件';
    });
  };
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
      /* the hidden lane + 2px/2px body padding centre the native combos on the
         band's line, so they keep their engine height */
      /* A mounted slide show / presenter view is a full-screen black stage that must
         stay clean. The body class is toggled by syncShowState() (MutationObserver);
         the :has() twins keep the very first painted frame free of the bar too. */
      body.fp-presenting #fp-office-bar,
      body:has(.slideshow) #fp-office-bar,
      body:has(.presenter) #fp-office-bar { display: none !important; }
      /* 演示者视图 entry point, fixed to the pane's bottom-right corner. The
         injected bar hides the engine's 幻灯片放映 tab, so without a persistent
         button the only way in was F5 with a second display attached. */
      #fp-presenter-btn {
        position: fixed; right: 18px; bottom: 18px; width: 38px; height: 38px;
        border-radius: 50%; border: 1px solid var(--border, #3a3a3a);
        background: var(--surface, #1e1e1e); color: var(--text, #e4e4e4);
        z-index: 2147483001; display: inline-flex; align-items: center; justify-content: center;
        cursor: pointer; box-shadow: 0 2px 10px rgba(0, 0, 0, .35); padding: 0;
      }
      #fp-presenter-btn:hover { background: var(--bg-hover, #2a2a2a); }
      body.fp-presenting #fp-presenter-btn,
      body:has(.slideshow) #fp-presenter-btn,
      body:has(.presenter) #fp-presenter-btn { display: none !important; }
      #fp-office-bar {
        position: fixed; top: 0; left: 0; height: var(--fp-bar-h, 33px); z-index: 2147483000;
        display: flex; align-items: stretch; gap: 2px; padding: 2px 0 1px 8px; box-sizing: border-box;
        background: var(--chrome-bg, var(--surface, #1e1e1e));
        color: var(--text, #e4e4e4);
        border-bottom: 1px solid var(--border, #3a3a3a);
        font: 12.5px/1 "Segoe UI Variable Text", "Noto Sans SC", "Microsoft YaHei UI", sans-serif; user-select: none;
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
      /* 缩略图右键菜单的 “版式” 子菜单（内部版式 TITLE / OBJECT / …）由
         hideNativeOnlyCommands() 给 .ctx-sub-host 打上 data-fp-hide；host 同时
         包含触发项和悬停展开的子菜单，隐藏 host 即可整组移除。 */
      /* ---- native sizes, unified gaps -------------------------------------
         Same numbers as the Word band: one uniform 2px gap between commands and a
         1px group padding, because the engine mixed 0/1/2/4/6px paddings,
         separators and margins which read as uneven holes once the band is flat.
         A narrow window sheds one command at a time into a ⋯ at the right end. */
      .ribbon-body .ribbon-group { padding-left: 1px !important; padding-right: 1px !important; }
      .ribbon-body .ribbon-group-items { gap: 2px !important; }
      .ribbon-body .rb-row { gap: 2px !important; }
      .ribbon-body .rb-drop-wrap { margin: 0 !important; }
      /* 列表 / 段落 keep their own blocks (bullets gallery + paragraph dialog) but
         lose the word after the icon and the extra 4px of height, so the paragraph
         end of the row reads like Word's icon-only 项目符号 / 段落 pair. */
      body.sp-start .ribbon-body .rb-big { height: 30px !important; padding: 0 4px !important; align-items: center !important; justify-content: center !important; }
      body.sp-start .ribbon-body .rb-big-icon { height: 22px !important; align-items: center !important; }
      body.sp-start .ribbon-body .rb-big > span:not(.rb-big-icon) { display: none !important; }
      /* the engine draws 列表/段落 at 28px; Word's paragraph icons are 20px with a
         heavier 1.8 stroke, centred in the 30px row, so the two bands read at the
         same weight and the same optical line */
      body.sp-start .ribbon-body .rb-big-icon svg:not(.rb-caret) { width: 20px !important; height: 20px !important; stroke-width: 1.8 !important; display: block; }
      body.sp-start .ribbon-body .rb-split-main { width: 24px !important; padding: 0 !important; justify-content: center !important; }
      body.sp-start .ribbon-body .rb-caret-hit { width: 14px !important; padding: 0 !important; justify-content: center !important; }
      body.sp-start .ribbon-body .rb-big .rb-caret { width: 10px; height: 10px; }
      /* the engine's combos are roomier than Word's; narrow them to the Word
         band's metrics so the narrowest row (字体 字号 颜色 高亮 ⋯) still fits at
         the window's minimum width */
      body.sp-start .ribbon-body .rb-font-btn.rb-font-name { width: 150px !important; }
      body.sp-start .ribbon-body .rb-font-btn.rb-font-size { width: 62px !important; }
      /* character-format buttons that ride along with B/I/U, same metrics as the
         Word band (28x30 hit area, 18px glyph) */
      .fp-fmt-icons { display: inline-flex; align-items: center; gap: 2px; height: 30px; flex: none; }
      .fp-fmt-ico {
        width: 28px; height: 30px; padding: 0; border: 0; border-radius: 4px;
        background: transparent; color: inherit; cursor: pointer; flex: none;
        display: inline-flex; align-items: center; justify-content: center;
        font: 700 15px/1 "Segoe UI Variable Text", "Noto Sans SC", "Microsoft YaHei UI", sans-serif;
      }
      .fp-fmt-ico:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-fmt-ico.on { background: var(--pressed, #e6e6e6); color: var(--accent, #185abd); }
      .fp-fmt-ico svg { width: 18px; height: 18px; }
      .fp-fmt-ico .fp-glyph { display: inline-block; line-height: 1; font: inherit; }
      .fp-fmt-ico .fp-glyph s { text-decoration-thickness: 1.6px; }
      /* FileMeow's Slides band has no 上标/下标: hide the engine's own pair too. */
      .ribbon-body button[aria-label="上标"],
      .ribbon-body button[aria-label="下标"],
      .ribbon-body button[data-tip="上标"],
      .ribbon-body button[data-tip="下标"] { display: none !important; }
      /* what the band keeps when everything else has been swallowed. The slot is
         always reserved (visibility, not display): the first command that folds
         swaps its own 28px for the ⋯, so it disappears alone instead of paying
         for the ⋯ and taking its neighbour down with it. */
      .fp-band-more { margin-left: 1px; display: inline-flex !important; visibility: hidden; }
      body.sp-has-more .fp-band-more { visibility: visible; }
      .fp-ellipsis {
        display: none; width: 28px; height: 30px; padding: 0; border: 0; border-radius: 4px;
        background: transparent; color: inherit; cursor: pointer; flex: none;
        align-items: center; justify-content: center;
      }
      body.sp-has-more .fp-ellipsis { display: inline-flex; }
      /* the 插入 tab folds whole groups into its own ⋯ at the end of the band */
      .fp-ellipsis-insert { display: none !important; margin-left: 2px; }
      body.sp-insert-more .fp-ellipsis-insert { display: inline-flex !important; }
      .fp-ellipsis:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-ellipsis.is-open { background: var(--pressed, #e6e6e6); }
      .fp-ellipsis .fp-dots { display: inline-flex; gap: 2.5px; }
      .fp-ellipsis .fp-dots i { display: block; width: 3px; height: 3px; border-radius: 50%; background: currentColor; }
      .fp-ellipsis.fp-pulse .fp-dots i { animation: sp-dot 280ms ease-out; }
      .fp-ellipsis.fp-pulse .fp-dots i:nth-child(2) { animation-delay: 45ms; }
      .fp-ellipsis.fp-pulse .fp-dots i:nth-child(3) { animation-delay: 90ms; }
      @keyframes sp-dot {
        0% { transform: scale(1); opacity: .55; }
        42% { transform: scale(2.1); opacity: 1; }
        100% { transform: scale(1); opacity: 1; }
      }
      .fp-collapsed { display: none !important; }
      .fp-flying { position: fixed !important; margin: 0 !important; z-index: 2147483003 !important; pointer-events: none !important; }
      /* 插入 groups fold as their individual buttons (clones parked inside the
         band so the engine's own styling still applies) */
      .fp-ghost { position: fixed !important; margin: 0 !important; z-index: 2147483003 !important; pointer-events: none !important; }
      .fp-ghosted { visibility: hidden !important; }
      /* the last pixels before the window minimum: pack a little tighter so the
         band keeps fitting with one uniform gap. The FileMeow bar itself never
         changes — 保存 / 撤销 / 重做 / 开始 / 插入 stay put. */
      body.sp-tight .ribbon-body .ribbon-group { padding-left: 0 !important; padding-right: 0 !important; }
      body.sp-tight .ribbon-body .ribbon-group-items,
      body.sp-tight .ribbon-body .rb-row { gap: 1px !important; }
      /* the ⋯ menu */
      .fp-menu {
        position: fixed; z-index: 2147483002; min-width: 168px; padding: 5px;
        border-radius: 8px; box-sizing: border-box;
        background: var(--surface, #fff); color: var(--text, #242424);
        border: 1px solid var(--border-strong, #d9d9d9);
        box-shadow: var(--shadow-menu, 0 8px 24px rgba(0, 0, 0, .18));
        font: 12px/1 "Segoe UI Variable Text", "Noto Sans SC", "Microsoft YaHei UI", sans-serif; user-select: none;
        display: flex; flex-direction: column; gap: 1px;
      }
      .fp-menu[hidden] { display: none !important; }
      .fp-menu-item {
        display: flex; align-items: center; height: 28px; padding: 0 9px;
        border: 0; border-radius: 5px; background: transparent; color: inherit;
        font: inherit; text-align: left; cursor: pointer; white-space: nowrap;
      }
      .fp-menu-item:hover { background: var(--bg-hover, #f0f0f0); }
      .fp-menu-sep { height: 1px; margin: 4px 6px; background: var(--border, #e3e6ea); }
      body.sp-measuring *, body.sp-measuring *::before { transition: none !important; animation: none !important; }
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
   * Hide GenOffice-only commands FileMeow does not expose. React mounts them on
   * demand, so this runs from a body MutationObserver (and the fallback poll)
   * instead of a one-time DOM edit:
   * - 缩略图右键菜单: “版式” opens GenOffice's internal layout list (TITLE, OBJECT,
   *   SECTION_HEADER, …). The trigger and its hover submenu share one .ctx-sub-host,
   *   so tagging the host removes the item and every layout entry with it.
   */
  function hideNativeOnlyCommands() {
    // React may recycle a tagged node for another submenu, and an extra
    // data-fp-hide attribute would then hide the wrong command: drop the tag
    // whenever the node is no longer the removed 版式 host.
    for (const el of document.querySelectorAll('[data-fp-hide="1"]')) {
      if (el.classList.contains('ctx-sub-host') && (el.querySelector('button')?.textContent || '').trim().startsWith('版式')) continue;
      el.removeAttribute('data-fp-hide');
    }
    for (const host of document.querySelectorAll('.ctx-menu .ctx-sub-host')) {
      const label = (host.querySelector('button')?.textContent || '').trim();
      if (label.startsWith('版式') && host.getAttribute('data-fp-hide') !== '1') host.setAttribute('data-fp-hide', '1');
    }
  }

  /* ---- 放映 ---------------------------------------------------------------
     FileMeow hides the engine's 幻灯片放映 tab, so its commands are reached by
     rendering that tab for a moment, pressing the command, and putting the band
     back on the tab FileMeow manages. With a second display connected the show
     becomes 演示者视图 (notes / next slide / timer on this screen, the deck full
     screen on the other one); otherwise it is the plain full-screen show. */
  const SHOW_TAB = '幻灯片放映';
  const SHOW_FROM_BEGINNING = 0;
  const SHOW_FROM_CURRENT = 1;
  const SHOW_PRESENTER = 2;

  const hasSecondDisplay = () => {
    try { return window.screen?.isExtended === true; } catch { return false; }
  };

  /** The show commands by their actual label: index-based picking broke whenever
   *  the engine reordered or disabled a command. */
  function showCommandLabel(kind) {
    if (kind === SHOW_PRESENTER) return '演示者视图';
    if (kind === SHOW_FROM_BEGINNING) return '从头开始';
    return '从当前幻灯片开始';
  }

  function findShowButton(label) {
    const buttons = [...document.querySelectorAll('.ribbon-body button')];
    return buttons.find((b) => !b.disabled && (b.textContent || '').trim().includes(label)) || null;
  }

  /** Click the command the moment a connected button with that label appears:
   *  the band re-renders on tab switches, so holding a reference and clicking
   *  later can hit a detached node (a silent no-op). */
  function clickShowCommand(label) {
    return new Promise((resolve) => {
      const started = Date.now();
      const tick = () => {
        const button = findShowButton(label);
        if (button && button.isConnected) {
          button.click();
          return resolve(true);
        }
        if (Date.now() - started > 2500) return resolve(false);
        setTimeout(tick, 40);
      };
      tick();
    });
  }

  let showBusy = false;
  async function runShowCommand(kind) {
    if (showBusy) return 'busy';
    if (!tabButton(SHOW_TAB)) return 'no-tab';
    showBusy = true;
    const previous = document.querySelector('.ribbon-tabs > button.active');
    const previousName = previous ? (previous.textContent || '').trim() : '';
    try {
      // pressTab handles the collapsed/compact density and the bar highlight; a
      // raw tab.click() leaves the band folded on some ribbon states.
      pressTab(SHOW_TAB);
      const clicked = await clickShowCommand(showCommandLabel(kind));
      if (!clicked) return 'no-button';
      return 'ok';
    } finally {
      showBusy = false;
      if (previousName && previousName !== SHOW_TAB) pressTab(previousName);
    }
  }

  /** resolves true once the engine mounted a show / presenter stage */
  function waitForShow(ms) {
    return new Promise((resolve) => {
      const started = Date.now();
      const tick = () => {
        if (document.querySelector('.slideshow, .presenter')) return resolve(true);
        if (Date.now() - started > ms) return resolve(false);
        setTimeout(tick, 60);
      };
      tick();
    });
  }

  function startShow(fromBeginning) {
    if (document.querySelector('.slideshow, .presenter')) return;
    runShowCommand(hasSecondDisplay() ? SHOW_PRESENTER : (fromBeginning ? SHOW_FROM_BEGINNING : SHOW_FROM_CURRENT));
  }

  /** Last resort when the ribbon cannot be driven: let the engine's own F5
   *  handler start the show (our capture handler ignores a single display). */
  function pressF5() {
    try {
      const event = new KeyboardEvent('keydown', {
        key: 'F5', code: 'F5', keyCode: 116, which: 116, bubbles: true, cancelable: true,
      });
      document.body.dispatchEvent(event);
    } catch { /* older engine */ }
  }

  /**
   * Call a Ribbon prop through React's fiber data. The ribbon tab row is not
   * always present (collapsed layouts, narrow widths), but the mounted Ribbon
   * component still carries `onPresenterView` / `onSlideShow` props.
   */
  function invokeRibbonProp(propName, arg) {
    const el = document.querySelector('.ribbon') || document.querySelector('.ribbon-collapsible');
    if (!el) return false;
    const key = Object.keys(el).find((k) => k.startsWith('__reactFiber$') || k.startsWith('__reactInternalInstance$'));
    if (!key) return false;
    let fiber = el[key];
    for (let i = 0; fiber && i < 40; i++) {
      const props = fiber.memoizedProps;
      if (props && typeof props[propName] === 'function') {
        try { props[propName](arg); return true; } catch { return false; }
      }
      fiber = fiber.return;
    }
    return false;
  }

  /**
   * Bottom-right button: presenter view first, then the plain full-screen show,
   * then the component prop, then the engine's own F5. Every failure path ends in
   * a visible hint with the number and names of the ribbon tabs actually mounted.
   */
  async function startPresenter() {
    if (document.querySelector('.slideshow, .presenter')) return;
    const first = await runShowCommand(SHOW_PRESENTER);
    if (first === 'ok' && await waitForShow(2500)) return;
    const second = await runShowCommand(SHOW_FROM_CURRENT);
    if (second === 'ok' && await waitForShow(2500)) return;
    if (invokeRibbonProp('onPresenterView', true) && await waitForShow(2500)) return;
    if (invokeRibbonProp('onSlideShow', false) && await waitForShow(2500)) return;
    pressF5();
    if (await waitForShow(2000)) return;
    const tabs = nativeTabs();
    const names = tabs.map((b) => (b.textContent || '').trim()).slice(0, 8).join('/');
    showHint('放映没有启动。诊断：选项卡 ' + tabs.length + ' 个' + (names ? '（' + names + '）' : '（未找到）'));
  }

  /**
   * Match the FileMeow bar to the native ribbon: the measured height (it changes
   * between compact/full ribbon layouts) and the measured bar width published for
   * `.ribbon { padding-left }`, exactly like the Word bar does.
   */
  let chrome = { h: 0, w: 0 };
  function syncChrome() {
    const bar = document.getElementById('fp-office-bar');
    const ribbonEl = document.querySelector('.ribbon');
    if (!bar || !ribbonEl) return;
    const h = Math.round(ribbonEl.getBoundingClientRect().height * 10) / 10;
    if (h <= 0) return;
    const style = document.documentElement.style;
    if (h !== chrome.h) {
      chrome.h = h;
      style.setProperty('--fp-bar-h', h + 'px');
      if (h >= 22) bar.style.height = h + 'px';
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

  /* ============================================================ folding band
     The row is laid out exactly like the Word band: 字体 字号 颜色 高亮 B I U
     列表 段落 ⋯, with the same gaps and the same right-to-left ladder.
     A narrow window sheds commands right to left:
       段落 → 列表 → 清除格式 → 格式刷 → 删除线 → 下划线 → 斜体 → 加粗
     and what is left at the narrowest width is 字体 字号 颜色 高亮 ⋯. Folding is
     an inhale into the ⋯, unfolding is a bubble out of it, and the commands that
     stay are FLIP-animated so the band closes behind the ghost. The 列表/段落
     blocks are the engine's own (bullets gallery + paragraph dialog), only their
     place in the row is Word's. */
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

  const groupLabelOf = (group) => (group.getAttribute('aria-label') || group.querySelector('.ribbon-group-label')?.textContent || '').trim();
  const groupByLabel = (label) => [...document.querySelectorAll('.ribbon-body .ribbon-group')].find((g) => groupLabelOf(g) === label) || null;
  const slideNative = (label) => [...document.querySelectorAll('.ribbon-body button')]
    .find((b) => ((b.getAttribute('aria-label') || b.getAttribute('data-tip') || '').startsWith(label))) || null;
  const labelOf = (el) => (el?.getAttribute('aria-label') || el?.getAttribute('data-tip') || '').trim();
  const fmtEl = (key) => document.querySelector(`.ribbon-body .fp-fmt-ico[data-fp-fmt="${key}"]`) || null;
  /** the row that holds B/I/U and the two colour pickers */
  const fontRow = () => slideNative('加粗')?.parentElement || null;
  /** the two colour pickers of the 字体 block (the combos own the ones with input) */
  const colorWraps = () => [...(fontRow()?.querySelectorAll('.rb-drop-wrap') || [])]
    .filter((wrap) => !wrap.querySelector('input'));
  /** the engine's own 段落 group: 列表 (bullets gallery) + 段落 (paragraph dialog) */
  const paraGroup = () => groupByLabel('段落');
  const paraItems = () => paraGroup()?.querySelector('.ribbon-group-items') || null;
  const paraBlock = (label) => [...(paraItems()?.children || [])]
    .find((wrap) => (labelOf(wrap.querySelector('button'))).startsWith(label)) || null;
  const listBlock = () => paraBlock('列表');
  const paraBlockEl = () => paraBlock('段落');

  /* the fold ladder (right → left): 段落 → 列表 → 清除格式 → 格式刷 → 删除线
     → 下划线 → 斜体 → 粗体, leaving 字体 字号 颜色 高亮 ⋯. */
  const SLIDE_UNITS = [
    { id: 'para', get: () => paraBlockEl(), label: '段落' },
    { id: 'list', get: () => listBlock(), label: '列表' },
    { id: 'eraser', get: () => fmtEl('eraser'), label: '清除格式' },
    { id: 'painter', get: () => fmtEl('painter'), label: '格式刷' },
    { id: 'strike', get: () => fmtEl('strike'), label: '删除线' },
    { id: 'underline', get: () => slideNative('下划线'), label: '下划线' },
    { id: 'italic', get: () => slideNative('斜体'), label: '斜体' },
    { id: 'bold', get: () => slideNative('加粗'), label: '加粗' },
  ];
  const MAX_STAGE = SLIDE_UNITS.length;
  /* a ladder step owns every element of one control: most are a single button,
     and the 插入 ladder's steps are single buttons too */
  const unitEls = (unit) => (unit.els ? unit.els().filter(Boolean) : [unit.get()].filter(Boolean));

  /* the 插入 tab has no font/paragraph groups: its whole blocks fold into the
     same ⋯, one block per step, right to left */
  /* the 插入 tab folds its *buttons*, one icon per step, right to left. Some of
     its groups hold two commands (文本 = 文本框 + 页眉页脚, 媒体 = 视频 + 音频),
     and folding a whole group made the pair disappear together; the stage model
     therefore works on the group's individual buttons. The list is cached for the
     band's current DOM so every measuring pass sees the same ladder. */
  let insertCache = null;
  function insertUnits() {
    const groups = [...document.querySelectorAll('.ribbon-body .ribbon-group')];
    const sig = groups.map((g) => g.querySelector('.ribbon-group-items')?.children.length || 0).join(',');
    if (insertCache && insertCache.sig === sig
        && insertCache.groups.length === groups.length
        && groups.every((g, i) => g === insertCache.groups[i])
        && insertCache.list.every((unit) => unit.get()?.isConnected)) {
      return insertCache.list;
    }
    const list = [];
    const byGroup = new Map();
    for (let gi = groups.length - 1; gi >= 0; gi--) {
      const group = groups[gi];
      const label = groupLabelOf(group);
      const items = [...(group.querySelector('.ribbon-group-items')?.children || [])];
      const own = [];
      for (let i = items.length - 1; i >= 0; i--) {
        const el = items[i];
        // a command the engine keeps hidden (插入形状) is not part of the ladder;
        // a folded command still is, even though its box reads 0x0 right now
        const rect = el.getBoundingClientRect();
        if (rect.width < 2 && !el.classList.contains('fp-collapsed')) continue;
        const button = el.matches('button') ? el : el.querySelector('button');
        list.push({
          id: `b${gi}-${i}`,
          group,
          label: (labelOf(button || el) || label || '').trim(),
          get: () => el,
        });
        own.push(el);
      }
      if (own.length) byGroup.set(group, own);
    }
    insertCache = { sig, groups, list, byGroup };
    return list;
  }

  const insertMode = () => {
    const own = document.querySelector('#fp-office-bar .fp-tab.on');
    if (own) return own.dataset.fpTab === '插入';
    return (document.querySelector('.ribbon-tabs > button.active')?.textContent || '').trim() === '插入';
  };
  const units = () => (insertMode() ? insertUnits() : SLIDE_UNITS);
  const maxStage = () => (insertMode() ? insertUnits().length : MAX_STAGE);

  /* a group whose every button has folded would still hold its 1px paddings and
     separators; hide it with its last icon (never while one is still flying --
     display:none would take the fixed-position ghost with it) */
  function syncInsertGroups() {
    if (!insertMode() || !insertCache) return;
    for (const [group, items] of insertCache.byGroup) {
      if (!group.isConnected) continue;
      const all = items.every((el) => el.classList.contains('fp-collapsed') && !el.classList.contains('fp-flying'));
      group.classList.toggle('fp-collapsed', all);
    }
  }

  let stage = -1;
  let layoutTimer = 0;
  let moreBtn = null;
  let insertMore = null;
  let fmtWrap = null;
  let bandBusy = false;
  let quietUntil = 0;
  let bandWait = 0;
  const nowMs = () => (window.performance?.now?.() || Date.now());

  const moreEl = () => {
    if (insertMode()) {
      if (!insertMore || !insertMore.isConnected) insertMore = ensureInsertMore();
      return insertMore;
    }
    if (!moreBtn || !moreBtn.isConnected) moreBtn = ensureStartMore();
    return moreBtn;
  };

  /** the ⋯ of the 开始 tab lives at the end of the engine's own 段落 group, right
      after the 段落 block, exactly where the Word band keeps it */
  function ensureStartMore() {
    const items = paraItems();
    if (!items) return null;
    let btn = items.querySelector('.fp-band-more');
    if (!btn) {
      btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'fp-ellipsis fp-band-more';
      btn.title = '更多命令';
      btn.setAttribute('aria-label', '更多命令');
      btn.innerHTML = '<span class="fp-dots"><i></i><i></i><i></i></span>';
      btn.addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        openMoreMenu(btn);
      });
    }
    const anchor = paraBlockEl();
    if (btn.parentElement !== items || btn.previousElementSibling !== anchor) {
      items.insertBefore(btn, anchor ? anchor.nextSibling : null);
    }
    moreBtn = btn;
    return btn;
  }

  /** the 插入 tab folds whole groups, so its ⋯ is the last child of the band */
  function ensureInsertMore() {
    const body = document.querySelector('.ribbon-body');
    if (!body) return null;
    let btn = body.querySelector('.fp-ellipsis-insert');
    if (!btn) {
      btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'fp-ellipsis fp-ellipsis-insert';
      btn.title = '更多命令';
      btn.setAttribute('aria-label', '更多命令');
      btn.innerHTML = '<span class="fp-dots"><i></i><i></i><i></i></span>';
      btn.addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        openMoreMenu(btn);
      });
    }
    if (btn.parentElement !== body || body.lastElementChild !== btn) body.appendChild(btn);
    insertMore = btn;
    return btn;
  }

  /** keep the band in Word's order:
      字体 字号 颜色 高亮 B I U 删除线 格式刷 清除格式 列表 段落 ⋯
      where 列表 / 段落 are the engine's own paragraph blocks. */
  function ensureBand() {
    if (bandBusy) return;
    bandBusy = true;
    try {
      ensureBandInner();
    } finally {
      bandBusy = false;
    }
  }

  function ensureBandInner() {
    document.body.classList.add('sp-band');
    document.body.classList.toggle('sp-start', !insertMode());
    const row = fontRow();
    const bold = slideNative('加粗');
    if (!row || !bold || bold.parentElement !== row) {
      // 插入 tab: the band has no character-format row at all
      fmtWrap = null;
      moreBtn = null;
      return;
    }
    /* 字体颜色 / 文本突出显示颜色 immediately before 粗体 */
    const [color, highlight] = colorWraps();
    if (color && highlight && highlight.nextElementSibling !== bold) {
      row.insertBefore(color, bold);
      row.insertBefore(highlight, bold);
    }

    /* 删除线 + 格式刷 + 清除格式 directly right of 下划线 (the engine has no band
       buttons for them: the model formats strike, the ribbon owns the painter,
       and 清除格式 runs on the text editor) */
    const underline = slideNative('下划线');
    let fw = row.querySelector('.fp-fmt-icons');
    if (!fw) {
      fw = document.createElement('span');
      fw.className = 'fp-fmt-icons';
      fw.append(
        makeFmtButton('strike', FMT_GLYPHS.strike, '删除线', '删除线', () => toggleStrike()),
        makeFmtButton('painter', FMT_GLYPHS.painter, '格式刷', '格式刷（单击一次 / 双击连续）', () => armPainter(false)),
        makeFmtButton('eraser', FMT_GLYPHS.eraser, '清除格式', '清除格式', () => clearFormatting()),
      );
      // the engine's brush has a continuous mode on double click
      fw.querySelector('[data-fp-fmt="painter"]').addEventListener('dblclick', (event) => {
        event.preventDefault();
        armPainter(true);
      });
    }
    if (underline && (fw.parentElement !== row || fw.previousElementSibling !== underline)) {
      row.insertBefore(fw, underline.nextSibling);
    }
    fmtWrap = fw;

    ensureStartMore();
  }

  /* menus ---------------------------------------------------------------- */
  let menuEl = null;
  let menuOwner = null;
  function closeMenu() {
    if (menuEl) menuEl.hidden = true;
    menuOwner?.classList.remove('is-open');
    menuOwner = null;
    document.removeEventListener('pointerdown', menuOutside, true);
    document.removeEventListener('keydown', menuKey, true);
  }
  function menuOutside(event) {
    if (menuEl?.contains(event.target) || menuOwner?.contains(event.target)) return;
    closeMenu();
  }
  function menuKey(event) {
    if (event.key === 'Escape') closeMenu();
  }
  function openMenuAt(anchor, items) {
    if (!menuEl) {
      menuEl = document.createElement('div');
      menuEl.className = 'fp-menu';
      menuEl.hidden = true;
      document.body.appendChild(menuEl);
    }
    closeMenu();
    menuEl.innerHTML = '';
    for (const item of items) {
      if (item === '-') {
        menuEl.append(Object.assign(document.createElement('div'), { className: 'fp-menu-sep' }));
        continue;
      }
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'fp-menu-item';
      btn.textContent = item.label;
      btn.addEventListener('click', (event) => {
        event.preventDefault();
        event.stopPropagation();
        closeMenu();
        try { item.run?.(); } catch { /* engine refused */ }
      });
      menuEl.append(btn);
    }
    menuEl.hidden = false;
    const rect = anchor.getBoundingClientRect();
    const menuRect = menuEl.getBoundingClientRect();
    menuEl.style.left = `${Math.round(Math.min(Math.max(rect.left, 6), window.innerWidth - menuRect.width - 8))}px`;
    menuEl.style.top = `${Math.round(rect.bottom + 5)}px`;
    anchor.classList.add('is-open');
    menuOwner = anchor;
    setTimeout(() => {
      document.addEventListener('pointerdown', menuOutside, true);
      document.addEventListener('keydown', menuKey, true);
    }, 0);
  }

  /** dispatch the full pointer sequence so the engine's own menus react */
  function tap(el) {
    if (!el) return;
    const rect = el.getBoundingClientRect();
    const opts = {
      bubbles: true, cancelable: true, view: window, button: 0,
      clientX: Math.round(rect.left + rect.width / 2), clientY: Math.round(rect.top + rect.height / 2),
    };
    el.dispatchEvent(new PointerEvent('pointerdown', { ...opts, buttons: 1 }));
    el.dispatchEvent(new MouseEvent('mousedown', { ...opts, buttons: 1 }));
    el.dispatchEvent(new PointerEvent('pointerup', { ...opts, buttons: 0 }));
    el.dispatchEvent(new MouseEvent('mouseup', { ...opts, buttons: 0 }));
    el.dispatchEvent(new MouseEvent('click', { ...opts, buttons: 0 }));
  }

  /* the folded commands as menu rows, in the Word menu's order (band order,
     left → right, paragraph blocks together) --------------------------------- */
  function openMoreMenu(anchor) {
    const folded = new Set();
    for (const unit of units()) {
      if (unitEls(unit).some((el) => el.classList.contains('fp-collapsed'))) folded.add(unit.id);
    }
    if (insertMode()) {
      const items = [];
      let lastGroup = null;
      for (const unit of [...units()].reverse()) {
        if (!folded.has(unit.id)) continue;
        const el = unit.get();
        if (!el) continue;
        if (items.length && unit.group !== lastGroup) items.push('-');
        lastGroup = unit.group;
        const button = el.matches('button') ? el : el.querySelector('button');
        if (!button) { items.push({ label: unit.label || '命令', run: () => {} }); continue; }
        const tip = (button.getAttribute('data-tip') || button.getAttribute('aria-label') || unit.label || '').trim();
        const short = tip.split(/[（(:：]/)[0].trim().slice(0, 16) || unit.label || '命令';
        items.push({ label: short, run: () => button.click() });
      }
      if (!items.length) items.push({ label: '没有可折叠的命令', run: () => {} });
      openMenuAt(anchor, items);
      return;
    }
    const items = [];
    const rows = [
      ['bold', () => slideNative('加粗')],
      ['italic', () => slideNative('斜体')],
      ['underline', () => slideNative('下划线')],
      ['strike', () => fmtEl('strike')],
      ['painter', () => fmtEl('painter')],
      ['eraser', () => fmtEl('eraser')],
    ];
    for (const [id, get] of rows) {
      if (!folded.has(id)) continue;
      const el = get();
      if (!el) continue;
      const label = labelOf(el).split(/[（(:：]/)[0].trim();
      items.push({ label: label || id, run: () => el.click() });
    }
    if (folded.has('list') || folded.has('para')) {
      if (items.length) items.push('-');
      const listBtn = listBlock()?.querySelector('button');
      if (folded.has('list') && listBtn) {
        items.push({ label: '列表', run: () => tap(listBtn.querySelector('.rb-caret-hit') || listBtn) });
      }
      const paraBtn = paraBlockEl()?.querySelector('button');
      if (folded.has('para') && paraBtn) {
        items.push({ label: '段落', run: () => paraBtn.click() });
      }
    }
    if (!items.length) items.push({ label: '没有可折叠的命令', run: () => {} });
    openMenuAt(anchor, items);
  }

  /* ---- engine bridge ----------------------------------------------------
     GenOffice's ribbon is a React component and its props are the engine's own
     command handlers -- the very functions its buttons call. Walking up from the
     band to the fiber that owns `onStrike` hands FileMeow 删除线 / 格式刷 / the
     live text editor without re-implementing them against the Konva store. */
  function ribbonProps() {
    const node = document.querySelector('.ribbon-body') || document.querySelector('.ribbon');
    if (!node) return null;
    const key = Object.keys(node).find((k) => k.startsWith('__reactFiber$'));
    let fiber = key ? node[key] : null;
    for (let i = 0; fiber && i < 14; i++, fiber = fiber.return) {
      const props = fiber.memoizedProps;
      if (props && typeof props === 'object' && typeof props.onStrike === 'function') return props;
    }
    return null;
  }
  const textEditor = () => document.querySelector('.slide-text-editor');
  const commandState = (cmd) => {
    try { return document.queryCommandState(cmd); } catch { return false; }
  };
  let hintEl = null;
  let hintTimer = 0;
  function showHint(text) {
    if (!hintEl) {
      hintEl = document.createElement('div');
      hintEl.className = 'fp-hint';
      hintEl.style.cssText = 'position:fixed;left:50%;bottom:56px;transform:translateX(-50%);z-index:2147483003;padding:7px 14px;border-radius:999px;background:rgba(20,24,28,.92);color:#fff;font:12px/1 "Segoe UI Variable Text","Noto Sans SC","Microsoft YaHei UI",sans-serif;box-shadow:0 8px 22px rgba(0,0,0,.35);pointer-events:none;';
      document.body.appendChild(hintEl);
    }
    hintEl.textContent = text;
    hintEl.style.display = '';
    clearTimeout(hintTimer);
    hintTimer = setTimeout(() => { if (hintEl) hintEl.style.display = 'none'; }, 2600);
  }

  /** 删除线: the engine toggles the selected element's runs; inside the text
      editor the browser's own command edits the selection and the editor's
      DOM->runs pass turns it into a `strike` run */
  function toggleStrike() {
    const editor = textEditor();
    if (editor) {
      editor.focus();
      document.execCommand('strikeThrough');
      syncFormatIcons();
      return;
    }
    const props = ribbonProps();
    try { props?.onStrike?.(); } catch { /* engine refused */ }
    setTimeout(syncFormatIcons, 120);
  }

  /** 清除格式: the engine has the locale string but no ribbon command, so the
      command runs on the live text editor. removeFormat drops bold / italic /
      underline / strike / font / size / colour / highlight; unlink and the
      vertical-alignment pass cover the two marks it leaves behind. */
  function clearFormatting() {
    const editor = textEditor();
    if (!editor) {
      showHint('双击文本框进入文字编辑后，再点清除格式');
      return;
    }
    editor.focus();
    try { document.execCommand('removeFormat'); } catch { /* engine refused */ }
    try { document.execCommand('unlink'); } catch { /* engine refused */ }
    try {
      if (document.queryCommandState('superscript')) document.execCommand('superscript');
      if (document.queryCommandState('subscript')) document.execCommand('subscript');
    } catch { /* ignore */ }
    syncFormatIcons();
    showHint('已清除所选文字的格式');
  }

  /** 格式刷: the engine's own brush (single click = once, double = continuous) */
  function armPainter(double) {
    const props = ribbonProps();
    const fn = double ? props?.onFormatBrushDoubleClick : props?.onFormatBrushClick;
    if (typeof fn !== 'function') {
      showHint('先选中要复制格式的对象，再点格式刷');
      return;
    }
    try { fn(); } catch { /* engine refused */ }
    setTimeout(syncFormatIcons, 80);
  }

  function syncFormatIcons() {
    const editor = textEditor();
    const strikeOn = editor ? commandState('strikeThrough') : false;
    const props = ribbonProps();
    const painterOn = !!props && (props.brushMode === 'once' || props.brushMode === 'continuous');
    for (const btn of document.querySelectorAll('.ribbon-body .fp-fmt-ico')) {
      let on = false;
      if (btn.dataset.fpFmt === 'strike') on = strikeOn;
      else if (btn.dataset.fpFmt === 'painter') on = painterOn;
      btn.classList.toggle('on', on);
    }
  }

  function makeFmtButton(key, glyph, label, title, run) {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'fp-fmt-ico';
    btn.dataset.fpFmt = key;
    btn.title = title;
    btn.setAttribute('aria-label', label);
    // the engine's text editor keeps editing when the click lands on a
    // [data-keep-edit] control; without both of these the selection is lost the
    // moment the button is pressed and the command has nothing to format
    btn.setAttribute('data-keep-edit', '');
    btn.addEventListener('mousedown', (event) => event.preventDefault());
    btn.innerHTML = glyph;
    btn.addEventListener('click', (event) => {
      event.preventDefault();
      event.stopPropagation();
      run();
      syncFormatIcons();
    });
    return btn;
  }

  /* ---- motion -----------------------------------------------------------
     Same grammar as the Word band: a folding command is lifted out of the flow
     with position:fixed (it keeps its painted spot, the band closes behind it),
     then inhaled into the ⋯; unfolding is the same thing backwards. */
  function holeRect() {
    const visible = (el) => {
      if (!el || !el.isConnected) return null;
      const rect = el.getBoundingClientRect();
      return rect.width > 0 && rect.height > 0 ? rect : null;
    };
    const hole = visible(moreEl());
    if (hole) return hole;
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
    for (const el of document.querySelectorAll('.ribbon-body [style*="transform-origin"]')) {
      el.style.transformOrigin = '';
    }
    syncInsertGroups();
  }

  /* A group-shaped fold step (if one ever comes back) is a block of two or three
     buttons: folding it as one wide ghost made it whip upward around the ⋯ while
     the 开始 tab folded a single 28px icon at a time. Such a step folds as its
     individual visible buttons: exact clones are parked at the same screen spot
     and each is inhaled on its own. 插入 itself now uses one unit per button
     (see insertUnits), so this path is only a fallback. */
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

  function swing(width, base) {
    return -Math.min(Math.abs(base), (Math.abs(base) * 30) / Math.max(30, width || 30));
  }

  /* only the tail of the spiral is played: no anticipation, start at the pose the
     old animation had at ~66%, land in the ⋯ within ~100ms */
  function inhale(el, at, hole, delay, done) {
    const gen = motionGen;
    const rot = swing(at.width, 34);
    const rot2 = swing(at.width, 55);
    el.style.transformOrigin = `${hole.left + hole.width / 2 - at.left}px ${hole.top + hole.height / 2 - at.top}px`;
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
    const rot = swing(at.width, 42);
    el.style.transformOrigin = `${hole.left + hole.width / 2 - at.left}px ${hole.top + hole.height / 2 - at.top}px`;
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

  function pulseHole() {
    const hole = moreEl();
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
    for (const row of document.querySelectorAll('.ribbon-body .rb-row')) {
      for (const child of row.children) out.add(child);
    }
    for (const items of document.querySelectorAll('.ribbon-body .ribbon-group-items')) {
      for (const child of items.children) out.add(child);
    }
    if (insertMode() && insertMore?.isConnected) out.add(insertMore);
    return [...out];
  }

  function flipNeighbours(before) {
    /* a fixed-position ghost is only fixed to the viewport while none of its
       ancestors is transformed: never FLIP an element that holds one */
    const ghosts = [...document.querySelectorAll('.ribbon-body .fp-flying')];
    const holdsGhost = (el) => ghosts.some((ghost) => el !== ghost && el.contains(ghost));
    const deltas = new Map();
    for (const [el, rect] of before) {
      if (!el.isConnected) continue;
      if (holdsGhost(el)) continue;
      if (el.classList.contains('fp-flying')) continue;
      // the ⋯ does not exist before stage 1: a 0x0 "before" rect would FLIP it
      // in from the left edge of the window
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

  function applyStageClasses(n) {
    const list = units();
    const count = Math.min(n, list.length);
    for (let i = 0; i < list.length; i++) {
      for (const el of unitEls(list[i])) {
        if (el.classList.contains('fp-flying')) continue;
        el.classList.toggle('fp-collapsed', i < count);
      }
    }
    syncInsertGroups();
    document.body.classList.toggle('sp-start', !insertMode());
    document.body.classList.toggle('sp-has-more', !insertMode() && n >= 1);
    document.body.classList.toggle('sp-insert-more', insertMode() && n >= 1);
    document.body.dataset.spStage = String(n);
  }

  function applyStage(next, prev, instant) {
    const noAnim = instant || calmMotion();
    const list = units();
    const count = Math.min(next, list.length);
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
      el.isConnected && !hiding.includes(el) && !showing.includes(el) && !hiding.some((hidden) => el.contains(hidden)));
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
    syncInsertGroups();
    stage = next;
    document.body.classList.toggle('sp-has-more', !insertMode() && next >= 1);
    document.body.classList.toggle('sp-insert-more', insertMode() && next >= 1);
    document.body.dataset.spStage = String(next);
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
        syncInsertGroups();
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

  /** width of the visible native command content */
  function spNativeWidth() {
    let left = Infinity;
    let right = -Infinity;
    for (const group of document.querySelectorAll('.ribbon-body .ribbon-group')) {
      const rect = group.getBoundingClientRect();
      if (rect.width < 1) continue;
      left = Math.min(left, rect.left);
      right = Math.max(right, rect.right);
    }
    // the 插入 tab's ⋯ is a child of the band, not of a group: it still takes room
    const more = document.querySelector('.ribbon-body > .fp-ellipsis-insert');
    if (more) {
      const rect = more.getBoundingClientRect();
      if (rect.width >= 1) {
        left = Math.min(left, rect.left);
        right = Math.max(right, rect.right);
      }
    }
    return right > left ? Math.round(right - left) : 0;
  }

  /* throttle, not debounce: while the window edge is dragged the ladder has to
     walk with it, otherwise a slow widen leaves the bar folded until release */
  let layoutAt = 0;
  function scheduleSp(force, live) {
    const run = () => {
      layoutTimer = 0;
      layoutAt = nowMs();
      try { relayoutSp(force); } catch (err) { window.__spLayoutError = String((err && err.stack) || err); }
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

  function relayoutSp(force) {
    const bar = document.getElementById('fp-office-bar');
    const body = document.querySelector('.ribbon-body');
    if (!bar || !body) return;
    /* a tab click and the band re-render are two different moments: measuring in
       between sizes the new model against the old tab's groups (all missing → a
       bogus stage). Wait for the band that belongs to the active tab. */
    const startBand = !!body.querySelector('.rb-font-name');
    if (startBand === insertMode()) {
      if (bandWait++ < 25) scheduleSp();
      return;
    }
    bandWait = 0;
    const avail = window.innerWidth;
    const firstRun = stage < 0;
    /* a tab switch lands on the state that already fits (no fold animation) */
    const quiet = firstRun || nowMs() < quietUntil;
    document.body.classList.toggle('sp-start', !insertMode());
    document.body.classList.toggle('sp-tight', avail < 640);
    // a command still in flight must not take part in the measurement, and a
    // stale transform would be read back as a real position
    settleMotion();
    if (insertMode()) {
      ensureInsertMore();
    } else {
      ensureBand();
      // a re-render can drop the injected controls for a moment: measuring then
      // would fold into nothing (the ghost would streak to the left of the band)
      if (!moreBtn || !moreBtn.isConnected) {
        if (bandWait++ < 25) scheduleSp();
        return;
      }
    }
    document.body.classList.add('sp-measuring');
    const freeNow = () => avail - Math.ceil(bar.getBoundingClientRect().width) - 2;
    const max = maxStage();
    const widths = [];
    let target = max;
    try {
      for (let n = 0; n <= max; n++) {
        applyStageClasses(n);
        void body.offsetWidth;
        widths.push(spNativeWidth());
      }
      for (let n = 0; n <= max; n++) {
        if (widths[n] <= freeNow()) { target = n; break; }
      }
      if (widths[max] >= widths[0] - 1) target = 0;
    } finally {
      document.body.classList.remove('sp-measuring');
    }
    const prev = firstRun ? 0 : stage;
    if (!firstRun && target < prev && widths[target] > freeNow() - 12) target = prev;
    applyStageClasses(prev);
    if (target !== prev && !quiet) closeMenu();
    applyStage(target, prev, quiet);
    document.body.dataset.spDensity = String(target);
    window.__spLastLayout = { avail, free: freeNow(), widths, target, prev, mode: insertMode() ? 'insert' : 'start' };
    syncChrome();
    syncFormatIcons();
  }

  function pressTab(name) {
    const btn = tabButton(name);
    if (!btn) return;
    closeMenu();
    const root = document.querySelector('.ribbon-collapsible');
    const collapsed = Boolean(root && root.classList.contains('ribbon-collapsed'));
    if (!collapsed && btn.classList.contains('active')) return;
    // the bar's tab highlight follows the click at once, so the band model
    // (开始 ↔ 插入) is already the new one when the band is re-measured
    for (const tab of document.querySelectorAll('#fp-office-bar .fp-tab')) {
      tab.classList.toggle('on', tab.dataset.fpTab === name);
    }
    btn.click();
    // switching tabs is not a resize: the new band appears already folded
    stage = -1;
    quietUntil = nowMs() + 900;
    setTimeout(() => {
      if (root && !root.classList.contains('ribbon-collapsed') && !root.classList.contains('ribbon-compact')) dispatchCompact();
      syncActive();
      syncChrome();
      // the band re-renders with the new tab's groups: re-attach the merged
      // controls and re-measure once it settles
      ensureBand();
      scheduleSp(true);
      setTimeout(() => { ensureBand(); scheduleSp(true); }, 420);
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

    // Fixed bottom-right presenter-view button (see the CSS block above).
    if (!document.getElementById('fp-presenter-btn')) {
      const present = document.createElement('button');
      present.id = 'fp-presenter-btn';
      present.title = '演示者视图 (F5)';
      present.setAttribute('aria-label', '演示者视图');
      present.innerHTML = '<svg viewBox="0 0 20 20" width="18" height="18" fill="none" '
        + 'stroke="currentColor" stroke-width="1.4"><rect x="2.5" y="3.5" width="15" height="9.5" rx="1.5"/>'
        + '<path d="M7 16.5h6M10 13v3.5"/><circle cx="15.6" cy="6.4" r="1.7" fill="currentColor" stroke="none"/></svg>';
      present.addEventListener('click', () => startPresenter());
      document.body.appendChild(present);
    }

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

    // F5 / Shift+F5 start the engine's own full-screen show on this screen; with
    // a second display connected the show belongs on that one instead, so the
    // key is taken over (capture phase, before the engine's window listener) and
    // runs 演示者视图.
    window.addEventListener('keydown', (event) => {
      if (event.key !== 'F5' || event.ctrlKey || event.metaKey || event.altKey) return;
      if (!hasSecondDisplay()) return;
      if (document.querySelector('.slideshow, .presenter')) return;
      event.preventDefault();
      event.stopImmediatePropagation();
      startShow(!event.shiftKey);
    }, true);

    syncActive();
    syncChrome();
    syncShowState();
    hideNativeOnlyCommands();
    ensureBand();
    syncFormatIcons();
    scheduleSp(true);
    window.addEventListener('resize', () => { syncChrome(); scheduleSp(false, true); });
    // React mounts/unmounts the show's full-screen stage and the context-menu /
    // picture-format toolbar on the app root: watch the whole body so the bar hides
    // with the show's first painted frame, and the removed commands vanish as soon
    // as their node is committed (before the next paint).
    if (typeof MutationObserver === 'function') {
      new MutationObserver(() => { syncShowState(); hideNativeOnlyCommands(); }).observe(document.body, { childList: true, subtree: true });
    }
    // the engine re-renders the command band on tab/selection changes; re-attach
    // the merged controls if one of those renders replaced them
    const band = document.querySelector('.ribbon-body');
    if (band && typeof MutationObserver === 'function') {
      new MutationObserver(() => { ensureBand(); syncChrome(); }).observe(band, { childList: true, subtree: true });
    }
    if (typeof ResizeObserver === 'function' && document.querySelector('.ribbon')) {
      const ro = new ResizeObserver(() => syncChrome());
      ro.observe(document.querySelector('.ribbon'));
    }
    window.addEventListener('resize', syncChrome);
    document.addEventListener('selectionchange', syncFormatIcons);
    if (document.fonts?.ready) document.fonts.ready.then(syncChrome).catch(() => {});
    // fallback poll: covers show-state changes the observer cannot see (e.g. an
    // overlay that re-renders without touching the body child list)
    let lastWidth = window.innerWidth;
    setInterval(() => {
      syncActive();
      syncShowState();
      hideNativeOnlyCommands();
      syncFormatIcons();
      if (window.innerWidth !== lastWidth) { lastWidth = window.innerWidth; scheduleSp(); }
      // a re-render of the band (React) drops the folded classes: re-apply them
      else if (stage > 0 && document.querySelectorAll('.fp-collapsed').length < Math.min(stage, maxStage())) {
        ensureBand();
        scheduleSp();
      }
    }, 700);
    setTimeout(() => { syncChrome(); window.dispatchEvent(new Event('resize')); }, 400);
    setTimeout(() => { syncChrome(); window.dispatchEvent(new Event('resize')); }, 1500);
    // see word.js: reveal the engine ribbon only once FileMeow's band is ready
    requestAnimationFrame(() => document.body.classList.add('fp-ready'));
    return true;
  }

  let tries = 0;
  const timer = setInterval(() => {
    tries += 1;
    if (buildBar() || tries > 120) clearInterval(timer);
  }, 400);
})();
