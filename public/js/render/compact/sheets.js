/* FileMeow lite chrome — Sheets (Univer 0.25.1 engine).
   A small FileMeow bar replaces the heavy ribbon tab row. Only the commands the
   app needs stay visible: save/undo/redo, 开始/插入/数据 tabs and font controls.
   Find/replace, clipboard, superscript/subscript and font-size stepping are
   removed because they are not part of the FileMeow Office feature set. */
(() => {
  if (window.__fpLite === 'sheets') return;
  window.__fpLite = 'sheets';

  const TABS = ['开始', '插入', '数据'];
  const BAR_H = 33;

  const saveIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="M3 2.5h7.5L13 5v8.5H3z"/><path d="M5.5 2.5v3.5h5V2.5M5.5 13.5V9h5v4.5"/></svg>';
  const undoIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="M6 4 2.5 7.5 6 11"/><path d="M2.5 7.5H10a3.5 3.5 0 0 1 0 7H8"/></svg>';
  const redoIcon = '<svg viewBox="0 0 16 16" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.4"><path d="m10 4 3.5 3.5L10 11"/><path d="M13.5 7.5H6a3.5 3.5 0 0 0 0 7h2"/></svg>';

  const all = () => [...document.querySelectorAll('button, [role="button"]')].filter((b) => !b.closest('#fp-office-bar'));
  const byAria = (prefix) => all().find((b) => (b.getAttribute('aria-label') || '').startsWith(prefix)) || null;
  const byText = (text) => all().find((b) => (b.textContent || '').trim() === text) || null;
  const saveButton = () => byAria('保存') || byText('保存');
  const undoButton = () => byAria('撤销') || byText('撤销');
  const redoButton = () => byAria('重做') || byAria('恢复') || byText('重做') || byText('恢复');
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
      #root { margin-top: ${BAR_H}px !important; height: calc(100% - ${BAR_H}px) !important; }
      /* The Univer shell sizes itself with 100vh; inside the pushed-down root that
         overflows the webview by the bar height and clips the sheet tabs at the
         bottom. Constrain it to the root and drop Univer's own status bar (the
         FileMeow status bar below the webview already shows the sheet info/zoom). */
      .app-shell { height: 100% !important; max-height: 100% !important; }
      .app-shell > .status-bar, .app-shell footer.status-bar { display: none !important; }
      #fp-office-bar {
        position: fixed; top: 0; left: 0; right: 0; height: ${BAR_H}px; z-index: 2147483000;
        display: flex; align-items: stretch; gap: 2px; padding: 2px 8px 1px; box-sizing: border-box;
        background: var(--chrome-bg, var(--surface, #1e1e1e));
        color: var(--text, #e4e4e4);
        border-bottom: 1px solid var(--border, #3a3a3a);
        font: 12.5px/1 "Segoe UI", "Microsoft YaHei", sans-serif; user-select: none;
      }
      #fp-office-bar .fp-ico {
        width: 28px; height: 28px; padding: 0; border: 0; border-radius: 4px;
        background: transparent; color: inherit; cursor: pointer; flex: none;
        align-self: center;
        display: inline-flex; align-items: center; justify-content: center;
      }
      #fp-office-bar .fp-ico:hover { background: var(--bg-hover, #333); }
      #fp-office-bar .fp-tab {
        align-self: stretch; display: inline-flex; align-items: center;
        padding: 0 10px; border: 0; border-radius: 0; background: transparent;
        border-bottom: 2px solid transparent; box-sizing: border-box;
        color: var(--text-secondary, #a0a0a0); cursor: pointer;
        font: inherit; white-space: nowrap;
      }
      #fp-office-bar .fp-tab:hover { color: var(--text, #e4e4e4); }
      #fp-office-bar .fp-tab.on {
        background: transparent; color: var(--accent, #52c082);
        border-bottom-color: var(--accent, #52c082);
      }
      #fp-office-bar .fp-sep { width: 1px; height: 16px; margin: 0 5px; background: var(--border, #3a3a3a); align-self: center; flex: none; }
      #fp-office-bar .fp-grow { flex: 1 1 auto; }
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
      <span class="fp-grow"></span>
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

    // Ctrl+Z / Ctrl+Y: route to the editor's own undo/redo commands. Text
    // inputs keep native undo so formula/name edits are unaffected.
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
    setInterval(syncActive, 700);
    setTimeout(() => { window.dispatchEvent(new Event('resize')); }, 400);
    setTimeout(() => { window.dispatchEvent(new Event('resize')); }, 1500);
    return true;
  }

  let tries = 0;
  const timer = setInterval(() => {
    tries += 1;
    if (buildBar() || tries > 120) clearInterval(timer);
  }, 400);
})();
