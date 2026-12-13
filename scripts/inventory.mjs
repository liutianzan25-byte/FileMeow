// Prints where the project's files and dependencies live, with sizes.
//   node scripts/inventory.mjs
import fs from 'node:fs'
import path from 'node:path'

const root = process.cwd()
function size(dir) {
  let bytes = 0
  let files = 0
  const walk = (p) => {
    let entries
    try { entries = fs.readdirSync(p, { withFileTypes: true }) } catch { return }
    for (const e of entries) {
      const full = path.join(p, e.name)
      if (e.isDirectory()) walk(full)
      else {
        try { bytes += fs.statSync(full).size; files++ } catch { /* locked */ }
      }
    }
  }
  walk(dir)
  return { bytes, files }
}
const mb = (n) => (n / 1024 / 1024).toFixed(1) + ' MB'
const rows = []
const local = process.env.LOCALAPPDATA || ''
const targets = [
  ['project root', root],
  ['  electron/', path.join(root, 'electron')],
  ['  server/', path.join(root, 'server')],
  ['  public/', path.join(root, 'public')],
  ['  office/ (GenOffice runtime)', path.join(root, 'office')],
  ['  node_modules/ (deps)', path.join(root, 'node_modules')],
  ['  scripts/', path.join(root, 'scripts')],
  ['  webview2/ (C# host + SDK)', path.join(root, 'webview2')],
  ['  backup/', path.join(root, 'backup')],
  ['  artifacts/', path.join(root, 'artifacts')],
  ['  dist/ (portable build)', path.join(root, 'dist')],
  ['.git/', path.join(root, '.git')],
  ['installed app', path.join(local, 'Programs', 'FileMeow', 'resources', 'app')],
  ['installed runtime files', path.join(local, 'Programs', 'FileMeow')],
  ['user data', path.join(local, 'FileMeow')],
]
for (const [label, dir] of targets) {
  if (!fs.existsSync(dir)) { rows.push([label, 'missing', '']); continue }
  const { bytes, files } = size(dir)
  rows.push([label, mb(bytes), String(files)])
}
const width = Math.max(...rows.map((r) => r[0].length)) + 2
for (const [label, a, b] of rows) {
  console.log(label.padEnd(width) + a.padStart(10) + (b ? b.padStart(8) + ' files' : ''))
}
