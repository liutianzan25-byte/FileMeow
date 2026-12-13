// Audit: every id the UI JS looks up must exist in index.html (or be created by
// the JS itself). A getElementById() on a removed node throws at boot and takes
// the whole window down, which is exactly the kind of bug a port introduces.
//
//   node scripts/audit-dom-ids.mjs [repoRoot]
import fs from 'node:fs'
import path from 'node:path'

const root = process.argv[2] || '.'
const htmlFiles = fs.readdirSync(path.join(root, 'public')).filter((f) => f.endsWith('.html'))
const htmlIds = new Set()
for (const file of htmlFiles) {
  const html = fs.readFileSync(path.join(root, 'public', file), 'utf8')
  for (const m of html.matchAll(/\bid="([^"]+)"/g)) htmlIds.add(m[1])
}

const jsFiles = []
function walk(dir) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name)
    if (e.isDirectory()) walk(full)
    else if (e.name.endsWith('.js')) jsFiles.push(full)
  }
}
walk(path.join(root, 'public', 'js'))

const lookup = new Map()
for (const file of jsFiles) {
  const text = fs.readFileSync(file, 'utf8')
  for (const m of text.matchAll(/getElementById\(\s*'([^']+)'\s*\)/g)) {
    if (!lookup.has(m[1])) lookup.set(m[1], new Set())
    lookup.get(m[1]).add(path.relative(root, file))
  }
  for (const m of text.matchAll(/querySelector\(\s*'#([A-Za-z0-9_-]+)'\s*\)/g)) {
    if (!lookup.has(m[1])) lookup.set(m[1], new Set())
    lookup.get(m[1]).add(path.relative(root, file))
  }
}

// ids the JS creates itself (createElement + .id = '...') count as present
const created = new Set()
for (const file of jsFiles) {
  const text = fs.readFileSync(file, 'utf8')
  for (const m of text.matchAll(/\.id\s*=\s*'([^']+)'/g)) created.add(m[1])
  for (const m of text.matchAll(/\bid:\s*'([A-Za-z0-9_-]+)'/g)) created.add(m[1])
  for (const m of text.matchAll(/id="([A-Za-z0-9_-]+)"/g)) created.add(m[1])
}

// Guarded lookups and ids owned by the GenOffice editor page, not by index.html.
const allow = new Set(['root', 'render-tools', 'source-tools'])

const missing = [...lookup.entries()]
  .filter(([id]) => !htmlIds.has(id) && !created.has(id) && !allow.has(id))
  .sort((a, b) => a[0].localeCompare(b[0]))

console.log(`index.html ids: ${htmlIds.size}, ids looked up in JS: ${lookup.size}`)
if (missing.length === 0) {
  console.log('every looked-up id exists in the HTML, is created by the JS, or is allowlisted')
} else {
  console.log(`ids looked up but never defined (${missing.length}):`)
  for (const [id, files] of missing) console.log(`  ${id}  <- ${[...files].join(', ')}`)
}
