// Stages the Vite input for one office renderer from the shipped HTML.
//
//   node scripts/office-renderer/prepare.mjs word|slides
//
// The build must run inside the package's renderer source directory: main.tsx
// and its relative imports only resolve from there (importing the published
// entry from outside produces an empty chunk — Rollup drops the side-effect
// import). Output goes to artifacts/office-renderer/<kind>/.
import fs from 'node:fs/promises'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url))
const root = path.resolve(here, '..', '..')
const PKG = path.join(root, 'node_modules', '@bitclub.ai', 'opendesk-office')

const APPS = {
  word: 'docs',
  slides: 'slides',
}

const kind = (process.argv[2] || 'word').toLowerCase()
if (!APPS[kind]) {
  console.error(`unknown renderer "${kind}" (expected ${Object.keys(APPS).join(' | ')})`)
  process.exit(1)
}
const rendererDir = path.join(PKG, 'dist', 'vendor', 'apps', APPS[kind], 'src', 'renderer')

const COMMON = `import {
  waitForOpenDeskOfficeDocumentReady,
  waitForOpenDeskOfficeEditorVisible,
} from '@bitclub.ai/opendesk-office/host-events'
`

const WRAPPERS = {
  word: `${COMMON}
type Bridge = {
  prepareDocxPath(path: string): Promise<boolean>
  notifyEditorVisible(): void
  notifyDocumentReady(): void
}

const bridge = (window as unknown as { openDeskOfficeWordHostBridge?: Bridge }).openDeskOfficeWordHostBridge
const filePath = new URLSearchParams(window.location.search).get('file')

if (filePath && bridge) {
  try {
    await bridge.prepareDocxPath(filePath)
  } catch {
    /* the host reports its own errors */
  }
}
await import('./main.tsx')
await waitForOpenDeskOfficeEditorVisible()
bridge?.notifyEditorVisible()
await waitForOpenDeskOfficeDocumentReady()
bridge?.notifyDocumentReady()
`,
  slides: `${COMMON}
import { configureEmbeddedEditor } from '#opendesk-office/embed-config'

type Bridge = {
  preparePptxPath(path: string, fitWidthPx: number): Promise<boolean>
  notifyEditorVisible(): void
  notifyDocumentReady(): void
}

configureEmbeddedEditor(undefined)
const api = (window as unknown as { slidesApi?: Bridge }).slidesApi
const bridge = (window as unknown as { openDeskOfficeHostBridge?: Bridge }).openDeskOfficeHostBridge
const filePath = new URLSearchParams(window.location.search).get('file')

if (filePath && api) {
  try {
    await api.preparePptxPath(filePath, 1280)
  } catch {
    /* the editor falls back to a blank deck */
  }
}
await import('./main.tsx')
await waitForOpenDeskOfficeEditorVisible()
bridge?.notifyEditorVisible()
await waitForOpenDeskOfficeDocumentReady()
bridge?.notifyDocumentReady()
`,
}

// Start from the HTML FileMeow actually ships (chrome CSS + theme script), but
// point the module script at the wrapper instead of the hashed bundle.
const shipped = path.join(root, 'office', 'renderer', `${kind}.html`)
const html = (await fs.readFile(shipped, 'utf8'))
  .replace(
    new RegExp(`<script type="module"[^>]*src="\\./assets/${kind}-[^"]+"[^>]*></script>`),
    `<script type="module" src="./${kind}.entry.ts"></script>`,
  )
  .replace(/\s*<link rel="modulepreload"[^>]*>/g, '')

if (!html.includes(`${kind}.entry.ts`)) {
  console.error(`[office-renderer] could not find the ${kind} bundle reference in office/renderer/${kind}.html`)
  process.exit(1)
}

await fs.writeFile(path.join(rendererDir, `${kind}.html`), html, 'utf8')
await fs.writeFile(path.join(rendererDir, `${kind}.entry.ts`), WRAPPERS[kind], 'utf8')
console.log(`[office-renderer] staged ${kind}.html + ${kind}.entry.ts inside ${APPS[kind]} renderer`)
