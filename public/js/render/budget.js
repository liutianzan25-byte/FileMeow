// FileMeow — memory-budget policy.
//
// Two renderers keep expensive live objects around: the PDF preview holds a
// canvas (device-pixel sized) plus a text layer per visible page, and every open
// Office tab owns a whole embedded editor in its own renderer process.  Neither
// can simply be thrown away while it is on screen or holds unsaved work, so the
// release decision lives here as pure functions: no DOM, no Electron, easy to
// unit-test (scripts/test-memory-budget.mjs).

/**
 * Which PDF pages may be dropped to stay inside `budget` live pages.
 *
 * @param {number[]} order   page numbers that currently have a live canvas,
 *                           oldest first (the renderer pushes on every render).
 * @param {number}   anchor  the page the reader is looking at.
 * @param {number}   budget  maximum number of live pages to keep.
 * @param {number}   [guard] pages around the anchor that must never be dropped.
 * @returns {number[]} page numbers to release, oldest first.
 */
export function pickPagesToRelease(order, anchor, budget, guard = 1) {
  if (!Array.isArray(order) || order.length <= budget) return [];
  const keep = new Set();
  for (let i = anchor - guard; i <= anchor + guard; i++) keep.add(i);
  const live = order.slice();
  const out = [];
  while (live.length > budget) {
    const at = live.findIndex((page) => !keep.has(page));
    if (at < 0) break; // everything left is on screen — keep it and trim later
    out.push(live[at]);
    live.splice(at, 1);
  }
  return out;
}

/**
 * Which Office editors may be torn down to stay inside `limit` live editors.
 *
 * @param {{id: string, usedAt: number}[]} entries live editors, oldest first.
 * @param {string|null} keep  the tab the user is looking at (never released).
 * @param {number} limit      maximum number of live editors.
 * @param {(entry: {id: string, usedAt: number}) => boolean} [canRelease]
 *        extra gate supplied by the caller (unsaved edits, pending save, ...).
 * @returns {string[]} ids to release, oldest first.
 */
export function pickOfficeEvictions(entries, keep, limit, canRelease = () => true) {
  if (!Array.isArray(entries)) return [];
  const max = Math.max(0, limit);
  let excess = entries.length - max;
  if (excess <= 0) return [];
  const out = [];
  for (const entry of entries) {
    if (excess <= 0) break;
    if (!entry || entry.id === keep) continue;
    let ok = false;
    try { ok = canRelease(entry) === true; } catch { ok = false; }
    if (!ok) continue;
    out.push(entry.id);
    excess--;
  }
  return out;
}
