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
        font: 12.5px/1 "Segoe UI Variable Text", "Noto Sans SC", "Microsoft YaHei UI", sans-serif; user-select: none;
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

  /* ==================================================== conditional formatting
     Univer imports cells/styles/tables from the workbook but not the
     <conditionalFormatting> blocks, so data bars and highlighted cells vanished
     while Excel showed them. The shell parses the file (render/cf.js) and calls
     __fpApplyCF(payload); the rules are added straight to Univer's conditional
     formatting rule model (not through the command service, so opening a file
     never pollutes the undo stack or marks the tab dirty). */
  let cfPayload = null;
  let cfApplied = false;
  let cfTimer = 0;

  function findUniverApi() {
    const roots = [document.getElementById('root'), document.querySelector('.app-shell'), document.body];
    for (const root of roots) {
      if (!root) continue;
      const key = Object.keys(root).find((k) => k.startsWith('__reactContainer') || k.startsWith('__reactFiber'));
      if (!key || !root[key]) continue;
      let found = null;
      const seen = new Set();
      const walk = (fiber, depth) => {
        if (!fiber || typeof fiber !== 'object' || seen.has(fiber) || depth > 60 || found) return;
        seen.add(fiber);
        let hook = fiber.memoizedState;
        let hi = 0;
        while (hook && typeof hook === 'object' && hi < 200) {
          const state = hook.memoizedState;
          if (state && typeof state === 'object' && state.current && state.current.univerAPI) { found = state.current.univerAPI; return; }
          hook = hook.next;
          hi++;
        }
        walk(fiber.child, depth + 1);
        walk(fiber.sibling, depth + 1);
      };
      walk(root[key], 0);
      if (found) return found;
    }
    return null;
  }
  // Exposed for the native/WebView2 integration and its end-to-end checks:
  // the compact toolbar already owns this lookup helper.
  window.__fpUniverApi = findUniverApi;

  function cfvoValue(v) {
    const value = v && v.value !== null && v.value !== undefined && v.value !== '' ? Number(v.value) : null;
    switch (v && v.type) {
      case 'min': return { type: 'min' };
      case 'max': return { type: 'max' };
      case 'percent': return { type: 'percent', value: value ?? 0 };
      case 'percentile': return { type: 'percentile', value: value ?? 0 };
      case 'formula': return { type: 'formula', value: String(v.value ?? '') };
      default: return { type: 'num', value: value ?? 0 };
    }
  }

  function applyDxfStyle(builder, dxf) {
    if (!dxf || typeof builder.setBackground !== 'function') return builder;
    try {
      if (dxf.fill) builder.setBackground(dxf.fill);
      if (dxf.font?.color) builder.setFontColor(dxf.font.color);
      if (dxf.font?.bold) builder.setBold(true);
      if (dxf.font?.italic) builder.setItalic(true);
      if (dxf.font?.underline) builder.setUnderline(true);
      if (dxf.font?.strike) builder.setStrikethrough(true);
    } catch { /* the rule type has no text style (data bar / colour scale) */ }
    return builder;
  }

  function buildCfRule(ws, rule) {
    const factory = ws.newConditionalFormattingRule();
    const values = (rule.formulas || []).map(Number);
    let chain = null;
    switch (rule.type) {
      case 'dataBar':
        chain = factory.setDataBar({
          min: cfvoValue(rule.dataBar?.cfvo?.[0]),
          max: cfvoValue(rule.dataBar?.cfvo?.[1]),
          positiveColor: rule.dataBar?.color || '#638EC6',
          isGradient: rule.dataBar?.gradient !== false,
          isShowValue: rule.dataBar?.showValue !== false,
        });
        break;
      case 'colorScale': {
        const thresholds = rule.colorScale?.cfvo || [];
        const colors = rule.colorScale?.colors || [];
        const config = thresholds.map((v, i) => ({
          index: i === 0 ? 0 : i === thresholds.length - 1 ? 100 : 50,
          color: colors[i] || '#FFFFFF',
          value: cfvoValue(v),
        }));
        chain = config.length >= 2 ? factory.setColorScale(config) : null;
        break;
      }
      case 'top10':
        chain = factory.setRank({ value: rule.rank || 10, isBottom: !!rule.bottom, isPercent: !!rule.percent });
        break;
      case 'duplicateValues': chain = factory.setDuplicateValues(); break;
      case 'uniqueValues': chain = factory.setUniqueValues(); break;
      case 'containsBlanks': chain = factory.whenCellEmpty(); break;
      case 'notContainsBlanks': chain = factory.whenCellNotEmpty(); break;
      case 'containsText': chain = factory.whenTextContains(rule.text || ''); break;
      case 'notContainsText': chain = factory.whenTextDoesNotContain(rule.text || ''); break;
      case 'beginsWith': chain = factory.whenTextStartsWith(rule.text || ''); break;
      case 'endsWith': chain = factory.whenTextEndsWith(rule.text || ''); break;
      case 'cellIs':
        switch (rule.operator) {
          case 'greaterThan': chain = factory.whenNumberGreaterThan(values[0]); break;
          case 'greaterThanOrEqual': chain = factory.whenNumberGreaterThanOrEqualTo(values[0]); break;
          case 'lessThan': chain = factory.whenNumberLessThan(values[0]); break;
          case 'lessThanOrEqual': chain = factory.whenNumberLessThanOrEqualTo(values[0]); break;
          case 'equal': chain = factory.whenNumberEqualTo(values[0]); break;
          case 'notEqual': chain = factory.whenNumberNotEqualTo(values[0]); break;
          case 'between': chain = factory.whenNumberBetween(values[0], values[1]); break;
          case 'notBetween': chain = factory.whenNumberNotBetween(values[0], values[1]); break;
          default: chain = null;
        }
        break;
      case 'expression':
        chain = rule.formula ? factory.whenFormulaSatisfied(String(rule.formula).replace(/^=/, '')) : null;
        break;
      default:
        chain = null; // icon sets / time periods are not mapped
    }
    if (!chain) return null;
    applyDxfStyle(chain, rule.dxf);
    chain.setRanges(rule.ranges);
    return chain.build();
  }

  /** Show the sheet Excel had active when the file was saved. The editor may
      restore its own last sheet after we apply the rules, so retry briefly. */
  function activateSavedSheet(wb, name, attempt = 0) {
    if (!name || attempt > 6) return;
    let current = '';
    try { current = wb.getActiveSheet?.()?.getSheetName?.() || ''; } catch { current = ''; }
    if (current === name) return;
    try {
      const target = wb.getSheetByName(name);
      if (target) {
        if (typeof wb.setActiveSheet === 'function') wb.setActiveSheet(target);
        else target.activate?.();
      }
    } catch { /* sheet not ready yet */ }
    setTimeout(() => activateSavedSheet(wb, name, attempt + 1), 400 + attempt * 200);
  }

  function applyConditionalFormatting() {
    if (!cfPayload || cfApplied) return;
    const api = findUniverApi();
    if (!api) return;
    const wb = api.getActiveWorkbook?.();
    if (!wb) return;
    const sheetList = wb.getSheets?.() || [];
    if (!sheetList.length) return;
    const first = cfPayload.sheets[0]?.name;
    if (first && !wb.getSheetByName(first)) return;
    let added = 0;
    for (const sheet of cfPayload.sheets) {
      const ws = wb.getSheetByName(sheet.name);
      if (!ws) continue;
      let existing = [];
      try { existing = ws.getConditionalFormattingRules?.() || []; } catch { existing = []; }
      if (existing.length) continue; // don't double up on re-injection
      const model = typeof ws._getConditionalFormattingRuleModel === 'function' ? ws._getConditionalFormattingRuleModel() : null;
      const unitId = wb.getId?.() || wb.getUnitId?.();
      for (const rule of sheet.rules) {
        let built = null;
        try { built = buildCfRule(ws, rule); } catch (err) { console.warn('[filemeow] conditional format skipped', rule.type, err); }
        if (!built) continue;
        try {
          if (model && unitId && typeof model.addRule === 'function') model.addRule(unitId, ws.getSheetId(), built);
          else ws.addConditionalFormattingRule(built);
          added++;
        } catch (err) {
          console.warn('[filemeow] conditional format failed', rule.type, err);
        }
      }
      try { ws.refreshCanvas?.(); } catch { /* older renderer */ }
    }
    if (first && !cfPayload.sheets.length) cfApplied = true;
    if (added > 0 || cfPayload.sheets.length === 0) {
      cfApplied = true;
      activateSavedSheet(wb, cfPayload.activeSheet, 0);
    }
  }

  window.__fpApplyCF = (payload) => {
    if (!payload || (!payload.sheets?.length && !payload.activeSheet)) return false;
    cfPayload = payload;
    cfApplied = false;
    clearInterval(cfTimer);
    let ticks = 0;
    cfTimer = setInterval(() => {
      ticks++;
      applyConditionalFormatting();
      if (cfApplied || ticks > 120) clearInterval(cfTimer);
    }, 250);
    setTimeout(() => { applyConditionalFormatting(); }, 400);
    setTimeout(() => { applyConditionalFormatting(); }, 1500);
    return true;
  };

  /* Unsaved-dot support: the main process compares this signature with the last
     state the editor reported as saved, so undoing an edit back to the saved
     workbook clears the amber dot (the editor's own journal counter is sticky).
     Conditional-formatting resources are excluded: FileMeow injects them at load
     and they must not look like a user edit. */
  function hashString(text) {
    let h = 0x811c9dc5;
    for (let i = 0; i < text.length; i++) {
      h ^= text.charCodeAt(i);
      h = (h + ((h << 1) + (h << 4) + (h << 7) + (h << 8) + (h << 24))) >>> 0;
    }
    return text.length.toString(36) + ':' + h.toString(36);
  }

  let sheetRevision = 0;
  let revisionHooked = false;
  function hookRevision() {
    if (revisionHooked) return;
    const api = findUniverApi();
    if (!api || typeof api.onCommandExecuted !== 'function') return;
    revisionHooked = true;
    try { api.onCommandExecuted(() => { sheetRevision++; }); } catch { revisionHooked = false; }
  }

  window.__fpRev = () => {
    hookRevision();
    return sheetRevision;
  };

  window.__fpDocHash = () => {
    hookRevision();
    const api = findUniverApi();
    const wb = api?.getActiveWorkbook?.();
    if (!wb?.getSnapshot) return null;
    try {
      const snapshot = wb.getSnapshot();
      if (Array.isArray(snapshot?.resources)) {
        const filtered = snapshot.resources.filter((resource) => !/CONDITIONAL_FORMATTING/i.test(String(resource?.name || '')));
        return hashString(JSON.stringify({ ...snapshot, resources: filtered }));
      }
      return hashString(JSON.stringify(snapshot));
    } catch { return null; }
  };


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
