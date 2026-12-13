// Cuts the engine UI FileMeow never exposes out of the vendored GenOffice
// sources, so the rebuilt renderer no longer ships it.
//
//   node scripts/office-renderer/prune.mjs            # dry run (reports only)
//   node scripts/office-renderer/prune.mjs --apply    # edit the vendored sources
//
// Every edit is an exact match: if the upstream source moves, the script fails
// loudly instead of producing a subtly wrong bundle. `npm install` restores the
// pristine sources, so re-run this before every office-renderer build.
//
// What it removes (Word):
//   * 设计 / 引用 / 邮件 / 审阅 ribbon tab implementations. FileMeow's band only
//     ever shows 开始 and 插入 (see compact/word.js enforceBandTab), so these
//     components are unreachable code — their branches now render nothing.
//   * Kept on purpose: 开始 / 插入 (the band is built from them), 图片 (contextual),
//     布局 (the engine itself requests it for page setup), 表格设计 (after insert),
//     视图 (it is the fallback branch, so an unexpected tab still renders a band).
import fs from 'node:fs/promises'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url))
const root = path.resolve(here, '..', '..')
const PKG = path.join(root, 'node_modules', '@bitclub.ai', 'opendesk-office')
const RIBBON = path.join(PKG, 'dist', 'vendor', 'apps', 'docs', 'src', 'renderer', 'components', 'Ribbon.tsx')

const DROP_TABS = ['design', 'references', 'mailings', 'review']
const COMPONENT = {
  design: 'DesignTab',
  references: 'ReferencesTab',
  mailings: 'MailingsTab',
  review: 'ReviewTab',
}

/** Exact-match edits, applied in order; each must match or the run aborts. */
function buildEdits(src) {
  const edits = []
  for (const tab of DROP_TABS) {
    const name = COMPONENT[tab]
    // import identifier: the block lists one per line, two-space indent
    edits.push({
      label: `drop ${name} import`,
      find: `  ${name},\n`,
      replace: '',
    })
    // the tab's render branch: `: tab === 'x' ? (<Name ... />)` -> `(null)`
    const re = new RegExp(`: tab === '${tab}' \\? \\(\\s*<${name}[\\s\\S]*?/>\\s*\\)`)
    const m = src.match(re)
    if (!m) throw new Error(`prune: could not find the ${tab} render branch in Ribbon.tsx`)
    edits.push({ label: `blank ${tab} branch`, find: m[0], replace: `: tab === '${tab}' ? (null)` })
  }
  return edits
}

const apply = process.argv.includes('--apply')
let src = await fs.readFile(RIBBON, 'utf8')
const edits = buildEdits(src)

let changed = 0
for (const edit of edits) {
  if (!src.includes(edit.find)) {
    if (edit.label.startsWith('drop ') && !src.includes(edit.find)) {
      // already pruned (idempotent re-run)
      console.log(`skip ${edit.label} (already applied)`)
      continue
    }
    throw new Error(`prune: edit "${edit.label}" did not match`)
  }
  src = src.replace(edit.find, edit.replace)
  changed++
}

console.log(`[prune] ${changed} edits ready (${DROP_TABS.length} tabs: ${DROP_TABS.join(', ')})`)
if (!apply) {
  console.log('[prune] dry run — re-run with --apply to write the vendored sources')
  process.exit(0)
}

if (changed) {
  const backup = `${RIBBON}.pristine`
  try { await fs.access(backup) } catch { await fs.copyFile(RIBBON, backup) }
  await fs.writeFile(RIBBON, src, 'utf8')
  console.log(`[prune] wrote ${path.relative(root, RIBBON)}`)
}
