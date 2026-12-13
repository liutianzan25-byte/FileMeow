// FileMeow — unit tests for the memory-budget policy and the lazy code-preview
// line splitter. Both are pure functions, so they can be checked without
// launching Electron:
//
//   node scripts/test-memory-budget.mjs
//
import assert from 'node:assert/strict';
import { pickPagesToRelease, pickOfficeEvictions } from '../public/js/render/budget.js';
import { splitHighlightedLines, createLineSource } from '../public/js/render/lines.js';

let passed = 0;
const test = (name, fn) => {
  fn();
  passed++;
  console.log(`ok ${passed} - ${name}`);
};

/* ------------------------------------------------------------ PDF pages */
test('nothing is released while the document fits the budget', () => {
  assert.deepEqual(pickPagesToRelease([1, 2, 3], 2, 6), []);
});

test('the oldest pages outside the guard band go first', () => {
  const order = [1, 2, 3, 4, 5, 6, 7, 8];
  assert.deepEqual(pickPagesToRelease(order, 8, 4, 1), [1, 2, 3, 4]);
});

test('the page on screen and its neighbours survive', () => {
  const order = [1, 2, 3, 4, 5, 6, 7, 8];
  const released = pickPagesToRelease(order, 2, 3, 1);
  for (const page of [1, 2, 3]) assert.ok(!released.includes(page), `page ${page} must stay live`);
  assert.equal(released.length, 5);
});

test('a release never empties the budget or loops forever', () => {
  const order = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
  const released = pickPagesToRelease(order, 5, 2, 1);
  // The guard band (3 pages) is wider than the budget, so it wins: the reader's
  // page and its neighbours are kept and everything else is dropped.
  assert.deepEqual(order.filter((p) => !released.includes(p)), [4, 5, 6]);
});

test('everything inside the guard band is kept even below the budget', () => {
  const released = pickPagesToRelease([9, 10], 9, 1, 2);
  assert.deepEqual(released, []);
});

/* ------------------------------------------------------------ Office tabs */
test('no Office editor is released below the limit', () => {
  const entries = [{ id: 'a', usedAt: 1 }, { id: 'b', usedAt: 2 }];
  assert.deepEqual(pickOfficeEvictions(entries, 'b', 3), []);
});

test('the least recently used clean editor is released first', () => {
  const entries = [{ id: 'a', usedAt: 1 }, { id: 'b', usedAt: 2 }, { id: 'c', usedAt: 3 }, { id: 'd', usedAt: 4 }];
  assert.deepEqual(pickOfficeEvictions(entries, 'd', 2), ['a', 'b']);
});

test('a dirty editor is skipped, and its neighbour is released instead', () => {
  const entries = [{ id: 'a', usedAt: 1 }, { id: 'b', usedAt: 2 }, { id: 'c', usedAt: 3 }, { id: 'd', usedAt: 4 }];
  const released = pickOfficeEvictions(entries, 'd', 2, (entry) => entry.id !== 'a');
  assert.deepEqual(released, ['b', 'c']);
});

test('the visible editor is never released', () => {
  const entries = [{ id: 'a', usedAt: 1 }, { id: 'b', usedAt: 2 }, { id: 'c', usedAt: 3 }];
  assert.deepEqual(pickOfficeEvictions(entries, 'a', 0, () => true), ['b', 'c']);
});

test('a throwing release gate keeps the editor', () => {
  const entries = [{ id: 'a', usedAt: 1 }, { id: 'b', usedAt: 2 }];
  const released = pickOfficeEvictions(entries, 'b', 1, () => { throw new Error('nope'); });
  assert.deepEqual(released, []);
});

/* ------------------------------------------------------------ line source */
test('plain lines are produced one at a time', () => {
  const next = createLineSource({ html: null, plain: ['a<b', 'c'], escape: (s) => s.replace('<', '&lt;') });
  assert.equal(next(), 'a&lt;b');
  assert.equal(next(), 'c');
  assert.equal(next(), null);
});

test('highlighted markup is split per line with tags reopened', () => {
  const html = '<span class="hljs-string">line one\nline two</span>';
  const lines = [...splitHighlightedLines(html)];
  assert.equal(lines.length, 2);
  assert.equal(lines[0], '<span class="hljs-string">line one</span>');
  assert.equal(lines[1], '<span class="hljs-string">line two</span>');
});

test('a single-line document still yields its line', () => {
  assert.deepEqual([...splitHighlightedLines('hello')], ['hello']);
});

/* ------------------------------------------------------------ report */
console.log(`\n${passed} checks passed`);
