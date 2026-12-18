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
    // How long "最近打开" keeps entries, and how old a saved tab session may be
    // to be restored on launch. 0 disables the feature; both cap at one month.
    recentDays: 3,
    restoreDays: 30,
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

export const DAY_MS = 24 * 60 * 60 * 1000;
export const MAX_RANGE_DAYS = 30;
export const DEFAULT_RECENT_DAYS = 3;
export const DEFAULT_RESTORE_DAYS = 30;
// Presets offered by Settings → 历史记录与恢复. 0 means "off".
export const RECENT_RANGE_CHOICES = [0, 1, 3, 7, 14, 30];
export const RESTORE_RANGE_CHOICES = [0, 1, 3, 7, 30];

/** Clamp a stored day count into 0…30; invalid/missing values use the default. */
export function normalizeRangeDays(value, fallback) {
  if (value === null || value === undefined || value === '') return fallback;
  const n = Number(value);
  if (!Number.isFinite(n)) return fallback;
  return Math.min(MAX_RANGE_DAYS, Math.max(0, Math.round(n)));
}

export const recentDays = () => normalizeRangeDays(state.settings.recentDays, DEFAULT_RECENT_DAYS);
export const restoreDays = () => normalizeRangeDays(state.settings.restoreDays, DEFAULT_RESTORE_DAYS);

/** Human label for a day count: 3 → "3 天", 7 → "一周", 30 → "一个月". */
export function rangeDaysLabel(days) {
  const n = normalizeRangeDays(days, 0);
  if (n === 7) return '一周';
  if (n === 14) return '两周';
  if (n === 30) return '一个月';
  return `${n} 天`;
}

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

/** Stored history: valid entries no older than one month (the maximum range). */
export function trimRecentStore(list, now = Date.now()) {
  if (!Array.isArray(list)) return [];
  const horizon = MAX_RANGE_DAYS * DAY_MS;
  return list.filter((entry) => entry && typeof entry.at === 'number' && now - entry.at <= horizon);
}

/** What "最近打开"/quick open show: only within the chosen viewing range. */
export function visibleRecents(list = state.recents, now = Date.now()) {
  if (!Array.isArray(list)) return [];
  const days = recentDays();
  if (days <= 0) return [];
  const ttl = days * DAY_MS;
  return list.filter((entry) => entry && typeof entry.at === 'number' && now - entry.at <= ttl);
}

export function pushRecent(entry) {
  if (!entry || !entry.path) return;
  if (recentDays() <= 0) {
    // History is switched off: keep nothing, including entries recorded before
    // the setting changed.
    if (state.recents.length) { state.recents = []; emit('recents'); persistConfig(); }
    return;
  }
  state.recents = [entry, ...trimRecentStore(state.recents).filter((r) => r.path !== entry.path)].slice(0, 60);
  emit('recents');
  persistConfig();
}

export function setSettings(patch) {
  Object.assign(state.settings, patch);
  if (patch && 'recentDays' in patch) {
    // "从不保留" drops stored history for good. A finite range only changes
    // what is shown: entries stay stored for up to a month, so widening the
    // viewing range later brings back older items that are still within it.
    if (recentDays() <= 0) state.recents = [];
    emit('recents');
  }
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
      // When this session was last alive. Boot uses it to honour the
      // "打开新文件时恢复未关闭的文件" range instead of restoring forever.
      savedAt: Date.now(),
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

/** Whether a saved tab session is recent enough to be restored on launch. */
export function sessionRestorable(session, now = Date.now()) {
  if (!session || typeof session !== 'object') return false;
  const days = restoreDays();
  if (days <= 0) return false;
  // Sessions written before savedAt existed get one chance to restore; the
  // next persistSession() stamps them with the current time.
  if (session.savedAt === undefined || session.savedAt === null) return true;
  const savedAt = Number(session.savedAt);
  if (!Number.isFinite(savedAt) || savedAt <= 0) return false;
  return now - savedAt <= days * DAY_MS;
}
