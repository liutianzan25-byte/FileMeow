import { $, $$, el, esc, baseName, dirName, joinPath, pathParts, fmtBytes, fmtTime, clamp, debounce, samePath, countWords } from './util.js';
import { icon, hydrateIcons, fileKind, isTextFile } from './icons.js';
import { api } from './api.js';
import {
  state, on, activeTab, makeTab, addTab, setActive, closeTab, updateTab, touchTab,
  pushRecent, trimRecentStore, visibleRecents, setSettings, setUI, persistConfig, persistSession, readSession,
  recentDays, restoreDays, sessionRestorable, rangeDaysLabel,
} from './state.js';
import { toast, ctxMenu, modal, confirmDialog, emptyState } from './ui.js';
import * as editor from './editor.js';
import * as preview from './preview.js';
import * as sidebar from './sidebar.js';
import * as quick from './quickopen.js';
import { officeViewForTab, releaseOfficeTab, pruneOfficeViews } from './render/office.js';
import { revealPath, copyPath, renameEntry, duplicateEntry, deleteEntry, bookmarkEntry, showFileInfo, entryContextMenu } from './ops.js';

const dom = {};
let sse = null;
let watched = new Set();
let cursorInfo = { line: 1, ch: 1, sel: 0, lines: 0 };
let saving = false;
let lastActivatedId = null;

/* ============================================================ tab drag state */
// Pointer drag replaces the old HTML5 tab drag. A tab only becomes "dragged"
// after moving TAB_DRAG_THRESHOLD px, so plain clicks keep working. Pulling the
// tab TEAR_OFF_DISTANCE px below the tab bar arms the tear-off gesture.
const TAB_DRAG_THRESHOLD = 4;
const TEAR_OFF_DISTANCE = 40;
const EASE_TAB = 'cubic-bezier(.22,.68,.32,1)';
const EASE_SPRING = 'cubic-bezier(.34,1.56,.64,1)';
// Torn-off windows boot with ?detach=1&file=... ; they own exactly one file.
const DETACHED = new URLSearchParams(location.search).get('detach') === '1';
const DETACHED_FILE = DETACHED ? new URLSearchParams(location.search).get('file') : null;
let tabDrag = null;
let pendingTabsRender = false;
let suppressTabClick = false;


// A tab is source-editable only when its content really is text. PDF, Office,
// archives and everything else stay preview-only, so the UI must not offer
// source/split actions for them.
function tabIsText(tab) {
  if (!tab) return false;
  if (tab.meta) return tab.meta.kind === 'text' && isTextFile(tab.name, tab.ext);
  return isTextFile(tab.name, tab.ext);
}

// Plain text and programming files open straight in the editor: their preview
// is only a read-only copy of the same text, and requiring an extra 「编辑」
// click (or source toggle) just to start typing was needless. Markdown/HTML/
// JSON/CSV/Notebook still open in their rich preview.
const SOURCE_DEFAULT_KINDS = new Set(['text', 'code', 'js', 'ts', 'py', 'shell', 'db', 'config', 'log', 'css']);
function defaultModeFor(ext, name) {
  let kind = 'text';
  try { kind = fileKind(name || '', ext).kind; } catch { /* fall back to preview */ }
  return SOURCE_DEFAULT_KINDS.has(kind) ? 'source' : 'preview';
}

// What kind of print job the active tab needs: office (embedded editor print),
// pdf (rendered page by page), html (whole page), or plain text-ish content
// (print preview window built from the rendered text/markdown/table).
function printKindFor(tab) {
  if (!tab || tab.loading || tab.error) return null;
  const ext = String(tab.ext || '').toLowerCase();
  if (['docx', 'xlsx', 'xlsm', 'pptx'].includes(ext)) return 'office';
  if (ext === 'pdf') return 'pdf';
  if (['html', 'htm'].includes(ext)) return 'html';
  if (tabIsText(tab) && tab.path) return 'text';
  return null;
}

const OFFICE_EXT = ['docx', 'xlsx', 'xlsm', 'pptx'];

function isOfficeTab(tab) {
  return !!tab && OFFICE_EXT.includes(String(tab.ext || '').toLowerCase());
}

/* ============================================================ boot */
async function boot() {
  cacheDom();
  hydrateIcons(document);

  let bootData;
  try {
    bootData = await api.bootstrap();
  } catch (err) {
    document.body.innerHTML = '';
    document.body.append(el('div', { style: { padding: '60px', maxWidth: '620px', margin: '0 auto', color: '#e8ecf2', font: '14px/1.8 system-ui' } },
      el('h1', { text: '无法连接到本地服务', style: { fontSize: '20px', color: '#f2685f' } }),
      el('p', { text: err.message }),
      el('p', { text: '请确认 FileMeow 服务正在运行（双击 启动FileMeow.cmd，或执行 npm start）。' }),
    ));
    return;
  }
  state.boot = bootData;

  const cfg = bootData.config || {};
  if (cfg.settings) Object.assign(state.settings, cfg.settings);
  state.settings.recentDays = recentDays();
  state.settings.restoreDays = restoreDays();
  state.recents = trimRecentStore(cfg.recent);
  if (recentDays() <= 0) state.recents = [];
  state.bookmarks = Array.isArray(cfg.bookmarks) ? cfg.bookmarks : [];

  // A torn-off window owns exactly one file: it skips session restore and the
  // welcome sample, and it must not overwrite the main window's saved session.
  if (DETACHED) state.suppressSession = true;
  const session = DETACHED ? null : readSession();
  // There is no persistent "workspace" concept anymore. The explorer/quick
  // open simply start at the user's home folder and follow the last folder
  // opened with the 打开文件夹 button.
  state.activeRoot = bootData.home || bootData.cwd || null;
  if (session) {
    state.ui.sidebarWidth = session.sidebarWidth || state.ui.sidebarWidth;
    state.ui.sidebarView = session.sidebarView || 'explorer';
    state.ui.splitRatio = session.splitRatio || state.ui.splitRatio;
  }
  // The explorer is always closed on launch; it is a deliberate, temporary tool
  // (Ctrl+B / Ctrl+Shift+E) rather than a permanent left rail.
  state.ui.sidebarVisible = false;

  applyTheme(state.settings.theme);
  applySettingsToDom();
  applyLayout();

  preview.initPreview(dom.panePreview);
  sidebar.initSidebar({ body: dom.sidebarBody, headEl: dom.sidebarTitle, actionsEl: dom.sidebarActions, footEl: dom.sidebarFoot });
  quick.initQuickOpen({ palette: dom.palette, scrimEl: dom.scrim, commands: buildCommands() });

  await editor.initEditor(dom.paneSource, {
    onChange: onEditorChange,
    onSave: () => saveActive(),
    onCursor: (info) => { cursorInfo = info; renderStatus(activeTab()); },
    onSettings: (patch) => applySetting(patch),
  });

  wireChrome();
  wireKeys();
  wireWheelZoom();
  wireDragDrop();
  wireSplitters();
  wireTabsWheel();
  wireEvents();
  wireDesktop();
  wireOfficeDirty();
  wireCloseHandshake();

  sidebar.renderView(state.ui.sidebarView);
  syncActivityBar();
  renderWelcome();
  renderTabs();
  renderStatus(null);
  dom.welcome.classList.add('is-visible');

  connectEvents();

  // "打开新文件时顺便打开以前未关闭的文件": only tabs from a session that was
  // last saved within the configured restore range come back. Sessions written
  // before savedAt existed are restored once and get a timestamp on next save.
  const restore = sessionRestorable(session)
    ? (session.tabs || []).filter((t) => t.path).slice(0, 12)
    : [];
  if (DETACHED_FILE) {
    // A torn-off window restores exactly the tab it was torn from; pin its mode
    // here instead of re-deriving it from the extension.
    const detName = baseName(DETACHED_FILE);
    const detExt = (detName.includes('.') ? detName.split('.').pop() : '').toLowerCase();
    await openFile(DETACHED_FILE, { quiet: true, mode: defaultModeFor(detExt, detName) }).catch(() => {});
  } else if (restore.length) {
    for (const t of restore) {
      // A code/text tab restored from an older session must not come back as the
      // read-only code preview; text and programming files belong in the editor.
      const restName = baseName(t.path);
      const restExt = String(restName).split('.').pop().toLowerCase();
      const restMode = t.mode === 'preview' && defaultModeFor(restExt, restName) === 'source' ? 'source' : t.mode;
      await openFile(t.path, { mode: restMode, activate: false, quiet: true });
    }
    const target = state.tabs.find((t) => t.path === session.activePath) || state.tabs[0];
    if (target) setActive(target.id);
  } else {
    const sample = joinPath(bootData.cwd, 'samples/欢迎使用.md', bootData.sep);
    await openFile(sample, { quiet: true }).catch(() => {});
  }

  // Files can be opened (drag & drop / desktop menu) before boot wires its events;
  // make sure the active tab is really rendered before declaring the UI ready.
  const bootTab = activeTab();
  if (bootTab && lastActivatedId !== bootTab.id) {
    dom.welcome.classList.remove('is-visible');
    activate(bootTab);
  }

  // File passed via Windows "Open with" / command line: retrieve it after the
  // renderer is fully booted so the IPC message cannot race the app startup.
  try {
    const pendingFile = await window.peekDesktop?.takeOpenFile?.();
    if (pendingFile) await openFile(pendingFile, { quiet: true }).catch(() => {});
  } catch { /* not running in desktop shell */ }

  window.__peekReady = true;
  window.__peekBootAt = Math.round(performance.now());
  // Tell the main process the torn-off window has its file loaded; it will
  // grow the window open (bounds + opacity animation) only now, so there is
  // no white/empty flash.
  if (DETACHED) window.peekDesktop?.detachedReady?.();
}

function cacheDom() {
  const ids = ['app', 'omnibox', 'btn-theme', 'btn-shortcuts',
    'activitybar', 'sidebar', 'sidebar-title', 'sidebar-actions', 'sidebar-body', 'sidebar-foot', 'splitter-sidebar',
    'workspace', 'tabbar', 'tabs', 'mode-seg', 'btn-new-tab', 'path-tools', 'viewport',
    'pane-preview', 'splitter-pane', 'pane-source', 'welcome', 'statusbar', 'scrim', 'palette', 'ctxmenu', 'toasts', 'modal-root', 'dropveil'];
  for (const id of ids) dom[id.replace(/-([a-z])/g, (_, c) => c.toUpperCase())] = document.getElementById(id);
}

/* ============================================================ theme / layout */
function applyTheme(theme) {
  document.documentElement.dataset.theme = theme;
  const link = document.getElementById('hljs-theme');
  if (link) link.href = theme === 'light' ? 'vendor/hljs/github.css' : 'vendor/hljs/github-dark.css';
  dom.btnTheme.innerHTML = icon(theme === 'light' ? 'sun' : 'moon');
  dom.btnTheme.title = theme === 'light' ? '切换到深色 (Ctrl+Shift+L)' : '切换到浅色 (Ctrl+Shift+L)';
  editor.applyTheme();
  // Keep the embedded Office editors in the same theme. They live in webviews
  // with their own document, so the CSS variable does not reach them.
  try { window.peekDesktop?.setOfficeTheme?.(theme); } catch { /* browser mode */ }
  // WebView2: the editor is an iframe served by the local host, so the change is
  // pushed through the office event stream (the shim's onThemeChanged).
  if (window.chrome?.webview) api.officeTheme(theme).catch(() => {});
}

function applySettingsToDom() {
  editor.applySettings();
}

function applyLayout() {
  document.documentElement.style.setProperty('--sb-w', `${state.ui.sidebarWidth}px`);
  dom.sidebar.classList.toggle('is-hidden', !state.ui.sidebarVisible);
  dom.splitterSidebar.style.display = state.ui.sidebarVisible ? '' : 'none';
  dom.viewport.style.setProperty('--split-w', `${Math.round(state.ui.splitRatio * 100)}%`);
}

function applySetting(patch) {
  const themeChanged = patch.theme && patch.theme !== state.settings.theme;
  setSettings(patch);
  applySettingsToDom();
  if (themeChanged) applyTheme(state.settings.theme);
  const tab = activeTab();
  // Office previews are live editor webviews: reloading them for a theme change
  // would throw away unsaved edits. They follow the theme through the IPC channel.
  const officeTab = tab && ['xlsx', 'xlsm', 'docx', 'pptx'].includes(String(tab.ext || '').toLowerCase());
  if (tab && !officeTab && tab.mode !== 'source' && (patch.fontSize || patch.mdWidth || patch.wordWrap || patch.theme)) {
    preview.renderActive(tab, { keepScroll: true });
  }
  if (patch && patch.recentDays !== undefined) {
    // The welcome page mirrors the same history range; repaint it even while
    // the settings view is covering the sidebar.
    if (!state.tabs.length) renderWelcome();
    if (state.ui.sidebarView === 'recent') sidebar.renderView('recent');
  }
  if (state.ui.sidebarView === 'settings') sidebar.renderView('settings');
}

/* ============================================================ tabs */
function renderTabs() {
  // Rebuilding the strip mid-drag would replace the dragged node and break
  // pointer capture; defer the render until the drag finishes.
  if (tabDrag) { pendingTabsRender = true; return; }
  dom.tabs.innerHTML = '';
  for (const tab of state.tabs) dom.tabs.append(tabNode(tab));
  dom.btnNewTab.disabled = false;
  dom.tabbar.classList.toggle('is-empty', !state.tabs.length);
  const active = dom.tabs.querySelector('.tab.is-active');
  if (active) requestAnimationFrame(() => revealTab(active, false));
}

/** Keep the active tab inside the visible part of the scrollable strip. */
function revealTab(node, smooth = true) {
  if (!node || !dom.tabs) return;
  const strip = dom.tabs;
  const nr = node.getBoundingClientRect();
  const sr = strip.getBoundingClientRect();
  if (nr.left >= sr.left - 1 && nr.right <= sr.right + 1) return;
  const delta = nr.right > sr.right ? nr.right - sr.right : nr.left - sr.left;
  try {
    strip.scrollBy({ left: Math.round(delta), behavior: smooth ? 'smooth' : 'auto' });
  } catch {
    strip.scrollLeft += Math.round(delta);
  }
}

/** Mouse-wheel over the tab strip scrolls it sideways when it overflows. */
function wireTabsWheel() {
  if (!dom.tabs) return;
  dom.tabs.addEventListener('wheel', (event) => {
    if (event.ctrlKey) return; // Ctrl+wheel is editor zoom elsewhere
    const strip = dom.tabs;
    if (strip.scrollWidth <= strip.clientWidth + 1) return;
    const delta = Math.abs(event.deltaX) > Math.abs(event.deltaY) ? event.deltaX : event.deltaY;
    if (!delta) return;
    strip.scrollLeft += delta;
    event.preventDefault();
  }, { passive: false });
}

function flushPendingTabsRender() {
  if (!pendingTabsRender || tabDrag) return;
  pendingTabsRender = false;
  renderTabs();
}

function tabNode(tab) {
  const k = fileKind(tab.name, tab.ext);
  const node = el('div', {
    class: `tab${tab.id === state.activeId ? ' is-active' : ''}${tab.dirty ? ' is-dirty' : ''}`,
    dataset: { id: tab.id },
    title: tab.path || tab.name,
    onpointerdown: (e) => beginTabPointer(e, tab.id, node),
    onclick: (e) => { if (!e.target.closest('.tab-close')) setActive(tab.id); },
    onauxclick: (e) => { if (e.button === 1) { e.preventDefault(); requestClose(tab.id); } },
    oncontextmenu: (e) => { e.preventDefault(); tabMenu(e, tab); },
  },
    el('span', { class: 'tab-ico', style: { color: k.color }, html: icon(tab.loading ? 'refresh' : k.icon) }),
    el('span', { class: 'tab-name', text: tab.name }),
    el('span', { class: 'tab-dot' }),
    el('button', {
      class: 'tab-close', title: '关闭 (Ctrl+W)', html: icon('close'),
      onclick: (e) => { e.stopPropagation(); requestClose(tab.id); },
    }),
  );
  return node;
}

function patchTabNode(tab) {
  const node = dom.tabs.querySelector(`.tab[data-id="${tab.id}"]`);
  if (!node) return;
  node.classList.toggle('is-dirty', !!tab.dirty);
  node.classList.toggle('is-active', tab.id === state.activeId);
  node.classList.toggle('is-missing', !!tab.missing);
  node.querySelector('.tab-name').textContent = tab.name;
  if (tab.id === state.activeId) revealTab(node, true);
}

/* ============================================================ tab drag / tear-off */
function beginTabPointer(e, tabId, node) {
  // Mouse and pen only; ignore touches so native scrolling still works. Close
  // buttons keep their plain click behaviour.
  if (e.button !== 0 || e.pointerType === 'touch' || tabDrag) return;
  if (e.target.closest('.tab-close')) return;
  const drag = {
    pointerId: e.pointerId,
    tabId,
    node,
    tab: null,
    rect: null,
    ghost: null,
    hint: null,
    startX: e.clientX,
    startY: e.clientY,
    lastX: e.clientX,
    lastY: e.clientY,
    moved: false,
    armed: false,
    busy: false,
    startOrder: state.tabs.map((t) => t.id),
  };
  drag.onMove = (ev) => onTabPointerMove(ev);
  drag.onUp = (ev) => onTabPointerUp(ev, false);
  drag.onCancel = (ev) => onTabPointerUp(ev, true);
  drag.onBlur = () => { if (tabDrag === drag && !drag.busy) cancelTabDrag(); };
  drag.onKey = (ev) => {
    if (ev.key !== 'Escape' || tabDrag !== drag || drag.busy) return;
    ev.preventDefault();
    ev.stopPropagation();
    cancelTabDrag();
  };
  tabDrag = drag;
  window.addEventListener('pointermove', drag.onMove, true);
  window.addEventListener('pointerup', drag.onUp, true);
  window.addEventListener('pointercancel', drag.onCancel, true);
  window.addEventListener('blur', drag.onBlur);
  document.addEventListener('keydown', drag.onKey, true);
}

function detachTabPointerListeners(drag) {
  window.removeEventListener('pointermove', drag.onMove, true);
  window.removeEventListener('pointerup', drag.onUp, true);
  window.removeEventListener('pointercancel', drag.onCancel, true);
  window.removeEventListener('blur', drag.onBlur);
  document.removeEventListener('keydown', drag.onKey, true);
}

function onTabPointerMove(ev) {
  const drag = tabDrag;
  if (!drag || ev.pointerId !== drag.pointerId) return;
  drag.lastX = ev.clientX;
  drag.lastY = ev.clientY;
  if (!drag.moved) {
    if (Math.hypot(ev.clientX - drag.startX, ev.clientY - drag.startY) < TAB_DRAG_THRESHOLD) return;
    startTabDrag(drag, ev);
  }
  if (!drag.moved || drag.busy) return;
  ev.preventDefault();
  updateTabDrag(drag, ev);
}

function startTabDrag(drag, ev) {
  drag.moved = true;
  drag.tab = state.tabs.find((t) => t.id === drag.tabId) || null;
  if (!drag.tab || !drag.node.isConnected) { cancelTabDrag(); return; }
  try { drag.node.setPointerCapture(ev.pointerId); } catch { /* pointer already gone */ }
  drag.rect = drag.node.getBoundingClientRect();
  document.body.classList.add('is-tab-dragging');

  // The ghost is the visual lifted tab; the original node stays in the flow as
  // the dashed drop-slot so the remaining tabs animate around it (FLIP).
  const ghost = drag.node.cloneNode(true);
  ghost.classList.remove('is-active', 'is-dragover', 'is-dirty');
  ghost.classList.add('tab-ghost');
  ghost.style.width = `${drag.rect.width}px`;
  ghost.style.height = `${drag.rect.height}px`;
  ghost.style.left = `${drag.rect.left}px`;
  ghost.style.top = `${drag.rect.top}px`;
  document.body.append(ghost);
  drag.ghost = ghost;

  drag.hint = el('div', { class: 'tab-tear-hint', text: '松开在新窗口打开' });
  document.body.append(drag.hint);

  drag.node.classList.add('is-drag-src');
  suppressTabClick = true;
  window.getSelection()?.removeAllRanges();
  updateTabDrag(drag, ev);
}

function setTearOffArmed(drag, armed) {
  drag.armed = armed;
  document.body.classList.toggle('is-tab-tearoff', armed);
  drag.hint.classList.toggle('is-on', armed);
  if (armed) {
    drag.hint.textContent = '松开在新窗口打开';
    drag.hint.classList.remove('is-nogo');
  }
}

function updateTabDrag(drag, ev) {
  const ghost = drag.ghost;
  if (!ghost) return;
  const dx = ev.clientX - drag.startX;
  const dy = ev.clientY - drag.startY;

  // Armed = pulled past the threshold below the tab bar. Hysteresis (12px)
  // keeps the feedback from flickering while the pointer hovers the line.
  const strip = dom.tabbar.getBoundingClientRect();
  const armLine = strip.bottom + TEAR_OFF_DISTANCE;
  const shouldArm = drag.armed ? ev.clientY > armLine - 12 : ev.clientY > armLine;
  if (shouldArm !== drag.armed) setTearOffArmed(drag, shouldArm);

  const tilt = drag.armed ? 2.4 : clamp(dx / 120, -1.6, 1.6);
  ghost.style.left = `${drag.rect.left + dx}px`;
  ghost.style.top = `${drag.rect.top + dy}px`;
  ghost.style.transform = `rotate(${tilt.toFixed(2)}deg) scale(${drag.armed ? 1.06 : 1.02})`;
  drag.hint.style.left = `${ev.clientX + 18}px`;
  drag.hint.style.top = `${ev.clientY + 20}px`;

  // Reordering freezes while armed for tear-off: the dashed slot stays put so
  // the user keeps a clear "home" for an aborted gesture.
  if (!drag.armed) reorderTabDrag(drag, ev.clientX);
}

// Move the dashed slot to the slot under the pointer and FLIP-glide the other
// tabs from their current visual position into their new positions.
function reorderTabDrag(drag, clientX) {
  const others = [...dom.tabs.querySelectorAll('.tab')].filter((node) => node !== drag.node);
  let index = 0;
  for (const node of others) {
    const rect = node.getBoundingClientRect();
    if (clientX > rect.left + rect.width / 2) index++;
  }
  const ref = others[index] || null;
  const next = drag.node.nextElementSibling;
  if ((ref && next === ref) || (!ref && !next)) return; // already in this slot

  const before = others.map((node) => {
    const rect = node.getBoundingClientRect();
    node._tabFlip?.cancel();
    return [node, rect];
  });
  dom.tabs.insertBefore(drag.node, ref);
  for (const [node, from] of before) {
    const shift = from.left - node.getBoundingClientRect().left;
    if (Math.abs(shift) < 0.5) continue;
    node._tabFlip = node.animate(
      [{ transform: `translateX(${shift}px)` }, { transform: 'translateX(0)' }],
      { duration: 180, easing: EASE_TAB },
    );
  }
}

function restoreTabOrder(ids) {
  const nodes = [...dom.tabs.querySelectorAll('.tab')];
  const byId = new Map(nodes.map((node) => [node.dataset.id, node]));
  const before = nodes.map((node) => [node, node.getBoundingClientRect()]);
  for (const id of ids) {
    const node = byId.get(id);
    if (node) dom.tabs.append(node);
  }
  for (const [node, from] of before) {
    const shift = from.left - node.getBoundingClientRect().left;
    if (Math.abs(shift) < 0.5) continue;
    node._tabFlip = node.animate(
      [{ transform: `translateX(${shift}px)` }, { transform: 'translateX(0)' }],
      { duration: 220, easing: EASE_TAB },
    );
  }
}

function isDropSlotValid(ev) {
  const strip = dom.tabbar.getBoundingClientRect();
  const tabsRect = dom.tabs.getBoundingClientRect();
  const nearStrip = ev.clientY >= strip.top - 30 && ev.clientY <= strip.bottom + TEAR_OFF_DISTANCE;
  const nearTabs = ev.clientX >= tabsRect.left - 56 && ev.clientX <= tabsRect.right + 56;
  return nearStrip && nearTabs;
}

function onTabPointerUp(ev, cancelled) {
  const drag = tabDrag;
  if (!drag || ev.pointerId !== drag.pointerId || drag.busy) return;
  try { drag.node.releasePointerCapture(ev.pointerId); } catch { /* already released */ }
  if (!drag.moved) { failTabDrag(drag); return; } // it was a click, not a drag
  if (cancelled) { finishTabDrag(drag, 'cancel'); return; }
  ev.preventDefault();
  if (drag.armed && drag.tab) {
    if (drag.tab.dirty) showNoGoTearOff(drag);
    else beginTearOff(drag);
    return;
  }
  finishTabDrag(drag, isDropSlotValid(ev) ? 'commit' : 'cancel');
}

function failTabDrag(drag) {
  detachTabPointerListeners(drag);
  if (tabDrag === drag) tabDrag = null;
  flushPendingTabsRender();
}

function cancelTabDrag() {
  const drag = tabDrag;
  if (!drag || drag.busy) return;
  if (!drag.moved) { failTabDrag(drag); return; }
  finishTabDrag(drag, 'cancel');
}

// Snap the ghost back into its slot. On commit the reorder is persisted first
// so the rebuilt strip (after the animation) matches the state.
function finishTabDrag(drag, mode) {
  if (tabDrag !== drag) return;
  detachTabPointerListeners(drag);
  tabDrag = null;
  document.body.classList.remove('is-tab-dragging', 'is-tab-tearoff');
  drag.hint?.classList.remove('is-on');

  if (mode === 'commit') {
    const order = [...dom.tabs.querySelectorAll('.tab')]
      .map((node) => state.tabs.find((tab) => tab.id === node.dataset.id))
      .filter(Boolean);
    if (order.length === state.tabs.length) {
      state.tabs.length = 0;
      state.tabs.push(...order);
      persistSession();
    }
  } else {
    restoreTabOrder(drag.startOrder);
  }
  // Spring-like settle back into the slot, both for a committed reorder and
  // for an aborted drag.
  animateGhostHome(drag, drag.node.getBoundingClientRect(), EASE_SPRING);
}

function animateGhostHome(drag, targetRect, easing) {
  const ghost = drag.ghost;
  const hint = drag.hint;
  const finish = () => {
    ghost?.remove();
    hint?.remove();
    drag.node?.classList.remove('is-drag-src');
    drag.node?._tabFlip?.cancel();
    suppressTabClick = false;
    flushPendingTabsRender();
  };
  if (!ghost) { finish(); return; }
  hint?.animate([{ opacity: 1 }, { opacity: 0 }], { duration: 110, fill: 'forwards' });
  const animation = ghost.animate([
    { left: ghost.style.left, top: ghost.style.top, transform: ghost.style.transform || 'none' },
    { left: `${targetRect.left}px`, top: `${targetRect.top}px`, transform: 'rotate(0deg) scale(1)' },
  ], { duration: 280, easing });
  animation.finished.then(finish).catch(finish);
}

function showNoGoTearOff(drag) {
  const ghost = drag.ghost;
  const hint = drag.hint;
  if (hint) {
    hint.textContent = '有未保存更改';
    hint.classList.add('is-on', 'is-nogo');
  }
  if (ghost) {
    const base = ghost.style.transform || '';
    const frames = [0, -9, 8, -6, 4, 0].map((x, i, all) => ({
      transform: `translateX(${x}px) ${base}`,
      offset: i / (all.length - 1),
    }));
    ghost.animate(frames, { duration: 340, easing: 'ease-in-out' });
  }
  toast('有未保存更改，保存后才能拖出窗口', { msg: drag.tab?.name || '', kind: 'warn', timeout: 3400 });
  setTimeout(() => { if (tabDrag === drag) finishTabDrag(drag, 'cancel'); }, 260);
}

// Tear-off: ask main to create the new window at the drop point, then collapse
// this window's slot and remove the tab. If main refuses, snap the ghost back.
async function beginTearOff(drag) {
  const desk = window.peekDesktop;
  const tab = drag.tab;
  if (!tab?.path || !desk?.detachTab) {
    finishTabDrag(drag, 'cancel');
    toast('无法拖出窗口', { msg: '该标签没有可打开的磁盘文件', kind: 'warn' });
    return;
  }
  drag.busy = true;
  detachTabPointerListeners(drag);
  document.body.classList.remove('is-tab-dragging', 'is-tab-tearoff');
  drag.hint?.classList.remove('is-on');
  // Fling the ghost down/out while the new window is being created.
  drag.ghost?.animate([
    { transform: drag.ghost.style.transform || 'none', opacity: 1 },
    { transform: 'translateY(16px) scale(1.14) rotate(4deg)', opacity: 0 },
  ], { duration: 170, easing: 'cubic-bezier(.4,0,.2,1)', fill: 'forwards' });
  const point = { x: Math.round(window.screenX + drag.lastX), y: Math.round(window.screenY + drag.lastY) };
  let result = null;
  try { result = await desk.detachTab({ file: tab.path, point }); } catch { result = null; }

  drag.ghost?.remove();
  drag.hint?.remove();
  if (!result?.ok) {
    const ghost = drag.ghost;
    ghost?.getAnimations().forEach((anim) => anim.cancel());
    drag.ghost = null;
    drag.hint = null;
    drag.busy = false;
    finishTabDrag(drag, 'cancel');
    toast('无法拖出窗口', { msg: result?.error || '桌面版才能拖出独立窗口', kind: 'error' });
    return;
  }

  const isLast = state.tabs.length <= 1;
  await collapseTornTab(drag, tab);
  tabDrag = null;
  drag.busy = false;
  suppressTabClick = false;
  flushPendingTabsRender();
  if (isLast) {
    // The source window is now empty. Close it after the collapse animation so
    // the tab visibly leaves instead of the whole window vanishing at once.
    setTimeout(() => { try { window.peekDesktop?.win?.('close'); } catch { /* noop */ } }, 140);
  } else {
    toast('已在新窗口打开', { msg: tab.name, timeout: 1600 });
  }
}

function collapseTornTab(drag, tab) {
  return new Promise((resolve) => {
    const node = drag.node;
    const done = () => {
      animation?.cancel();
      if (tab.path) watched.delete(tab.path);
      releaseOfficeTab(tab.id);
      closeTab(tab.id);
      syncWatch();
      resolve();
    };
    let animation = null;
    if (!node || !node.isConnected) { done(); return; }
    node.classList.add('is-tearing');
    const rect = node.getBoundingClientRect();
    animation = node.animate([
      { width: `${rect.width}px`, minWidth: `${rect.width}px`, paddingLeft: '11px', paddingRight: '8px', opacity: 1 },
      { width: '0px', minWidth: '0px', paddingLeft: '0px', paddingRight: '0px', opacity: 0 },
    ], { duration: 190, easing: 'cubic-bezier(.4,0,.2,1)', fill: 'forwards' });
    animation.finished.then(done).catch(done);
  });
}

function tabMenu(e, tab) {
  const idx = state.tabs.findIndex((t) => t.id === tab.id);
  const text = tabIsText(tab);
  const items = [
    { icon: 'close', text: '关闭', hint: 'Ctrl+W', run: () => requestClose(tab.id) },
    { icon: 'close', text: '关闭其他', run: () => closeMany(state.tabs.filter((t) => t.id !== tab.id).map((t) => t.id)) },
    { icon: 'close', text: '关闭右侧', disabled: idx >= state.tabs.length - 1, run: () => closeMany(state.tabs.slice(idx + 1).map((t) => t.id)) },
    { icon: 'close', text: '全部关闭', run: () => closeMany(state.tabs.map((t) => t.id)) },
    '-',
    { icon: 'eye', text: '预览模式', run: () => { setActive(tab.id); setMode('preview'); } },
  ];
  if (text) {
    items.push(
      { icon: 'code', text: '源码模式', run: () => { setActive(tab.id); setMode('source'); } },
      { icon: 'split', text: '分屏编辑', run: () => { setActive(tab.id); setMode('split'); } },
    );
  }
  items.push(
    '-',
    { icon: 'copy', text: '复制路径', run: () => tab.path && copyPath(tab.path) },
    { icon: 'folder', text: '在资源管理器中显示', run: () => tab.path && revealPath(tab.path) },
    { icon: 'star', text: state.bookmarks.some((b) => b.path === tab.path) ? '取消收藏' : '加入收藏', run: () => tab.path && bookmarkEntry(tab.path, tab.name) },
    { icon: 'info', text: '文件信息', run: () => tab.path && showFileInfo(tab.path) },
  );
  ctxMenu(e.clientX, e.clientY, items);
}

async function closeMany(ids) {
  for (const id of ids) {
    const ok = await requestClose(id, { silent: true });
    if (!ok) break;
  }
}

async function requestClose(id, { silent = false } = {}) {
  const tab = state.tabs.find((t) => t.id === id);
  if (!tab) return true;
  const officeTab = isOfficeTab(tab);
  // Office tabs own their unsaved state. The main process asks the embedded
  // editor and shows its native 保存 / 不保存 / 取消 prompt — showing FileMeow's
  // own modal first made closing a dirty document ask the same question twice.
  // The WebView2 host has no main-process handshake, so it asks here instead.
  if (tab.dirty && officeTab && window.chrome?.webview) {
    const choice = await modal({
      title: '保存对文件的修改？',
      desc: `<b style="color:var(--txt)">${esc(tab.name)}</b> 有未保存的更改。`,
      width: 460,
      actions: [
        { label: '取消', value: 'cancel' },
        { label: '不保存', value: 'discard', danger: true },
        { label: '保存并关闭', value: 'save', primary: true },
      ],
    });
    if (choice === 'cancel' || choice === null) return false;
    if (choice === 'save') {
      setActive(tab.id);
      await new Promise((resolve) => setTimeout(resolve, 250));
      const ok = await saveActive();
      if (!ok) return false;
    }
  }
  if (tab.dirty && !officeTab) {
    const choice = await modal({
      title: '保存对文件的修改？',
      desc: `<b style="color:var(--txt)">${esc(tab.name)}</b> 有未保存的更改。`,
      width: 460,
      actions: [
        { label: '取消', value: 'cancel' },
        { label: '不保存', value: 'discard', danger: true },
        { label: '保存并关闭', value: 'save', primary: true },
      ],
    });
    if (choice === 'cancel' || choice === null) return false;
    if (choice === 'save') {
      const ok = await saveTab(tab);
      if (!ok) return false;
    }
  }
  if (officeTab) {
    // The embedded editors keep their own dirty state; ask the main process to
    // run the same save/discard/cancel prompt used when the app itself closes.
    const view = officeViewForTab(tab.id);
    if (view) {
      let guestId = 0;
      try { guestId = view.wv.getWebContentsId(); } catch { /* not attached */ }
      if (guestId && window.peekDesktop?.closeOfficeGuest) {
        const ok = await window.peekDesktop.closeOfficeGuest(guestId);
        if (ok === false) return false;
      }
      releaseOfficeTab(tab.id);
    }
  }
  if (tab.path) watched.delete(tab.path);
  closeTab(id);
  syncWatch();
  if (!silent) toast('已关闭标签', { msg: tab.name, timeout: 1400 });
  return true;
}

/* ============================================================ open / load */
async function openFile(p, opts = {}) {
  if (!p) return null;
  const abs = String(p);
  const name = baseName(abs);
  const ext = (name.includes('.') ? name.split('.').pop() : '').toLowerCase();
  // Scripts are ordinary text files inside FileMeow: Explorer runs .bat/.cmd
  // with Windows' own handler (FileMeow is not their default app), while
  // "Open with → FileMeow" or an explorer click shows the source here.
  // defaultModeFor() puts .bat/.cmd/.ps1/.sh in the editor instead of preview.
  const existing = state.tabs.find((t) => samePath(t.path, abs) && t.origin === 'fs');
  if (existing) {
    if (opts.activate !== false) setActive(existing.id);
    if (opts.mode) setMode(opts.mode);
    if (opts.line) gotoLine(existing, opts.line);
    if (opts.find) findInPreview(existing, opts.find);
    if (opts.reload) await loadTab(existing, { force: true });
    return existing;
  }
  const tab = makeTab({
    path: abs, name, ext, dir: dirName(abs), loading: true,
    mode: opts.mode || defaultModeFor(ext, name),
    pendingHash: opts.hash || null,
  });
  addTab(tab, { activate: opts.activate !== false });
  await loadTab(tab);
  if (opts.line) gotoLine(tab, opts.line);
  if (opts.find) findInPreview(tab, opts.find);
  if (!opts.quiet) sidebar.currentTree()?.select(abs);
  return tab;
}

async function loadTab(tab, { force = false, silent = false } = {}) {
  if (!tab.path) return;
  const firstLoad = !!tab.loading;
  try {
    const meta = await api.file(tab.path);
    const k = fileKind(tab.name, tab.ext);
    tab.meta = meta;
    // Adopt the server's canonical path/name (native separators, real casing)
    // so URLs, watchers and SSE messages all agree on one representation.
    if (meta.path && meta.path !== tab.path) {
      watched.delete(tab.path);
      tab.path = meta.path;
      watched.add(tab.path);
    }
    if (meta.name) tab.name = meta.name;
    if (meta.dir) tab.dir = meta.dir;
    if (meta.ext !== undefined) tab.ext = meta.ext;
    tab.baseText = meta.content ?? '';
    tab.wordCount = meta.kind === 'text' ? countWords(tab.baseText) : null;
    tab.stats = null;
    tab.cmMode = k.cm;
    tab.hljsLang = k.hljs;
    tab.readonly = !!meta.readonly || meta.kind !== 'text';
    // A PDF/Office/archive tab restored in source or split mode has no text
    // buffer to show; force it back to the preview-only layout.
    if (tab.mode !== 'preview' && !tabIsText(tab)) tab.mode = 'preview';
    tab.loading = false;
    tab.error = null;
    tab.dirty = false;
    tab.doc = null;
    tab.textVersion = 0;
    tab.syncedVersion = 0;
    // A silent refresh only updates metadata/status.  Re-emitting "active"
    // would call preview.renderActive() and rebuild the live editor webview,
    // which flashed and stuttered every time the file was saved (by FileMeow
    // or by another program).
    updateTab(tab.id, { meta, loading: false, error: null, readonly: tab.readonly, cmMode: tab.cmMode, dirty: false }, { silent: silent && !firstLoad });
    if (tab.missing) { tab.missing = false; patchTabNode(tab); }
    pushRecent({ path: tab.path, name: tab.name, ext: tab.ext, at: Date.now() });
    watched.add(tab.path);
    syncWatch();
    if (state.ui.sidebarView === 'recent') sidebar.renderView('recent');
  } catch (err) {
    tab.loading = false;
    tab.error = err.message;
    updateTab(tab.id, { loading: false, error: err.message });
    // A missing file is shown by striking through its tab name instead of a popup
    // (moving files around used to raise one toast per restored tab).
    if (err.status === 404) {
      tab.missing = true;
      patchTabNode(tab);
    }
  }
}

function gotoLine(tab, line) {
  setTimeout(() => {
    const h = preview.currentHandle();
    if (h?.scrollToLine) h.scrollToLine(line);
    else if (tab.mode !== 'preview') {
      const cm = editor.instance();
      cm?.setCursor({ line: Math.max(0, line - 1), ch: 0 });
      cm?.scrollIntoView(null, 120);
      cm?.focus();
    }
  }, 120);
}

function findInPreview(tab, term) {
  setTimeout(() => {
    const h = preview.currentHandle();
    if (h?.find) h.find(term);
  }, 160);
}

/* local files dropped from OS */
async function openLocalFile(file) {
  const name = file.name;
  const ext = (name.includes('.') ? name.split('.').pop() : '').toLowerCase();
  const k = fileKind(name, ext);
  const isText = ['markdown', 'code', 'json', 'table', 'html', 'css', 'js', 'ts', 'py', 'shell', 'config', 'log', 'diff', 'text', 'notebook', 'db'].includes(k.kind);
  const tab = makeTab({
    name, ext, origin: 'drop', localFile: file, loading: true, mode: 'preview',
    meta: { name, ext, size: file.size, mtime: file.lastModified, kind: isText ? 'text' : 'binary', encoding: 'utf8' },
  });
  if (isText) {
    const text = await file.text();
    tab.meta.content = text;
    tab.baseText = text;
    tab.meta.kind = 'text';
  }
  tab.cmMode = k.cm;
  tab.hljsLang = k.hljs;
  tab.readonly = !isText;
  tab.loading = false;
  addTab(tab);
  toast('已打开本地文件', { msg: `${name} · 拖入的文件不会写回磁盘`, kind: 'info', timeout: 3200 });
  return tab;
}

/* ============================================================ activate / mode */
function activate(tab) {
  // Snapshot the outgoing preview before the layout flips to the incoming tab:
  // hiding the preview pane first would zero its scroller.
  preview.saveScroll();
  lastActivatedId = tab ? tab.id : null;
  renderTabs();
  dom.welcome.classList.toggle('is-visible', !tab);
  dom.viewport.dataset.mode = tab ? tab.mode : 'preview';
  syncModeSeg(tab);
  syncPathTools(tab);
  if (!tab) {
    preview.disposeCurrent();
    dom.panePreview.innerHTML = '';
    sidebar.setOutline([]);
    renderStatus(null);
    return;
  }
  editor.attachTab(tab).then(() => { if (tab.mode !== 'preview') editor.refresh(); });
  // The outline belongs to the tab that just became active. Clear the previous
  // document's headings before the renderer reports its own (a .txt has none, so
  // the panel must fall back to its empty state instead of showing stale items).
  sidebar.setOutline([]);
  if (tab.mode === 'source') {
    // Source-only mode: the preview pane is hidden, so rendering it would only
    // merge the read-only preview toolbar into the path bar on top of the
    // source editor's own toolbar (the duplicate-toolbar glitch on .txt/.py).
    preview.disposeCurrent();
    dom.panePreview.innerHTML = '';
    preview.clearToolbar();
  } else {
    preview.renderActive(tab, { keepScroll: false });
  }
  // Keep the number of live Office editors bounded: each one is a separate
  // renderer process holding the whole engine. Only clean, long-idle documents
  // are released, so nothing unsaved can be dropped.
  pruneOfficeViews({ keep: tab.id, canRelease: officeTabReleasable });
  renderStatus(tab);
  sidebar.currentTree()?.select(tab.path);
}

/** May this Office tab's editor be torn down to free memory? */
function officeTabReleasable(id) {
  const tab = state.tabs.find((t) => t.id === id);
  if (!tab || tab.id === state.activeId) return false;
  if (tab.dirty || tab.loading || tab.error) return false;
  return true;
}

/**
 * Settings → 内存 → 释放内存. Drops every Office editor that is not the one on
 * screen (clean documents only), then asks both processes for a collection
 * cycle. Nothing visible is destroyed: an evicted tab reloads its editor the
 * next time it is activated.
 */
async function releaseIdleMemory() {
  const released = pruneOfficeViews({ keep: state.activeId, limit: 1, minIdleMs: 0, canRelease: officeTabReleasable });
  try { window.gc?.(); } catch { /* --expose-gc not available */ }
  try { await window.peekDesktop?.collectGarbage?.(); } catch { /* browser mode */ }
  return { released };
}

function setMode(mode) {
  const tab = activeTab();
  if (!tab) return;
  if (mode !== 'preview' && !tabIsText(tab)) {
    toast('该文件没有源码视图', { msg: 'PDF、Office、压缩包等格式只能预览', kind: 'warn' });
    return;
  }
  if (tab.mode === mode) { if (mode !== 'preview') editor.focus(); return; }
  // Leaving preview (preview -> source) hides the pane; remember the position
  // while the scroller still has a real height.
  preview.saveScroll();
  tab.mode = mode;
  dom.viewport.dataset.mode = mode;
  syncModeSeg(tab);
  syncPathTools(tab);
  renderStatus(tab);
  persistSession();
  if (mode === 'preview') {
    preview.renderActive(tab, { keepScroll: false });
  } else {
    if (mode === 'source') {
      preview.disposeCurrent();
      dom.panePreview.innerHTML = '';
      preview.clearToolbar();
    }
    editor.attachTab(tab).then(() => {
      editor.refresh();
      if (mode === 'source') editor.focus();
    });
    if (mode === 'split') preview.renderActive(tab, { keepScroll: true });
  }
}

function syncModeSeg(tab) {
  const text = tabIsText(tab);
  // The seg keeps one fixed width: preview-only files show "eye + Preview",
  // text files show the three eye/code/split buttons instead. Toggling the label
  // (rather than the box) is what keeps the tab strip from jumping.
  const label = dom.modeSeg.querySelector('[data-mode="preview"] .mode-label');
  if (label) label.hidden = text;
  dom.modeSeg.classList.toggle('is-text', text);
  $$('.mode-btn', dom.modeSeg).forEach((b) => {
    const applicable = b.dataset.mode === 'preview' || text;
    b.hidden = !applicable;
    const isOn = tab ? b.dataset.mode === tab.mode : b.dataset.mode === 'preview';
    b.classList.toggle('is-active', isOn);
    b.disabled = !tab;
  });
}

function syncPathTools(tab) {
  const printBtn = dom.pathTools.querySelector('[data-act="print"]');
  if (printBtn) {
    // Printing goes through the desktop shell's print bridges; without them the
    // button would only toast, so it is not offered at all.
    printBtn.hidden = !printKindFor(tab) || !window.peekDesktop?.printContent;
    printBtn.title = '打印 (Ctrl+Alt+P)';
  }
  $$('.icon-btn', dom.pathTools).forEach((b) => { b.disabled = !tab; });
  const sourceTools = document.getElementById('source-tools');
  if (sourceTools) sourceTools.hidden = !tab || tab.mode === 'preview';
}

/* ============================================================ chrome */
function ctxMenuForFolder(p, e) {
  const x = e?.clientX ?? 200;
  const y = e?.clientY ?? 120;
  api.list(p, state.settings.showHidden).then((data) => {
    const items = data.entries.slice(0, 24).map((entry) => ({
      icon: entry.dir ? 'folder' : fileKind(entry.name, entry.ext).icon,
      text: entry.name,
      run: () => entry.dir ? ctxMenuForFolder(entry.path) : openFile(entry.path),
    }));
    ctxMenu(x, y, items);
  }).catch(() => toast('无法读取目录', { msg: p, kind: 'error' }));
}

function entryMenuForTab(e, tab) {
  ctxMenu(e.clientX, e.clientY, entryContextMenu(e, { path: tab.path, name: tab.name }, { isDir: false }));
}

function renderStatus(tab) {
  const sb = dom.statusbar;
  sb.innerHTML = '';
  if (!tab) {
    sb.append(
      el('div', { class: 'sb-path', text: 'FileMeow' }),
      el('div', { class: 'sb-spacer' }),
      el('div', { class: 'sb-item', text: `v${state.boot?.version || ''}` }),
    );
    return;
  }
  const meta = tab.meta || {};
  const path = tab.path || tab.name || '';
  sb.append(
    el('div', {
      class: 'sb-path',
      title: path,
      text: path,
      onclick: () => { if (tab.path) copyPath(tab.path); },
    }),
    el('div', { class: 'sb-spacer' }),
  );
  if (tab.dirty) {
    sb.append(el('button', {
      class: 'sb-item is-btn is-accent',
      title: '保存 (Ctrl+S)',
      text: '保存',
      onclick: () => saveActive(),
    }));
  }
  if (tab.error) {
    sb.append(el('button', {
      class: 'sb-item is-btn is-danger',
      title: '重新加载',
      text: '加载失败',
      onclick: () => loadTab(tab, { force: true }),
    }));
  }
  const words = tab.stats?.words ?? (tabIsText(tab) ? tab.wordCount : null);
  if (words != null) sb.append(el('div', { class: 'sb-item', text: `${Number(words).toLocaleString()} 字` }));
  if (meta.lines) sb.append(el('div', { class: 'sb-item', text: `${meta.lines} 行` }));
  if (meta.size != null) sb.append(el('div', { class: 'sb-item', text: fmtBytes(meta.size) }));
}

function rendererMenu(e, tab) {
  if (!tab || !tabIsText(tab)) return;
  const options = [
    ['自动', null], ['Markdown', 'markdown'], ['源代码', 'code'], ['JSON 树', 'json'],
    ['表格', 'csv'], ['HTML 渲染', 'html'], ['文件信息', 'unsupported'],
  ];
  ctxMenu(e.clientX, e.clientY - 260, options.map(([label, name]) => ({
    icon: 'layers', text: label, hint: (tab.forceRenderer || null) === name ? '当前' : '',
    run: () => {
      tab.forceRenderer = name;
      tab.previewState = {};
      if (tab.mode === 'source') setMode('preview');
      else preview.renderActive(tab, { keepScroll: false });
      renderStatus(tab);
    },
  })));
}

/* ============================================================ welcome */
const FORMATS = [
  ['markdown', 'Markdown', '实时渲染 · 可编辑'],
  ['code', '源代码', '60+ 语言高亮'],
  ['json', 'JSON', '折叠树 · 格式化'],
  ['table', 'CSV / TSV', '排序 · 筛选 · 编辑'],
  ['sheet', 'Excel', '多工作表'],
  ['pdf', 'PDF', '分页 · 文本层'],
  ['doc', 'Word', 'docx 正文'],
  ['ppt', 'PowerPoint', 'pptx 幻灯片'],
  ['zip', '压缩包', 'zip / tar / gz'],
  ['notebook', 'Notebook', '单元与输出'],
];

function renderWelcome() {
  const w = dom.welcome;
  const visible = visibleRecents(state.recents);
  const historyOff = recentDays() <= 0;
  w.innerHTML = '';
  const inner = el('div', { class: 'welcome-inner' });
  w.append(inner);

  inner.append(el('div', { class: 'welcome-hero' },
    el('div', { class: 'welcome-glyph', html: '<svg viewBox="0 0 24 24"><path d="M5 3h8l6 6v12a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z" fill="none" stroke="currentColor" stroke-width="1.5"/><path d="M13 3v6h6" fill="none" stroke="currentColor" stroke-width="1.5"/><circle cx="11.5" cy="15" r="3.2" fill="none" stroke="currentColor" stroke-width="1.5"/><path d="M13.9 17.4 16.4 19.9" stroke="currentColor" stroke-width="1.5" stroke-linecap="round"/></svg>' }),
    el('div', { class: 'welcome-actions' },
      el('button', { class: 'btn btn-primary', html: `${icon('folder-plus')}<span>打开文件夹</span>`, onclick: pickFolder }),
      el('button', { class: 'btn', html: `${icon('file')}<span>打开文件</span>`, onclick: openFileDialog }),
      el('button', { class: 'btn', html: `${icon('search')}<span>快速打开文件</span>`, onclick: () => quick.openPalette('files') }),
    ),
  ));

  inner.append(el('h2', { text: '支持的格式' }));
  const grid = el('div', { class: 'welcome-grid' });
  for (const [ic, title, sub] of FORMATS) {
    grid.append(el('div', { class: 'fmt-card' },
      el('span', { class: 'node-ico', style: { color: kindColor(ic) }, html: icon(ic) }),
      el('div', {}, el('b', { text: title }), el('span', { text: sub })),
    ));
  }
  inner.append(grid);

  const cols = el('div', { class: 'welcome-cols' });
  const left = el('div', {});
  left.append(el('h2', { text: historyOff ? '最近打开' : `最近打开（${rangeDaysLabel(recentDays())}内）` }));
  const recentList = el('div', { class: 'recent-list' });
  if (!visible.length) {
    recentList.append(historyOff
      ? emptyState('历史记录已关闭', '可在「设置 → 历史记录查看范围」中开启')
      : emptyState('还没有最近记录', '打开任意文件后会出现在这里'));
  } else {
    for (const r of visible.slice(0, 8)) {
      const k = fileKind(r.name, r.ext);
      recentList.append(el('div', { class: 'row-item', onclick: () => openFile(r.path) },
        el('span', { class: 'node-ico', style: { color: k.color }, html: icon(k.icon) }),
        el('div', { class: 'row-main' },
          el('div', { class: 'row-title', text: r.name }),
          el('div', { class: 'row-sub', text: dirName(r.path) }),
        ),
      ));
    }
  }
  left.append(recentList);

  const right = el('div', {});
  right.append(el('h2', { text: '常用快捷键' }));
  const sl = el('div', { class: 'shortcut-list' });
  [['快速打开', 'Ctrl P'], ['命令面板', 'Ctrl Shift P'], ['保存', 'Ctrl S'], ['全文搜索', 'Ctrl Shift F'],
   ['查找替换', 'Ctrl H'], ['预览 / 源码', 'Ctrl Shift V'], ['分屏编辑', 'Ctrl Shift D']]
    .forEach(([label, keys]) => sl.append(el('div', { class: 'shortcut-row' },
      el('span', { text: label }),
      el('span', { class: 'keys' }, keys.split(' ').map((x) => el('kbd', { text: x }))),
    )));
  right.append(sl);
  cols.append(left, right);
  inner.append(cols);
}

function kindColor(ic) {
  const map = { markdown: 'var(--blue)', code: 'var(--accent)', json: 'var(--amber)', table: 'var(--green)', sheet: 'var(--green)', pdf: 'var(--red)', doc: 'var(--blue)', ppt: 'var(--orange)', zip: 'var(--violet)', notebook: 'var(--orange)' };
  return map[ic] || 'var(--accent)';
}

async function openSamples() {
  const dir = joinPath(state.boot.cwd, 'samples', state.boot.sep);
  try {
    await api.list(dir);
    setRoot(dir);
    openFile(joinPath(dir, '欢迎使用.md', state.boot.sep));
  } catch {
    toast('示例目录不存在', { msg: dir, kind: 'warn' });
  }
}

/* ============================================================ editing */
// Typing must not clone the document. `tab.meta` used to be rebuilt with the
// full buffer on every keystroke, which allocated a fresh copy of a
// multi-megabyte file per character typed (a real 700 MB spike in a large file).
// The CodeMirror doc owns the live text now; the snapshot is refreshed when a
// preview is actually built (preview.renderActive) or the file is saved.
const scheduleWordCount = debounce((tab, text) => {
  tab.wordCount = countWords(text);
  if (tab.id === state.activeId) renderStatus(tab);
}, 320);

function onEditorChange(text) {
  const tab = activeTab();
  if (!tab) return;
  tab.textVersion = (tab.textVersion || 0) + 1;
  const dirty = text !== (tab.baseText ?? '');
  if (dirty !== tab.dirty) { tab.dirty = dirty; patchTabNode(tab); renderStatus(tab); }
  scheduleWordCount(tab, text);
  preview.liveUpdate(tab);
}

async function saveActive() {
  const tab = activeTab();
  if (!tab) return false;
  // Only an Office tab may save through the embedded editor: the global points at
  // the last visible editor view, which is stale once a text tab is active.
  const officeView = isOfficeTab(tab) ? window.__filemeowOffice : null;
  if (officeView?.webview || officeView?.frame) {
    // The file watcher will notice our own write; remember the save so the SSE
    // echo cannot be mistaken for an external change and trigger a reload.
    tab.savedAt = Date.now();
    tab.externalChanged = false;
    try {
      // WebView2 hosts the editor in an iframe: its `execute` runs inside the
      // frame. The Electron webview keeps its own executeJavaScript path.
      if (typeof officeView.execute === 'function') {
        await officeView.execute('window.__fpSave ? window.__fpSave() : false');
        // The save bridge is asynchronous: let the write land, then sample the
        // document signature so the dirty poll compares against the saved state.
        await new Promise((resolve) => setTimeout(resolve, 700));
        try {
          const hash = await officeView.execute('window.__fpDocHash ? window.__fpDocHash() : null');
          if (hash) tab.savedHash = hash;
        } catch { /* editor closed mid-save */ }
        tab.dirty = false;
        window.__peekDirty?.(tab);
      } else {
        await officeView.webview.executeJavaScript('window.__fpSave ? window.__fpSave() : false', true);
      }
    } catch (err) {
      // The embedded editor may swap its renderer while saving; the write has
      // already started, so this is not a save failure.
      console.warn('[filemeow] office save bridge closed early', err);
    }
    try {
      const guestId = officeView.webview?.getWebContentsId?.();
      if (guestId) await window.peekDesktop?.ackOfficeSave?.(guestId);
    } catch { /* not in desktop mode / guest gone */ }
    return true;
  }
  return saveTab(tab);
}

async function saveTab(tab, { force = false } = {}) {
  if (!tab) return false;
  if (!tab.path) {
    toast('拖入的文件没有磁盘路径', { msg: '请先把文件保存到磁盘后再编辑', kind: 'warn' });
    return false;
  }
  if (tab.readonly) { toast('文件为只读', { msg: '无法写入，请检查文件权限', kind: 'warn' }); return false; }
  if (tab.loading) { toast('文件尚未加载完成', { kind: 'warn' }); return false; }
  if (tab.meta?.kind !== 'text') { toast('该文件不支持文本保存', { kind: 'warn' }); return false; }
  if (tab.meta?.truncated) {
    // Only the first 12 MB were loaded; writing the buffer back would destroy
    // the rest of the file, so refuse (a Save-As flow would be needed instead).
    toast('文件过大，仅加载了前 12 MB', { msg: '为避免覆盖损坏，超大文件暂不支持直接保存', kind: 'warn', timeout: 6000 });
    return false;
  }
  if (saving) return false;
  saving = true;
  const docText = tab.doc ? tab.doc.getValue() : null;
  const metaText = typeof tab.meta?.content === 'string' ? tab.meta.content : null;
  let content;
  if (docText === null) {
    content = metaText ?? '';
  } else if (docText === '' && metaText) {
    // The editor buffer is empty while the loaded document is not. That is a
    // desync (document never attached / swapped out), not a user edit — writing
    // it back would truncate the file to zero bytes. Re-sync and abort instead.
    editor.updateDocValue(tab, metaText);
    toast('编辑器内容与文件不一致，已取消保存', { msg: '已恢复为磁盘上的内容，请重试', kind: 'warn', timeout: 5000 });
    saving = false;
    return false;
  } else {
    content = docText;
    // With no pending edits the loaded snapshot is the source of truth.
    if (!tab.dirty && metaText !== null && content !== metaText) {
      content = metaText;
      editor.updateDocValue(tab, metaText);
    }
  }
  try {
    const res = await api.save({
      path: tab.path, content, encoding: tab.meta?.encoding || 'utf8',
      bom: tab.meta?.bom || null, baseMtime: tab.meta?.mtime, force,
    });
    tab.baseText = content;
    tab.dirty = false;
    tab.savedAt = Date.now();
    tab.meta = { ...tab.meta, mtime: res.mtime, size: res.size, content, lines: content.split('\n').length };
    tab.syncedVersion = tab.textVersion;
    patchTabNode(tab);
    renderStatus(tab);
    if (tab.mode === 'preview') preview.renderActive(tab, { keepScroll: true });
    return true;
  } catch (err) {
    if (err.status === 409) {
      const choice = await modal({
        title: '文件已在外部被修改',
        desc: `<b style="color:var(--txt)">${esc(tab.name)}</b> 在你编辑期间被其他程序改动过。直接覆盖会丢失对方的修改。`,
        width: 500,
        actions: [
          { label: '取消', value: 'cancel' },
          { label: '放弃我的修改并重载', value: 'reload', danger: true },
          { label: '强制覆盖', value: 'force', primary: true },
        ],
      });
      if (choice === 'force') { saving = false; return saveTab(tab, { force: true }); }
      if (choice === 'reload') { saving = false; await loadTab(tab, { force: true }); return false; }
      return false;
    }
    toast('保存失败', { msg: err.message, kind: 'error', timeout: 6000 });
    return false;
  } finally {
    saving = false;
  }
}

/* ============================================================ folder browsing */
function setRoot(p) {
  if (!p) return;
  state.activeRoot = p;
  if (state.ui.sidebarView === 'explorer') sidebar.renderView('explorer');
  else sidebar.currentTree()?.setRoot(p);
  if (!state.ui.sidebarVisible) {
    setUI({ sidebarVisible: true, sidebarView: 'explorer' });
    applyLayout();
    sidebar.renderView('explorer');
    syncActivityBar();
  }
  persistSession();
}

async function pickFolder() {
  try {
    const p = window.peekDesktop ? await window.peekDesktop.pickFolder() : (await api.pickFolder())?.path;
    if (p) setRoot(p);
    return p || null;
  } catch (err) {
    toast('无法打开选择器', { msg: err.message, kind: 'error' });
    return null;
  }
}

async function openFileDialog() {
  try {
    const paths = window.peekDesktop?.pickFile
      ? await window.peekDesktop.pickFile()
      : ((await api.pickFile()).paths || []);
    for (const p of paths || []) {
      await openFile(p, { quiet: false }).catch(() => {});
    }
    return paths?.length || 0;
  } catch (err) {
    toast('无法打开文件', { msg: err.message, kind: 'error' });
    return 0;
  }
}

/* ============================================================ new files
   The + button and the File > New menu create genuinely blank documents. The
   Office templates live in /templates; Markdown and text start empty. */
const NEW_FILE_ITEMS = [
  { type: 'docx', icon: 'doc', text: 'Word 文档', hint: '.docx' },
  { type: 'xlsx', icon: 'table', text: 'Excel 表格', hint: '.xlsx' },
  { type: 'pptx', icon: 'ppt', text: 'PowerPoint 演示文稿', hint: '.pptx' },
  '-',
  { type: 'md', icon: 'markdown', text: 'Markdown 文件', hint: '.md' },
  { type: 'txt', icon: 'doc', text: '文本文件', hint: '.txt' },
];

function openNewFileMenu(anchor) {
  const rect = (anchor || dom.btnNewTab).getBoundingClientRect();
  ctxMenu(Math.min(rect.right - 238, window.innerWidth - 250), rect.bottom + 6, [
    { icon: 'file', text: '打开文件…', hint: 'Ctrl+O', run: openFileDialog },
    '-',
    { label: '新建空白文件' },
    ...NEW_FILE_ITEMS.map((item) => (item === '-' ? '-' : { ...item, run: () => createNewFile(item.type) })),
  ]);
}

async function createNewFile(type) {
  const desk = window.peekDesktop;
  let res;
  try {
    // Desktop shell owns the dialog; the WebView2 host answers through /api/new-file
    // (same dialog + template copy, just on the other side of the HTTP bridge).
    res = desk?.newFile ? await desk.newFile(type) : await api.newFile(type);
  } catch (err) {
    res = { ok: false, error: err.message };
  }
  if (!res?.ok) {
    if (!res?.canceled) toast('新建失败', { msg: res?.error || '未知错误', kind: 'error' });
    return null;
  }
  const ext = String(res.ext || type).toLowerCase();
  // Text files should be editable immediately; a new Markdown file opens in
  // split view so the preview follows what is typed.
  const mode = ext === 'txt' ? 'source' : ext === 'md' ? 'split' : 'preview';
  const tab = await openFile(res.path, { mode });
  if (tab) toast('已新建空白文件', { msg: tab.name, kind: 'success', timeout: 1800 });
  return tab;
}

/* ============================================================ printing */
function buildPrintPayload(tab) {
  const renderer = tab.rendererName || preview.currentRenderer();
  const pane = dom.panePreview;
  if (renderer === 'markdown') {
    const body = pane.querySelector('.md-body');
    if (body) return { kind: 'markdown', title: tab.name, html: body.outerHTML };
  }
  if (renderer === 'csv' || renderer === 'sheet') {
    const table = pane.querySelector('table.grid-table') || pane.querySelector('.viewer-body table');
    if (table) {
      return { kind: 'table', title: tab.name, html: `<div class="print-table">${table.outerHTML}</div>`, landscape: true };
    }
  }
  const text = tab.doc ? tab.doc.getValue() : (tab.meta?.content ?? '');
  return { kind: 'text', title: tab.name, html: `<pre class="print-pre">${esc(text)}</pre>` };
}

let printing = false;
async function printActive() {
  const tab = activeTab();
  if (!tab || printing) return;
  const kind = printKindFor(tab);
  if (!kind) {
    toast('该文件类型暂不支持打印', { msg: '支持 Word、Excel、PowerPoint、PDF、HTML、Markdown、文本和表格文件', kind: 'warn', timeout: 3200 });
    return;
  }
  const desk = window.peekDesktop;
  if (!desk?.printContent) {
    toast('打印仅桌面版支持', { kind: 'warn' });
    return;
  }
  printing = true;
  try {
    let res = null;
    if (kind === 'office') {
      const info = window.__filemeowOffice;
      const src = info?.webview?.getAttribute('src') || '';
      if (!info?.webview || !tab.path || !src.includes(encodeURIComponent(tab.path))) {
        toast('Office 文档还在加载，请稍后再打印', { kind: 'warn' });
        return;
      }
      res = await desk.printOffice({ guestId: info.webview.getWebContentsId(), kind: info.kind });
      if (res?.ok) toast('已打开打印设置', { msg: tab.name, kind: 'info', timeout: 2200 });
    } else if (kind === 'pdf') {
      res = await desk.printPdf({ path: tab.path, name: tab.name });
    } else if (kind === 'html') {
      res = await desk.printFile({ path: tab.path, name: tab.name });
    } else {
      res = await desk.printContent(buildPrintPayload(tab));
    }
    if (res && !res.ok && res.error && res.error !== 'cancelled' && res.error !== 'cancelled-by-user') {
      toast('打印未完成', { msg: res.error, kind: 'warn', timeout: 3200 });
    } else if (res?.ok && kind !== 'office' && !res.pdfPath) {
      toast('已发送到打印机', { msg: tab.name, kind: 'success', timeout: 1800 });
    }
  } catch (err) {
    toast('打印失败', { msg: err.message, kind: 'error', timeout: 3200 });
  } finally {
    printing = false;
  }
}

function toggleSidebar() {
  setUI({ sidebarVisible: !state.ui.sidebarVisible });
  applyLayout();
  persistSession();
  editor.refresh();
}

/* ============================================================ desktop shell */
function wireDesktop() {
  const desk = window.peekDesktop;
  if (!desk) return;
  document.body.classList.add('is-desktop');
  const controls = document.getElementById('win-controls');
  controls.hidden = false;
  controls.addEventListener('click', (e) => {
    const btn = e.target.closest('.win-btn');
    if (btn) desk.win(btn.dataset.win);
  });
  desk.onMaximized((v) => {
    const btn = controls.querySelector('[data-win="max"]');
    btn.title = v ? '还原' : '最大化';
    btn.innerHTML = v
      ? '<svg viewBox="0 0 12 12" width="11" height="11"><rect x="2.2" y="3.8" width="6" height="6" fill="none" stroke="currentColor" stroke-width="1.2"/><path d="M4.2 3.8V2.2h6v6H8.2" fill="none" stroke="currentColor" stroke-width="1.2"/></svg>'
      : '<svg viewBox="0 0 12 12" width="11" height="11"><rect x="2.5" y="2.5" width="7" height="7" fill="none" stroke="currentColor" stroke-width="1.2"/></svg>';
  });
  const routes = {
    open: () => quick.openPalette('files'),
    'open-file': openFileDialog,
    new: () => openNewFileMenu(dom.btnNewTab),
    'new:docx': () => createNewFile('docx'),
    'new:xlsx': () => createNewFile('xlsx'),
    'new:pptx': () => createNewFile('pptx'),
    'new:md': () => createNewFile('md'),
    'new:txt': () => createNewFile('txt'),
    print: printActive,
    'toggle-sidebar': toggleSidebar,
    folder: pickFolder,
    save: () => saveActive(),
    reload: reloadActive,
    close: () => { const t = activeTab(); if (t) requestClose(t.id); else desk.win('close'); },
    'toggle-mode': () => { const t = activeTab(); if (t) setMode(t.mode === 'preview' ? 'source' : 'preview'); },
    split: () => { const t = activeTab(); if (t) setMode(t.mode === 'split' ? 'preview' : 'split'); },
    replace: () => openFindFlow(true),
    theme: () => applySetting({ theme: state.settings.theme === 'dark' ? 'light' : 'dark' }),
    explorer: () => switchView('explorer'),
    search: () => switchView('search'),
    shortcuts: showShortcuts,
    samples: openSamples,
  };
  desk.onCommand((cmd) => routes[cmd]?.());
}

/* ============================================================ sidebar views */
function switchView(view) {
  if (state.ui.sidebarView === view && state.ui.sidebarVisible) {
    setUI({ sidebarVisible: false });
    applyLayout();
    syncActivityBar();
    persistSession();
    editor.refresh();
    return;
  }
  setUI({ sidebarView: view, sidebarVisible: true });
  applyLayout();
  sidebar.renderView(view);
  syncActivityBar();
  persistSession();
  editor.refresh();
}

function syncActivityBar() {
  $$('.act-btn', dom.activitybar).forEach((b) => {
    b.classList.toggle('is-active', b.dataset.view === state.ui.sidebarView && state.ui.sidebarVisible);
  });
}

/* ============================================================ events */
function wireEvents() {
  on('active', (tab) => activate(tab));
  on('tabs', () => { renderTabs(); renderStatus(activeTab()); });
  on('tab-patch', (tab) => { patchTabNode(tab); if (tab.id === state.activeId) renderStatus(tab); });
  on('recents', () => {
    if (state.ui.sidebarView === 'recent') sidebar.renderView('recent');
    if (!state.tabs.length) renderWelcome();
  });
}

// Embedded Office editors live in webviews, so their dirty state is polled by
// the main process and pushed here. Mirror it onto the tab model so Word / Excel
// / PowerPoint tabs get the same amber unsaved dot as text tabs.
function wireOfficeDirty() {
  window.peekDesktop?.onOfficeDirty?.((info) => {
    if (!info || !info.tabId) return;
    const tab = state.tabs.find((t) => String(t.id) === String(info.tabId));
    if (!tab) return;
    const dirty = info.dirty === true;
    if (tab.dirty === dirty) return;
    tab.dirty = dirty;
    patchTabNode(tab);
    if (tab.id === state.activeId) renderStatus(tab);
  });
}

// The main process intercepts the window's close, asks us to settle unsaved
// text tabs (native-looking in-app prompt), and only then closes the window.
// Office tabs are handled by the main process afterwards with the editor's own
// native save prompt.
function wireCloseHandshake() {
  const desk = window.peekDesktop;
  if (!desk?.onCloseRequest || !desk?.closeResult) return;
  desk.onCloseRequest(async () => {
    let ok = true;
    try {
      // Stamp the session at the moment the window actually closes, so the
      // restore range is measured from the last exit even if the app sat open
      // for days without any tab activity.
      persistSession();
      for (const tab of [...state.tabs]) {
        if (!tab.dirty || isOfficeTab(tab)) continue;
        const choice = await modal({
          title: '保存对文件的修改？',
          desc: `<b style="color:var(--txt)">${esc(tab.name)}</b> 有未保存的更改。`,
          width: 460,
          actions: [
            { label: '取消', value: 'cancel' },
            { label: '不保存', value: 'discard', danger: true },
            { label: '保存并关闭', value: 'save', primary: true },
          ],
        });
        if (choice === 'cancel' || choice === null) { ok = false; break; }
        if (choice === 'save') {
          ok = await saveTab(tab);
          if (!ok) break;
        }
      }
    } catch { ok = false; }
    try { desk.closeResult(ok); } catch { /* window already closing */ }
  });
}

function connectEvents() {
  try { sse = api.events(); } catch { return; }
  sse.onmessage = (ev) => {
    let msg;
    try { msg = JSON.parse(ev.data); } catch { return; }
    // The server emits "change" for filesystem changes (and "removed" when a
    // watched file no longer exists). "saved" is our own write and is ignored.
    if (msg.type !== 'change' && msg.type !== 'removed') return;
    const tab = state.tabs.find((t) => samePath(t.path, msg.path));
    if (!tab) return;
    if (msg.type === 'removed') {
      // No popup: a moved/deleted file just gets a strikethrough in the tab strip,
      // which stays visible until the file comes back.
      tab.missing = true;
      patchTabNode(tab);
      return;
    }
    if (tab.missing) {
      tab.missing = false;
      patchTabNode(tab);
    }
    // Office saves can take a moment to land, so give our own write a wider
    // echo window than plain-text saves.
    const echoMs = isOfficeTab(tab) ? 5000 : 1500;
    if (tab.savedAt && Date.now() - tab.savedAt < echoMs) return; // echo of our own save
    if (isOfficeTab(tab)) {
      // The embedded editor owns the document state.  Re-rendering the tab
      // here used to tear down and rebuild the whole webview (visible flash,
      // multi-second stall, lost selection) whenever any program wrote the
      // file.  Refresh metadata only and surface a quiet status hint instead.
      tab.externalChanged = true;
      loadTab(tab, { force: true, silent: true })
        .then(() => { if (state.activeId === tab.id) renderStatus(tab); });
      return;
    }
    if (tab.dirty) {
      toast('文件在外部被修改', {
        msg: `${tab.name} 有未保存的修改，未自动重载`, kind: 'warn', timeout: 7000,
        action: { label: '重载', run: () => loadTab(tab, { force: true }) },
      });
    } else if (state.activeId === tab.id) {
      loadTab(tab, { force: true }).then(() => toast('已同步外部修改', { msg: tab.name, timeout: 1600 }));
    } else {
      loadTab(tab, { force: true });
    }
  };
  sse.onerror = () => { /* EventSource retries automatically */ };
}

const syncWatch = debounce(() => {
  const paths = [...watched];
  api.watch(paths).catch(() => {});
}, 400);

/* ============================================================ chrome wiring */
function wireChrome() {
  dom.omnibox.onclick = () => quick.openPalette('files');
  dom.btnTheme.onclick = () => applySetting({ theme: state.settings.theme === 'dark' ? 'light' : 'dark' });
  dom.btnShortcuts.onclick = showShortcuts;
  // 新建/打开文件: one titlebar button for both — the menu holds the new-file
  // types and the open-file entry, so the old 打开文件 button has no job left.
  dom.btnNewTab.onclick = () => openNewFileMenu(dom.btnNewTab);

  $$('.act-btn', dom.activitybar).forEach((b) => { b.onclick = () => switchView(b.dataset.view); });
  $$('.mode-btn', dom.modeSeg).forEach((b) => { b.onclick = () => setMode(b.dataset.mode); });

  dom.pathTools.addEventListener('click', (e) => {
    const btn = e.target.closest('.icon-btn');
    if (!btn) return;
    const tab = activeTab();
    const act = btn.dataset.act;
    if (!tab) return;
    if (act === 'print') printActive();
    else if (act === 'refresh') reloadActive();
    else if (act === 'close') requestClose(tab.id);
  });

  dom.tabs.addEventListener('contextmenu', (e) => {
    if (e.target.closest('.tab')) return;
    e.preventDefault();
    ctxMenu(e.clientX, e.clientY, [
      { icon: 'plus', text: '打开文件…', hint: 'Ctrl+P', run: () => quick.openPalette('files') },
      { icon: 'close', text: '全部关闭', run: () => closeMany(state.tabs.map((t) => t.id)) },
    ]);
  });

  // A completed tab drag still produces a click; swallow it so it cannot
  // re-activate the tab after the gesture.
  dom.tabs.addEventListener('click', (e) => {
    if (!suppressTabClick) return;
    e.stopPropagation();
    e.preventDefault();
  }, true);

  dom.viewport.addEventListener('contextmenu', (e) => {
    const tab = activeTab();
    if (!tab || e.target.closest('.CodeMirror') || e.target.closest('iframe') || e.target.closest('input') || e.target.closest('textarea')) return;
    if (window.getSelection()?.toString()) return;
    e.preventDefault();
    const text = tabIsText(tab);
    const items = [
      { icon: 'refresh', text: '重新加载', hint: 'Ctrl+R', run: reloadActive },
    ];
    if (printKindFor(tab) && window.peekDesktop?.printContent) items.push({ icon: 'printer', text: '打印…', hint: 'Ctrl+Alt+P', run: printActive });
    if (text) {
      items.push(
        { icon: tab.mode === 'split' ? 'eye' : 'split', text: tab.mode === 'split' ? '退出分屏' : '分屏编辑', run: () => setMode(tab.mode === 'split' ? 'preview' : 'split') },
      );
    }
    items.push(
      '-',
      { icon: 'folder', text: '在资源管理器中显示', run: () => tab.path && revealPath(tab.path) },
    );
    ctxMenu(e.clientX, e.clientY, items);
  });

  window.addEventListener('resize', debounce(() => { editor.refresh(); }, 160));
  // Desktop close confirmation is handled by wireCloseHandshake()/the main
  // process.  There is deliberately no beforeunload handler here: it would
  // stack Chromium's generic "leave site?" dialog on top of our own prompt.
  // (In browser mode there is no desktop save prompt, same as before this
  // change, but the app is distributed as a desktop application.)
}

function reloadActive() {
  const tab = activeTab();
  if (!tab) return;
  if (tab.dirty) {
    confirmDialog('重新加载文件？', '当前有未保存的修改，重载会丢弃这些修改。', { confirmLabel: '丢弃并重载', danger: true })
      .then((ok) => { if (ok) { if (isOfficeTab(tab)) releaseOfficeTab(tab.id); loadTab(tab, { force: true }); } });
    return;
  }
  if (isOfficeTab(tab)) releaseOfficeTab(tab.id);
  loadTab(tab, { force: true }).then(() => toast('已重新加载', { msg: tab.name, timeout: 1400 }));
}

function openFindFlow(replace = true) {
  const tab = activeTab();
  if (!tab) return;
  if (!tabIsText(tab)) {
    toast('该文件不支持查找替换', { msg: '只有文本文件可以在源码中编辑', kind: 'warn' });
    return;
  }
  const switched = tab.mode === 'preview';
  if (switched) setMode('source');
  setTimeout(() => {
    if (!editor.openFind(replace)) toast('编辑器尚未就绪', { kind: 'warn' });
  }, switched ? 220 : 60);
}

/* ============================================================ keyboard */
function wireKeys() {
  window.addEventListener('keydown', (e) => {
    const mod = e.ctrlKey || e.metaKey;
    const inEditor = !!e.target.closest?.('.CodeMirror');
    const inFind = !!e.target.closest?.('.fp-find');
    const inField = /^(INPUT|TEXTAREA|SELECT)$/.test(e.target.tagName) || e.target.isContentEditable;

    if (e.key === 'Escape') {
      if (quick.isPaletteOpen()) { quick.closePalette(); return; }
      if (!dom.ctxmenu.hidden) { dom.ctxmenu.hidden = true; return; }
      return;
    }
    if (mod && e.shiftKey && e.key.toLowerCase() === 'p') { e.preventDefault(); quick.openPalette('commands'); return; }
    if (mod && e.altKey && !e.shiftKey && e.key.toLowerCase() === 'p') { e.preventDefault(); if (window.peekDesktop?.printContent) printActive(); return; }
    if (mod && !e.shiftKey && !e.altKey && e.key.toLowerCase() === 'p') { e.preventDefault(); quick.openPalette('files'); return; }
    if (mod && !e.shiftKey && !e.altKey && e.key.toLowerCase() === 'n') { e.preventDefault(); openNewFileMenu(dom.btnNewTab); return; }
    if (mod && !e.shiftKey && e.key.toLowerCase() === 'o') { e.preventDefault(); openFileDialog(); return; }
    if (mod && !e.shiftKey && e.key.toLowerCase() === 'f') {
      if (inEditor || inFind || inField) return;
      e.preventDefault();
      openFindFlow(false);
      return;
    }
    // CodeMirror itself binds Ctrl-H (replace) while the editor has focus; this
    // branch handles the shortcut from preview mode or any other chrome area.
    if (mod && !e.shiftKey && e.key.toLowerCase() === 'h') {
      if (inEditor || inFind) return;
      e.preventDefault();
      openFindFlow(true);
      return;
    }
    if (mod && !e.shiftKey && e.key.toLowerCase() === 'b' && !inEditor && !inField) { e.preventDefault(); toggleSidebar(); return; }
    if (mod && e.key.toLowerCase() === 's') { e.preventDefault(); saveActive(); return; }
    if (mod && e.key.toLowerCase() === 'w') { e.preventDefault(); const t = activeTab(); if (t) requestClose(t.id); return; }
    if (mod && e.key.toLowerCase() === 'r' && !inEditor) { e.preventDefault(); reloadActive(); return; }
    if (mod && e.shiftKey && e.key.toLowerCase() === 'f') { e.preventDefault(); switchView('search'); return; }
    if (mod && e.shiftKey && e.key.toLowerCase() === 'e') { e.preventDefault(); switchView('explorer'); return; }
    if (mod && e.shiftKey && e.key.toLowerCase() === 'o') { e.preventDefault(); switchView('outline'); return; }
    if (mod && e.shiftKey && e.key.toLowerCase() === 'l') { e.preventDefault(); applySetting({ theme: state.settings.theme === 'dark' ? 'light' : 'dark' }); return; }
    if (mod && e.shiftKey && e.key.toLowerCase() === 'v') { e.preventDefault(); const t = activeTab(); if (t) setMode(t.mode === 'preview' ? 'source' : 'preview'); return; }
    if (mod && e.shiftKey && e.key.toLowerCase() === 's') { e.preventDefault(); setMode('source'); return; }
    if (mod && e.shiftKey && e.key.toLowerCase() === 'd') { e.preventDefault(); const t = activeTab(); if (t) setMode(t.mode === 'split' ? 'preview' : 'split'); return; }
    if (mod && e.shiftKey && e.key.toLowerCase() === 'c') { e.preventDefault(); const t = activeTab(); if (t?.path) copyPath(t.path); return; }
    if (mod && e.key === 'Tab') {
      e.preventDefault();
      if (!state.tabs.length) return;
      const idx = state.tabs.findIndex((t) => t.id === state.activeId);
      const next = (idx + (e.shiftKey ? -1 : 1) + state.tabs.length) % state.tabs.length;
      setActive(state.tabs[next].id);
      return;
    }
    if (mod && e.key >= '1' && e.key <= '9') {
      const idx = Number(e.key) - 1;
      if (state.tabs[idx]) { e.preventDefault(); setActive(state.tabs[idx].id); }
      return;
    }
    if (e.key === 'F2' && !inField) { const t = activeTab(); if (t?.path) { e.preventDefault(); renameEntry(t.path); } return; }
    if (e.key === 'Delete' && !inField && !inEditor) { const t = activeTab(); if (t?.path) { e.preventDefault(); deleteEntry(t.path); } return; }
    if (e.key === '?' && !inField && !inEditor) { e.preventDefault(); showShortcuts(); return; }
    if (e.key === 'F5' && !inField) { e.preventDefault(); reloadActive(); }
  });
}

function showShortcuts() {
  const groups = [
    ['文件', [['Ctrl P', '快速打开文件'], ['Ctrl N', '新建空白文件'], ['Ctrl Shift P', '命令面板'], ['Ctrl S', '保存当前文件'], ['Ctrl Alt P', '打印当前文件'], ['Ctrl R / F5', '重新加载'], ['Ctrl W', '关闭标签'], ['Ctrl Shift C', '复制完整路径'], ['F2', '重命名'], ['Del', '删除到回收站']]],
    ['视图', [['Ctrl Shift V', '预览 / 源码切换'], ['Ctrl Shift S', '源码模式'], ['Ctrl Shift D', '分屏编辑'], ['Ctrl Shift L', '深色 / 浅色'], ['Ctrl Shift E', '资源管理器'], ['Ctrl Shift F', '全文搜索'], ['Ctrl Shift O', '大纲']]],
    ['编辑', [['Ctrl F', '在源码中查找'], ['Ctrl H', '查找并替换'], ['Ctrl G', '跳转到行'], ['Ctrl /', '注释切换'], ['Ctrl Z / Y', '撤销 / 重做'], ['Tab / Shift Tab', '缩进 / 反缩进'], ['Ctrl Tab', '下一个标签'], ['Ctrl 1…9', '跳到第 N 个标签']]],
  ];
  const body = el('div', { style: { display: 'grid', gap: '18px' } });
  for (const [title, rows] of groups) {
    const g = el('div', {});
    g.append(el('div', { class: 'side-section', style: { padding: '0 0 6px' }, text: title }));
    const list = el('div', { class: 'shortcut-list' });
    rows.forEach(([keys, label]) => list.append(el('div', { class: 'shortcut-row' },
      el('span', { text: label }),
      el('span', { class: 'keys' }, keys.split(' ').map((k) => el('kbd', { text: k }))),
    )));
    g.append(list);
    body.append(g);
  }
  modal({ title: '键盘快捷键', desc: '所有快捷键在预览与源码视图中均可使用。', body, width: 560, actions: [{ label: '知道了', primary: true, value: 'ok' }] });
}

/* ============================================================ Ctrl + wheel zoom */
function wireWheelZoom() {
  let applyTimer = null;
  let pending = { editor: 0, preview: 0 };
  window.addEventListener('wheel', (e) => {
    if (!e.ctrlKey || e.altKey || e.metaKey) return;
    const tab = activeTab();
    if (!tab) return;
    const overSource = !!e.target.closest?.('#pane-source');
    const overPreview = !!e.target.closest?.('#pane-preview');
    if (!overSource && !overPreview) return;
    const renderer = preview.currentRenderer();
    const kind = overSource || renderer === 'code' ? 'editor' : renderer === 'markdown' ? 'preview' : null;
    if (!kind) return;
    e.preventDefault();
    const dir = e.deltaY < 0 ? 1 : -1;
    pending[kind] += dir;
    clearTimeout(applyTimer);
    applyTimer = setTimeout(() => {
      const steps = pending;
      pending = { editor: 0, preview: 0 };
      if (steps.editor) {
        state.settings.editorFontSize = clamp(state.settings.editorFontSize + steps.editor, 10, 30);
        applySettingsToDom();
        const codePreview = preview.currentRenderer() === 'code';
        if (tab.mode === 'source') {
          editor.refresh();
        } else if (codePreview) {
          preview.renderActive(tab, { keepScroll: true });
        } else {
          editor.refresh();
        }
      }
      if (steps.preview) {
        applySetting({ fontSize: clamp(state.settings.fontSize + steps.preview, 12, 26) });
      }
    }, 120);
  }, { passive: false });
}

/* ============================================================ drag & drop */
function wireDragDrop() {
  let depth = 0;
  const hasFiles = (e) => [...(e.dataTransfer?.types || [])].includes('Files');
  window.addEventListener('dragenter', (e) => {
    if (!hasFiles(e)) return;
    depth++;
    dom.dropveil.hidden = false;
  });
  window.addEventListener('dragover', (e) => { if (hasFiles(e)) { e.preventDefault(); e.dataTransfer.dropEffect = 'copy'; } });
  window.addEventListener('dragleave', () => { depth = Math.max(0, depth - 1); if (!depth) dom.dropveil.hidden = true; });
  window.addEventListener('drop', async (e) => {
    if (!hasFiles(e)) return;
    e.preventDefault();
    depth = 0;
    dom.dropveil.hidden = true;
    const files = [...e.dataTransfer.files];
    for (const f of files.slice(0, 8)) {
      const electronPath = window.peekDesktop?.pathForFile?.(f);
      if (electronPath) await openFile(electronPath);
      else await openLocalFile(f);
    }
  });
}

/* ============================================================ splitters */
function wireSplitters() {
  dragSplit(dom.splitterSidebar, (dx, start) => {
    const w = clamp(start + dx, 190, 560);
    setUI({ sidebarWidth: w });
    document.documentElement.style.setProperty('--sb-w', `${w}px`);
  }, () => state.ui.sidebarWidth, () => { persistSession(); editor.refresh(); });

  dragSplit(dom.splitterPane, (dx, start) => {
    const total = dom.viewport.clientWidth || 1;
    const ratio = clamp((start - dx) / total, 0.2, 0.8);
    setUI({ splitRatio: ratio });
    dom.viewport.style.setProperty('--split-w', `${Math.round(ratio * 100)}%`);
  }, () => Math.round((dom.viewport.clientWidth || 800) * state.ui.splitRatio), () => { persistSession(); editor.refresh(); }, true);
}

function dragSplit(handle, onMove, getStart, onEnd, invert = false) {
  if (!handle) return;
  handle.addEventListener('pointerdown', (e) => {
    e.preventDefault();
    handle.setPointerCapture(e.pointerId);
    const startX = e.clientX;
    const start = getStart();
    document.body.style.cursor = 'col-resize';
    document.body.style.userSelect = 'none';
    const move = (ev) => onMove(ev.clientX - startX, start);
    const up = (ev) => {
      handle.releasePointerCapture(ev.pointerId);
      handle.removeEventListener('pointermove', move);
      handle.removeEventListener('pointerup', up);
      document.body.style.cursor = '';
      document.body.style.userSelect = '';
      onEnd?.();
    };
    handle.addEventListener('pointermove', move);
    handle.addEventListener('pointerup', up);
  });
  handle.addEventListener('dblclick', () => {
    if (handle === dom.splitterSidebar) { setUI({ sidebarWidth: 280 }); applyLayout(); }
    else { setUI({ splitRatio: 0.46 }); applyLayout(); }
    persistSession();
    editor.refresh();
  });
}

/* ============================================================ commands */
function buildCommands() {
  const t = () => activeTab();
  return [
    { id: 'open', title: '打开文件…', desc: '按名称搜索当前文件夹', icon: 'search', hint: 'Ctrl P', run: () => quick.openPalette('files') },
    { id: 'open-file', title: '从磁盘打开文件…', desc: '直接选择 C:/D: 等任意位置的文件打开', icon: 'folder', hint: 'Ctrl O', run: openFileDialog },
    { id: 'folder', title: '打开文件夹…', desc: '选择一个文件夹用于浏览和搜索', icon: 'folder-plus', run: pickFolder },
    { id: 'save', title: '保存当前文件', icon: 'save', hint: 'Ctrl S', run: () => saveActive() },
    { id: 'reload', title: '重新加载当前文件', icon: 'refresh', hint: 'Ctrl R', run: reloadActive },
    { id: 'close', title: '关闭当前标签', icon: 'close', hint: 'Ctrl W', run: () => { const x = t(); if (x) requestClose(x.id); } },
    { id: 'close-all', title: '关闭全部标签', icon: 'close', run: () => closeMany(state.tabs.map((x) => x.id)) },
    { id: 'preview', title: '切换到预览模式', icon: 'eye', hint: 'Ctrl Shift V', run: () => setMode('preview') },
    { id: 'source', title: '切换到源码模式', icon: 'code', hint: 'Ctrl Shift S', run: () => setMode('source') },
    { id: 'split', title: '切换到分屏编辑', icon: 'split', hint: 'Ctrl Shift D', run: () => setMode('split') },
    { id: 'replace', title: '查找并替换…', desc: '在源码中查找内容并一键替换', icon: 'edit', hint: 'Ctrl H', run: () => openFindFlow(true) },
    { id: 'theme', title: '切换深色 / 浅色主题', icon: 'moon', hint: 'Ctrl Shift L', run: () => applySetting({ theme: state.settings.theme === 'dark' ? 'light' : 'dark' }) },
    { id: 'explorer', title: '显示资源管理器', icon: 'files', hint: 'Ctrl Shift E', run: () => switchView('explorer') },
    { id: 'search', title: '全文搜索', icon: 'search', hint: 'Ctrl Shift F', run: () => switchView('search') },
    { id: 'recent', title: '显示最近打开', icon: 'history', run: () => switchView('recent') },
    { id: 'bookmarks', title: '显示收藏夹', icon: 'star', run: () => switchView('bookmarks') },
    { id: 'outline', title: '显示大纲', icon: 'outline', hint: 'Ctrl Shift O', run: () => switchView('outline') },
    { id: 'settings', title: '打开设置', icon: 'settings', run: () => switchView('settings') },
    { id: 'bookmark', title: '收藏 / 取消收藏当前文件', icon: 'star', run: () => { const x = t(); if (x?.path) bookmarkEntry(x.path, x.name); else toast('没有打开的文件', { kind: 'warn' }); } },
    { id: 'copy-path', title: '复制文件路径', icon: 'copy', hint: 'Ctrl Shift C', run: () => { const x = t(); if (x?.path) copyPath(x.path); } },
    { id: 'reveal', title: '在资源管理器中显示', icon: 'folder', run: () => { const x = t(); if (x?.path) revealPath(x.path); } },
    { id: 'rename', title: '重命名当前文件', icon: 'edit', hint: 'F2', run: () => { const x = t(); if (x?.path) renameEntry(x.path); } },
    { id: 'duplicate', title: '创建当前文件副本', icon: 'files', run: () => { const x = t(); if (x?.path) duplicateEntry(x.path); } },
    { id: 'delete', title: '删除当前文件', icon: 'trash', run: () => { const x = t(); if (x?.path) deleteEntry(x.path); } },
    { id: 'info', title: '查看文件信息', icon: 'info', run: () => { const x = t(); if (x?.path) showFileInfo(x.path); } },
    { id: 'samples', title: '浏览示例文件', icon: 'sparkle', run: openSamples },
    { id: 'shortcuts', title: '查看键盘快捷键', icon: 'keyboard', hint: '?', run: showShortcuts },
    { id: 'wrap', title: '切换自动换行', icon: 'wrap', run: () => applySetting({ wordWrap: !state.settings.wordWrap }) },
    { id: 'undo', title: '撤销编辑', icon: 'undo', run: () => editor.undo() },
    { id: 'redo', title: '重做编辑', icon: 'arrow-right', run: () => editor.redo() },
    { id: 'free-memory', title: '释放内存', desc: '关闭后台未修改的 Office 编辑器并回收内存', icon: 'trash', run: () => releaseIdleMemory().then((r) => toast(r.released ? `已释放 ${r.released} 个后台编辑器` : '已回收内存', { kind: 'success', timeout: 2200 })) },
  ];
}

/* ============================================================ global hooks */
window.__peekOpen = (p, opts) => openFile(p, opts);
// Torn-off windows stay single-file: forwarded "open with" paths only go to
// normal windows.
if (!DETACHED) window.peekDesktop?.onOpenPath?.((p) => { window.__peekOpen?.(p); });
window.__peekDirty = (tab) => { patchTabNode(tab); if (tab.id === state.activeId) renderStatus(tab); };
window.__peekSetMode = (m) => setMode(m);
window.__peekSetSetting = (patch) => applySetting(patch);
window.__peekReload = (tab) => loadTab(tab, { force: true });
window.__peekOutline = (items) => sidebar.setOutline(items);
window.__peekRendered = (tab, name) => { tab.rendererName = name; if (tab.id === state.activeId) renderStatus(tab); };
window.__peekStats = (tab) => { if (tab.id === state.activeId) renderStatus(tab); };
window.__peekRefreshTree = (dir) => sidebar.refreshTree(dir);
window.__peekRenamed = (from, to) => {
  const tab = state.tabs.find((t) => t.path === from);
  if (tab) {
    watched.delete(from);
    tab.path = to;
    tab.name = baseName(to);
    tab.ext = (tab.name.includes('.') ? tab.name.split('.').pop() : '').toLowerCase();
    tab.dir = dirName(to);
    const k = fileKind(tab.name, tab.ext);
    tab.cmMode = k.cm;
    tab.hljsLang = k.hljs;
    watched.add(to);
    syncWatch();
    renderTabs();
    if (tab.id === state.activeId) { renderStatus(tab); editor.attachTab(tab); }
    persistSession();
  }
  for (const r of state.recents) if (r.path === from) { r.path = to; r.name = baseName(to); }
  for (const b of state.bookmarks) if (b.path === from) { b.path = to; b.name = baseName(to); }
  persistConfig();
};
window.__peekClosed = (p) => {
  const tab = state.tabs.find((t) => t.path === p);
  if (tab) { watched.delete(p); closeTab(tab.id); syncWatch(); }
};
window.__peekToggleDir = (dir) => sidebar.toggleDir(dir);
window.__peekBookmarks = () => { if (state.ui.sidebarView === 'bookmarks') sidebar.renderView('bookmarks'); };
window.__peekHandle = () => preview.currentHandle();
window.__peekPickFolder = () => pickFolder();
// WebView2 host hooks (Electron has its own main-process close handshake):
// the native window asks these before it closes, so unsaved Office and text
// tabs are not silently dropped.
window.__filemeowDirtyCheck = () => state.tabs.filter((t) => t.dirty).map((t) => ({
  id: t.id,
  name: t.name,
  office: isOfficeTab(t),
}));
// The Office editor pane calls this when its iframe never mounts: open the same
// file with the read-only renderer instead of leaving a blank pane.
window.__filemeowReadOnlyFallback = (tabId) => {
  const tab = state.tabs.find((t) => t.id === tabId);
  if (!tab) return;
  tab.officeDisabled = true;
  if (tab.id === state.activeId) preview.renderActive(tab, { keepScroll: false });
};
window.__filemeowSaveAllDirty = async () => {
  const dirty = state.tabs.filter((t) => t.dirty);
  for (const tab of dirty) {
    try {
      setActive(tab.id);
      await new Promise((resolve) => setTimeout(resolve, 200));
      await saveActive();
    } catch (err) {
      console.warn('[filemeow] save-before-close failed', tab.name, err);
    }
  }
  return state.tabs.filter((t) => t.dirty).length;
};
// Settings → 内存. Also reachable from the command palette / tests.
window.__peekReleaseMemory = () => releaseIdleMemory();
window.__peekMemory = () => (window.peekDesktop?.memory ? window.peekDesktop.memory() : null);

boot();
