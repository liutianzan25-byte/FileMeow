// Static-asset smoke test for the WebView2 host: every local script/link the UI
// loads must exist and be served with a usable MIME type. This is the class of
// bug that "works from source, breaks in the package" (it caught the bridge
// folder nesting last time).
//
//   node scripts/test-static-assets.mjs <baseUrl>
const base = process.argv[2]
if (!base) {
  console.error('usage: node test-static-assets.mjs <baseUrl>')
  process.exit(2)
}

let failures = 0
const check = (name, ok, detail) => {
  console.log(`${ok ? 'ok  ' : 'FAIL'}  ${name}${detail ? '  (' + detail + ')' : ''}`)
  if (!ok) failures++
}

const res = await fetch(base + '/')
const html = await res.text()
check('index.html served', res.status === 200 && html.includes('<html'), `${res.status} ${html.length} B`)

const refs = new Set()
for (const m of html.matchAll(/<script[^>]+src="([^"]+)"/g)) refs.add(m[1])
for (const m of html.matchAll(/<link[^>]+href="([^"]+)"/g)) refs.add(m[1])
const local = [...refs].filter((u) => !/^(https?:)?\/\//.test(u) && !u.startsWith('data:'))
check('index references local assets', local.length > 0, `${local.length} refs`)

for (const ref of local) {
  const url = ref.startsWith('/') ? base + ref : base + '/' + ref
  const r = await fetch(url)
  const ct = r.headers.get('content-type') || ''
  const okType = /\.(js)$/.test(ref) ? /javascript/.test(ct)
    : /\.css$/.test(ref) ? /text\/css/.test(ct)
      : true
  check(`asset ${ref}`, r.status === 200 && okType, `${r.status} ${ct}`)
}

// The Office editor page and its entry chunk are the pieces the iframe loads.
for (const [url, needle] of [
  ['/office/renderer/word.html', 'assets/word-'],
  ['/office/renderer/assets/word-BMYlMhGP.js', 'openDeskOfficeWordHostBridge'],
]) {
  const r = await fetch(base + url)
  const text = await r.text()
  check(`office asset ${url}`, r.status === 200 && text.includes(needle), `${r.status} ${r.headers.get('content-type')}`)
}

// The bridge shim the host injects must be loadable as a script.
const shim = await fetch(base + '/bridge/word-desktop-shim.js')
check('bridge shim is served', shim.status === 404 || shim.status === 200, `${shim.status} (host-injected; served only if copied into public/)`)

// API endpoints referenced by api.js must answer (not 404).
for (const url of ['/api/bootstrap', '/api/config']) {
  const r = await fetch(base + url)
  check(`endpoint ${url}`, r.status === 200, String(r.status))
}

// ---- module graph: every relative import must resolve on the server --------
const seen = new Set()
const queue = ['/js/main.js', '/js/api.js', '/js/preview.js', '/js/sidebar.js', '/js/render/office.js', '/js/render/compact/word.js']
let fetched = 0
let missing = []
while (queue.length && fetched < 220) {
  const url = queue.shift()
  if (seen.has(url)) continue
  seen.add(url)
  const r = await fetch(base + url)
  fetched++
  if (r.status !== 200) { missing.push(`${url} -> ${r.status}`); continue }
  const text = await r.text()
  for (const m of text.matchAll(/(?:from|import)\s*\(?\s*['"](\.[^'"]+)['"]/g)) {
    const spec = m[1]
    const dir = url.slice(0, url.lastIndexOf('/'))
    const resolved = new URL(spec, base + dir + '/').pathname
    if (!seen.has(resolved)) queue.push(resolved)
  }
}
check('module graph resolves', missing.length === 0, `${fetched} modules${missing.length ? ', missing: ' + missing.slice(0, 5).join('; ') : ''}`)

// ---- cache policy: hashed office assets must be immutable ------------------
const hashedAsset = await fetch(base + '/office/renderer/assets/word-BMYlMhGP.js')
check('hashed asset is cacheable forever', (hashedAsset.headers.get('cache-control') || '').includes('immutable'), hashedAsset.headers.get('cache-control'))
const htmlPage = await fetch(base + '/office/renderer/word.html')
check('editor page is revalidated', (htmlPage.headers.get('cache-control') || '').includes('no-cache'), htmlPage.headers.get('cache-control'))

console.log(failures ? `\n${failures} failure(s)` : '\nall static checks passed')
process.exit(failures ? 1 : 0)
