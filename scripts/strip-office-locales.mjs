// Removes the GenOffice locale chunks FileMeow does not ship (only zh + en are
// kept). These are the per-language UI bundles the Office renderer lazy-loads;
// the 184 other languages cost ~9 MB in the install for nothing.
//
//   node scripts/strip-office-locales.mjs [assetsDir] [--dry-run]
//
// Also imported by build-portable.mjs so every packaged app stays clean.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const KEEP = /^(zh|en)([-_]|$)/i
const LOCALE = /^([a-z]{2,3})([-_][A-Za-z]{2,4})?[-_]/

/** @returns {{removed:number, bytes:number}} */
export function stripOfficeLocales(assetsDir, { dryRun = false } = {}) {
  const dir = path.resolve(assetsDir)
  if (!fs.existsSync(dir)) return { removed: 0, bytes: 0 }
  let removed = 0
  let bytes = 0
  for (const name of fs.readdirSync(dir)) {
    if (!name.endsWith('.js')) continue
    if (!LOCALE.test(name)) continue
    if (KEEP.test(name)) continue
    const file = path.join(dir, name)
    bytes += fs.statSync(file).size
    if (!dryRun) fs.rmSync(file, { force: true })
    removed++
  }
  return { removed, bytes }
}

const isCli = process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)
if (isCli) {
  const dir = path.resolve(process.argv[2] || path.join('office', 'renderer', 'assets'))
  const dryRun = process.argv.includes('--dry-run')
  const { removed, bytes } = stripOfficeLocales(dir, { dryRun })
  console.log(`${dryRun ? 'would remove' : 'removed'} ${removed} locale chunks, ${(bytes / 1024 / 1024).toFixed(2)} MB from ${dir}`)
}
