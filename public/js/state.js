import { uid } from './util.js';

const listeners = new Map();

export function on(evt, fn) {
  if (!listeners.has(evt)) listeners.set(evt, new Set());
  listeners.get(evt).add(fn);
  return () => listeners.get(evt).delete(fn);
}

export function emit(evt, payload) {
  const set = listeners.get(evt);
  if (set) for (const fn of [...set]) fn(payload);
}

export const state = {
  boot: null,
  activeRoot: null,
  tabs: [],
  activeId: null,
  // Torn-off windows boot one file and must not overwrite the main window's
  // saved session (all windows share the same localStorage origin).
  suppressSession: false,
  recents: [],
  bookmarks: [],
  settings: {
    theme: 'dark',
    fontSize: 14,
    editorFontSize: 13,
    wordWrap: true,
    showHidden: false,
    tabSize: 2,
    mdWidth: 1020,
    autoSave: false,
  },
  ui: {
    sidebarView: 'explorer',
    // The explorer starts closed; open it deliberately with Ctrl+Shift+E or the
    // activity-bar icon.
    sidebarVisible: false,
    sidebarWidth: 280,
    splitRatio: 0.46,
  },
};

export const activeTab = () => state.tabs.find((t) => t.id === state.activeId) || null;

export function makeTab(props) {
  return {
    id: uid('tab'),
    path: null,
    name: '未命名',
    ext: '',
    dir: null,
    meta: null,
    doc: null,
    dirty: false,
    mode: 'preview',
    loading: true,
    error: null,
    origin: 'fs',
    localFile: null,
    // Counters that let the renderer refresh tab.meta.content only when the
    // editor buffer actually changed (see preview.renderActive).
    textVersion: 0,
    syncedVersion: 0,
    previewState: {},
    savedAt: 0,
    ...props,
  };
}

export function addTab(tab, { activate = true, index = null } = {}) {
  const existing = tab.path && state.tabs.find((t) => t.path === tab.path && t.origin === tab.origin);
  if (existing) {
    if (activate) setActive(existing.id);
    return existing;
  }
  if (index === null) state.tabs.push(tab);
  else state.tabs.splice(index, 0, tab);
  if (activate) state.activeId = tab.id;
  emit('tabs');
  if (activate) emit('active', tab);
  persistSession();
  return tab;
}

export function setActive(id) {
  if (state.activeId === id) return;
  state.activeId = id;
  emit('tabs');
  emit('active', activeTab());
  persistSession();
}

export function closeTab(id) {
  const idx = state.tabs.findIndex((t) => t.id === id);
  if (idx < 0) return null;
  const [tab] = state.tabs.splice(idx, 1);
  if (tab.doc) { try { tab.doc.cm = null; } catch { /* noop */ } }
  if (state.activeId === id) {
    const next = state.tabs[Math.min(idx, state.tabs.length - 1)] || null;
    state.activeId = next ? next.id : null;
  }
  emit('tabs');
  emit('active', activeTab());
  persistSession();
  return tab;
}

export function updateTab(id, patch, { silent = false } = {}) {
  const tab = state.tabs.find((t) => t.id === id);
  if (!tab) return null;
  Object.assign(tab, patch);
  emit('tabs');
  // `silent` is used for metadata-only refreshes of live editor tabs (Office
  // watchers, external saves): re-emitting "active" would re-run the renderer
  // and recreate the whole webview, which is exactly the flash/lag we avoid.
  if (!silent && id === state.activeId) emit('active', tab);
  return tab;
}

export function touchTab(id) {
  const tab = state.tabs.find((t) => t.id === id);
  if (tab) emit('tab-patch', tab);
  return tab;
}

export const RECENT_TTL_MS = 3 * 24 * 60 * 60 * 1000;

export function pruneRecents(list, now = Date.now()) {
  if (!Array.isArray(list)) return [];
  return list.filter((entry) => entry && typeof entry.at === 'number' && now - entry.at <= RECENT_TTL_MS);
}

export function pushRecent(entry) {
  if (!entry || !entry.path) return;
  state.recents = [entry, ...pruneRecents(state.recents).filter((r) => r.path !== entry.path)].slice(0, 60);
  emit('recents');
  persistConfig();
}

export function setSettings(patch) {
  Object.assign(state.settings, patch);
  emit('settings', state.settings);
  persistConfig();
}

export function setUI(patch) {
  Object.assign(state.ui, patch);
  emit('ui', state.ui);
}

let configTimer = null;
export function persistConfig() {
  clearTimeout(configTimer);
  configTimer = setTimeout(async () => {
    try {
      const { api } = await import('./api.js');
      await api.config({
        bookmarks: state.bookmarks,
        recent: state.recents,
        settings: state.settings,
      });
    } catch { /* offline / server gone */ }
  }, 400);
}

const SESSION_KEY = 'filemeow.session.v1';
const LEGACY_SESSION_KEY = 'filemeow.session.v1';

export function persistSession() {
  if (state.suppressSession) return;
  try {
    const data = {
      sidebarWidth: state.ui.sidebarWidth,
      sidebarView: state.ui.sidebarView,
      splitRatio: state.ui.splitRatio,
      tabs: state.tabs.filter((t) => t.origin === 'fs' && t.path).map((t) => ({ path: t.path, mode: t.mode })),
      activePath: activeTab()?.path || null,
    };
    localStorage.setItem(SESSION_KEY, JSON.stringify(data));
  } catch { /* storage full / disabled */ }
}

export function readSession() {
  try {
    return JSON.parse(localStorage.getItem(SESSION_KEY) || localStorage.getItem(LEGACY_SESSION_KEY) || 'null');
  } catch {
    return null;
  }
}