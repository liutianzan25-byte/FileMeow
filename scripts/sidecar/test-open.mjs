// Verifies the PPT engine sidecar without any GUI:
//   node scripts/sidecar/test-open.mjs <appRoot> [pptx] [port]
//
// Starts the sidecar, opens a real .pptx through slides:prepare-open-path +
// slides:consume-pending-open, and reports the built deck.
import { spawn } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

const appRoot = path.resolve(process.argv[2] || process.cwd())
const pptx = path.resolve(process.argv[3] || path.join(appRoot, 'samples', 'test-report.pptx'))
const port = Number(process.argv[4] || 4899)
if (!fs.existsSync(pptx)) {
  console.error('pptx not found:', pptx)
  process.exit(2)
}
fs.mkdirSync(path.join(appRoot, 'artifacts'), { recursive: true })

let failures = 0
const check = (name, ok, detail) => {
  console.log(`${ok ? 'ok  ' : 'FAIL'}  ${name}${detail ? '  (' + detail + ')' : ''}`)
  if (!ok) failures++
}

const outFd = fs.openSync(path.join(appRoot, 'artifacts', 'sidecar-test.out'), 'w')
const errFd = fs.openSync(path.join(appRoot, 'artifacts', 'sidecar-test.err'), 'w')
const child = spawn(process.execPath, [
  '--experimental-loader', pathToFileURL(path.join(appRoot, 'scripts', 'sidecar', 'hook.mjs')).href,
  path.join(appRoot, 'scripts', 'sidecar', 'host.mjs'),
  'slides', String(port), appRoot,
], {
  cwd: appRoot,
  // Piped stdio is blocked in this sandbox; write the child's logs to files.
  stdio: ['ignore', outFd, errFd],
  env: { ...process.env, SIDECAR_APP_ROOT: appRoot },
})

const wait = (ms) => new Promise((r) => setTimeout(r, ms))
async function rpc(channel, args) {
  const res = await fetch(`http://127.0.0.1:${port}/rpc`, {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ channel, args }),
  })
  return res.json()
}

try {
  let health = null
  for (let i = 0; i < 40 && !health; i++) {
    await wait(250)
    try { health = await (await fetch(`http://127.0.0.1:${port}/health`)).json() } catch { /* starting */ }
  }
  check('sidecar starts', !!health && health.ok === true, health ? `${health.channels} channels` : 'no health')
  if (!health) throw new Error('sidecar did not start')

  const prepared = await rpc('slides:prepare-open-path', [pptx, 1200])
  check('prepare-open-path accepts the file', prepared.ok === true && prepared.result === true, JSON.stringify(prepared))

  let deck = null
  for (let i = 0; i < 40 && !deck; i++) {
    await wait(250)
    const consumed = await rpc('slides:consume-pending-open', [1200])
    if (consumed.ok && consumed.result) deck = consumed.result
  }
  check('consume-pending-open returns a deck', !!deck, deck ? `${deck.slides?.length} slides` : 'null')
  if (deck) {
    check('deck has slide geometry', deck.slides.every((s) => typeof s.widthPx === 'number' && typeof s.heightPx === 'number'))
    const texts = JSON.stringify(deck).match(/"text":"[^"]+"/g) || []
    check('deck carries text runs', texts.length > 0, `${texts.length} runs`)
  }

  const save = await rpc('slides:save', [])
  check('slides:save answers', save.ok === true && !!save.result, JSON.stringify(save).slice(0, 80))
} finally {
  child.kill()
}

console.log(failures ? `\n${failures} failure(s)` : '\nsidecar PPT checks passed')
process.exit(failures ? 1 : 0)
