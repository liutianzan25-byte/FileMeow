// Contract test for the HTTP API the FileMeow UI uses (the C# host's port of
// server/index.js). Runs against a live FileMeowServer.exe:
//
//   node scripts/test-ui-api.mjs <baseUrl> [workDir]
//
// Covers bootstrap/config, listing, reading (text + binary + Range), saving,
// rename/duplicate/delete, search, grep, the file-watch SSE, and new-file.
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'

const base = process.argv[2]
if (!base) {
  console.error('usage: node test-ui-api.mjs <baseUrl> [workDir]')
  process.exit(2)
}
const work = process.argv[3] || fs.mkdtempSync(path.join(os.tmpdir(), 'filemeow-api-'))
fs.mkdirSync(path.join(work, 'sub'), { recursive: true })
fs.writeFileSync(path.join(work, 'note.md'), '# 鏍囬\n\nneedle 鍦ㄤ腑鏂囬噷\n', 'utf8')
fs.writeFileSync(path.join(work, 'sub', 'code.js'), 'const needle = 1\n', 'utf8')
fs.writeFileSync(path.join(work, 'bin.dat'), Buffer.from([0, 1, 2, 0, 3]))
fs.writeFileSync(path.join(work, 'big.txt'), 'x'.repeat(1_500_000), 'utf8')

let failures = 0
const check = (name, ok, detail) => {
  console.log(`${ok ? 'ok  ' : 'FAIL'}  ${name}${detail ? '  (' + detail + ')' : ''}`)
  if (!ok) failures++
}

async function json(url, opts) {
  const res = await fetch(base + url, opts ? { ...opts, headers: { 'content-type': 'application/json' } } : undefined)
  const text = await res.text()
  let data = null
  try { data = JSON.parse(text) } catch { data = text }
  if (!res.ok) throw new Error(`${url} -> ${res.status} ${text.slice(0, 120)}`)
  return data
}
const enc = encodeURIComponent
const post = (url, body) => json(url, { method: 'POST', body: JSON.stringify(body) })

const boot = await json('/api/bootstrap')
check('bootstrap has version + cwd', typeof boot.version === 'string' && typeof boot.cwd === 'string', `${boot.version} ${boot.cwd}`)
check('bootstrap has config', boot.config && typeof boot.config === 'object')

const cfg = await json('/api/config')
check('config GET', cfg && typeof cfg === 'object')
const saved = await post('/api/config', { theme: 'light' })
check('config POST returns the config', !!saved && typeof saved === 'object' && !!saved.settings, Object.keys(saved || {}).join(','))

const listing = await json('/api/list?path=' + enc(work))
const names = (listing.entries || []).map((e) => e.name)
check('list returns entries', Array.isArray(listing.entries) && names.includes('note.md') && names.includes('sub'), names.join(','))
check('list marks directories', listing.entries.some((e) => e.name === 'sub' && e.dir === true))

const meta = await json('/api/file?path=' + enc(path.join(work, 'note.md')))
check('file returns content + encoding', typeof meta.content === 'string' && meta.content.includes('needle'), meta.encoding)

const rawRes = await fetch(base + '/api/raw?path=' + enc(path.join(work, 'note.md')))
const rawBytes = Buffer.from(await rawRes.arrayBuffer())
check('raw returns the file bytes', rawBytes.equals(fs.readFileSync(path.join(work, 'note.md'))), `${rawBytes.length} B`)

const rangeRes = await fetch(base + '/api/raw?path=' + enc(path.join(work, 'note.md')), { headers: { Range: 'bytes=0-9' } })
check('raw supports Range', rangeRes.status === 206, `${rangeRes.status} ${rangeRes.headers.get('content-length')} B`)

const savedFile = await post('/api/save', { path: path.join(work, 'note.md'), content: 'saved needle\n', encoding: 'utf8' })
check('save reports mtime + size', typeof savedFile.mtime === 'number' && savedFile.size === 13, JSON.stringify(savedFile))
check('save wrote the content', fs.readFileSync(path.join(work, 'note.md'), 'utf8') === 'saved needle\n')

// A stale baseMtime must be refused (409) unless the caller forces the write.
let conflictStatus = 0
let conflictBody = ''
{
  const res = await fetch(base + '/api/save', {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ path: path.join(work, 'note.md'), content: 'stale\n', encoding: 'utf8', baseMtime: savedFile.mtime - 60000 }),
  })
  conflictStatus = res.status
  conflictBody = await res.text()
}
check('stale save is refused', conflictStatus === 409 && conflictBody.includes('外部'), `${conflictStatus} ${conflictBody.slice(0, 60)}`)
const forced = await post('/api/save', { path: path.join(work, 'note.md'), content: 'forced\n', encoding: 'utf8', baseMtime: savedFile.mtime - 60000, force: true })
check('force bypasses the conflict', typeof forced.mtime === 'number' && fs.readFileSync(path.join(work, 'note.md'), 'utf8') === 'forced\n')

// Encoding detection: UTF-16LE with BOM must not come back as binary/mojibake.
const utf16Path = path.join(work, 'utf16.txt')
fs.writeFileSync(utf16Path, Buffer.concat([Buffer.from([0xff, 0xfe]), Buffer.from('中文 UTF-16\n', 'utf16le')]))
const utf16 = await json('/api/file?path=' + enc(utf16Path))
check('detects UTF-16LE', typeof utf16.content === 'string' && utf16.content.includes('中文 UTF-16'), `${utf16.encoding} kind=${utf16.kind}`)

// Binary files report kind=binary and no content instead of blowing up the tab.
const bin = await json('/api/file?path=' + enc(path.join(work, 'bin.dat')))
check('binary file is flagged', bin.kind === 'binary' && bin.content === null, `kind=${bin.kind}`)

const renamed = await post('/api/rename', { path: path.join(work, 'note.md'), to: 'renamed.md' })
check('rename', fs.existsSync(path.join(work, 'renamed.md')) && !fs.existsSync(path.join(work, 'note.md')), JSON.stringify(renamed).slice(0, 60))

const copied = await post('/api/duplicate', { path: path.join(work, 'renamed.md') })
const copyPath = copied.path || ''
check('duplicate creates a copy', !!copyPath && fs.existsSync(copyPath), copyPath)

// search matches file *names* (content search is grep), so look for the renamed file.
const search = await json(`/api/search?root=${enc(work)}&q=renamed&limit=50`)
check('search finds the file by name', Array.isArray(search.results) && search.results.length >= 1, `${search.results?.length} hits`)

const grep = await json(`/api/grep?root=${enc(work)}&q=needle&limit=50`)
check('grep finds the line', Array.isArray(grep.results) && grep.results.length >= 1, `${grep.results?.length} matches scanned=${grep.scanned}`)

// The UI watches open *files*; the response must echo the registered paths.
const watchedFile = path.join(work, 'big.txt')
const watch = await post('/api/watch', { paths: [watchedFile] })
check('watch registers the file', Array.isArray(watch.watching) && watch.watching.some((p) => p.endsWith('big.txt')), JSON.stringify(watch).slice(0, 80))

// SSE: a write under the watched root must arrive as a change event.
const controller = new AbortController()
let sseText = ''
const ssePromise = (async () => {
  const res = await fetch(base + '/api/events', { signal: controller.signal })
  const reader = res.body.getReader()
  const decoder = new TextDecoder()
  const deadline = Date.now() + 6000
  while (Date.now() < deadline) {
    const { value, done } = await reader.read()
    if (done) break
    sseText += decoder.decode(value, { stream: true })
    if (sseText.includes('"type":"change"')) return true
  }
  return false
})().catch(() => false)
await new Promise((r) => setTimeout(r, 300))
fs.appendFileSync(watchedFile, ' changed by another program\\n')
const sawChange = await ssePromise
controller.abort()
check('watch emits change over SSE', sawChange, sseText.replace(/\n/g, ' ').slice(0, 90))

const removed = await post('/api/delete', { path: path.join(work, 'bin.dat'), permanent: true })
check('delete removes the file', removed.ok === true && !fs.existsSync(path.join(work, 'bin.dat')))

// ---- grep options --------------------------------------------------------
const grepFile = path.join(work, 'regex.txt')
fs.writeFileSync(grepFile, 'abc123\nABC456\n', 'utf8')
const reGrep = await json(`/api/grep?root=${enc(work)}&q=${enc('abc\\d+')}&regex=1&limit=20`)
check('grep supports regex', Array.isArray(reGrep.results) && reGrep.results.length >= 1, `${reGrep.results?.length} hits`)
const caseGrep = await json(`/api/grep?root=${enc(work)}&q=ABC&case=1&limit=20`)
const looseGrep = await json(`/api/grep?root=${enc(work)}&q=ABC&limit=20`)
check('grep honours case sensitivity', caseGrep.results.length < looseGrep.results.length, `${caseGrep.results.length} vs ${looseGrep.results.length}`)

// ---- hidden files --------------------------------------------------------
fs.writeFileSync(path.join(work, '.hidden.md'), 'secret\n', 'utf8')
const plainList = await json('/api/list?path=' + enc(work))
const hiddenList = await json('/api/list?path=' + enc(work) + '&hidden=1')
check('hidden files are filtered by default', !plainList.entries.some((e) => e.name === '.hidden.md'))
check('hidden=1 reveals them', hiddenList.entries.some((e) => e.name === '.hidden.md'))

// ---- large file truncation ----------------------------------------------
const largePath = path.join(work, 'large.txt')
fs.writeFileSync(largePath, 'y'.repeat(13 * 1024 * 1024))
const large = await json('/api/file?path=' + enc(largePath))
check('large text is truncated at the cap', large.truncated === true && typeof large.content === 'string'
  && large.content.length <= 12 * 1024 * 1024 && large.content.length > 11 * 1024 * 1024, `${large.content?.length} chars`)

// ---- external delete arrives as `removed` -------------------------------
const doomed = path.join(work, 'doomed.txt')
fs.writeFileSync(doomed, 'bye\n', 'utf8')
await post('/api/watch', { paths: [doomed] })
const c2 = new AbortController()
let removedText = ''
const removedPromise = (async () => {
  const res = await fetch(base + '/api/events', { signal: c2.signal })
  const reader = res.body.getReader()
  const decoder = new TextDecoder()
  const deadline = Date.now() + 6000
  while (Date.now() < deadline) {
    const { value, done } = await reader.read()
    if (done) break
    removedText += decoder.decode(value, { stream: true })
    if (removedText.includes('"type":"removed"')) return true
  }
  return false
})().catch(() => false)
await new Promise((r) => setTimeout(r, 300))
fs.unlinkSync(doomed)
const sawRemoved = await removedPromise
c2.abort()
check('external delete emits removed', sawRemoved, removedText.replace(/\n/g, ' ').slice(0, 80))

// ---- error paths ---------------------------------------------------------
async function status(url, opts) {
  const res = await fetch(base + url, opts)
  let body = ''
  try { body = await res.text() } catch { /* no body */ }
  return { status: res.status, body }
}
const missingFile = await status('/api/file?path=' + enc(path.join(work, 'nope.md')))
check('missing file answers 404 with an error', missingFile.status === 404 && missingFile.body.includes('error'), `${missingFile.status} ${missingFile.body.slice(0, 40)}`)
const missingList = await status('/api/list?path=' + enc(path.join(work, 'nope-dir')))
check('missing directory answers 404', missingList.status === 404, String(missingList.status))
const missingRaw = await status('/api/raw?path=' + enc(path.join(work, 'nope.bin')))
check('raw on a missing file answers 404', missingRaw.status === 404, String(missingRaw.status))
const clashRename = await status('/api/rename', {
  method: 'POST',
  headers: { 'content-type': 'application/json' },
  body: JSON.stringify({ path: path.join(work, 'renamed.md'), to: 'regex.txt' }),
})
check('rename onto an existing name answers 409', clashRename.status === 409, `${clashRename.status} ${clashRename.body.slice(0, 40)}`)

// Recycle-bin delete (the default path in the UI) — the file must be gone either way.
const trashTarget = path.join(work, 'to-trash.txt')
fs.writeFileSync(trashTarget, 'trash me\n', 'utf8')
let trashOk = false
try {
  const r = await post('/api/delete', { path: trashTarget, permanent: false })
  trashOk = r.ok === true && !fs.existsSync(trashTarget)
} catch (err) {
  trashOk = false
}
check('non-permanent delete removes the file', trashOk)

const created = await post('/api/new-file', { type: 'txt' })
check('new-file returns a path', created.ok === true && !!created.path, created.path)

console.log(failures ? `\n${failures} failure(s)` : '\nall API checks passed')
process.exit(failures ? 1 : 0)
