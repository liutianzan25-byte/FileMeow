import { mkdir, copyFile, readdir, stat, rm } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
const nm = path.join(root, 'node_modules');
const out = path.join(root, 'public', 'vendor');

const jobs = [
  ['marked/lib/marked.esm.js', 'marked.esm.js'],
  ['dompurify/dist/purify.es.mjs', 'purify.es.mjs'],
  ['mammoth/mammoth.browser.min.js', 'mammoth.browser.min.js'],
  ['xlsx/dist/xlsx.full.min.js', 'xlsx.full.min.js'],
  ['pdfjs-dist/build/pdf.min.mjs', 'pdfjs/pdf.min.mjs'],
  ['pdfjs-dist/build/pdf.worker.min.mjs', 'pdfjs/pdf.worker.min.mjs'],
  ['codemirror/lib/codemirror.js', 'codemirror/codemirror.js'],
  ['codemirror/lib/codemirror.css', 'codemirror/codemirror.css'],
  ['codemirror/addon', 'codemirror/addon', { ext: ['.js', '.css'] }],
  ['codemirror/mode', 'codemirror/mode', { ext: ['.js'] }],
  ['codemirror/keymap/sublime.js', 'codemirror/keymap/sublime.js'],
  ['codemirror/theme/material-darker.css', 'codemirror/theme/material-darker.css'],
  ['codemirror/theme/eclipse.css', 'codemirror/theme/eclipse.css'],
  ['@highlightjs/cdn-assets/es/highlight.min.js', 'hljs/es/common.js'],
  ['@highlightjs/cdn-assets/es/core.min.js', 'hljs/es/core.js'],
  ['@highlightjs/cdn-assets/es/languages', 'hljs/es/languages', { ext: ['.js'], rename: (n) => n.replace(/\.min\.js$/, '.js') }],
  ['@highlightjs/cdn-assets/styles/github-dark.min.css', 'hljs/github-dark.css'],
  ['@highlightjs/cdn-assets/styles/github.min.css', 'hljs/github.css'],
  ['@highlightjs/cdn-assets/styles/atom-one-dark.min.css', 'hljs/atom-one-dark.css'],
  ['@highlightjs/cdn-assets/styles/tokyo-night-dark.min.css', 'hljs/tokyo-night-dark.css'],
  ['fflate/esm', 'fflate', { ext: ['.js', '.mjs'] }],
];

async function copyTree(src, dest, filter) {
  const info = await stat(src);
  if (info.isDirectory()) {
    await mkdir(dest, { recursive: true });
    for (const entry of await readdir(src)) {
      await copyTree(path.join(src, entry), path.join(dest, filter?.rename ? filter.rename(entry) : entry), filter);
    }
    return;
  }
  if (filter?.ext && !filter.ext.includes(path.extname(src))) return;
  await mkdir(path.dirname(dest), { recursive: true });
  await copyFile(src, dest);
}

await rm(path.join(out, 'hljs'), { recursive: true, force: true });

let count = 0;
for (const [from, to, filter] of jobs) {
  const src = path.join(nm, from);
  try {
    await copyTree(src, path.join(out, to), filter);
    count++;
  } catch (err) {
    console.error(`[vendor] skipped ${from}: ${err.message}`);
  }
}
console.log(`[vendor] ${count}/${jobs.length} bundles copied to public/vendor`);
