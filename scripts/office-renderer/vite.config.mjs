// Builds one FileMeow office renderer from the vendored GenOffice sources.
// Run `node scripts/office-renderer/prepare.mjs <word|slides>` first, then:
//
//   $env:OFFICE_RENDERER_KIND='word'   # or slides
//   node node_modules/vite/bin/vite.js build --config scripts/office-renderer/vite.config.mjs
//
// Output goes to artifacts/office-renderer/<kind>/ — copy into office/renderer/
// only after comparing with the shipped runtime.
import { defineConfig } from 'vite'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import {
  createOpenDeskOfficeWordRendererViteConfig,
  createOpenDeskOfficeWordViteAliases,
  createOpenDeskOfficeSlidesRendererViteConfig,
  createOpenDeskOfficeSlidesViteAliases,
} from '@bitclub.ai/opendesk-office/vite'

const here = path.dirname(fileURLToPath(import.meta.url))
const root = path.resolve(here, '..', '..')
const PKG = path.join(root, 'node_modules', '@bitclub.ai', 'opendesk-office')

const KINDS = {
  word: {
    app: 'docs',
    config: createOpenDeskOfficeWordRendererViteConfig,
    aliases: createOpenDeskOfficeWordViteAliases,
  },
  slides: {
    app: 'slides',
    config: createOpenDeskOfficeSlidesRendererViteConfig,
    aliases: createOpenDeskOfficeSlidesViteAliases,
  },
}

const kind = process.env.OFFICE_RENDERER_KIND || 'word'
const impl = KINDS[kind]
if (!impl) throw new Error(`unknown OFFICE_RENDERER_KIND=${kind}`)

const rendererDir = path.join(PKG, 'dist', 'vendor', 'apps', impl.app, 'src', 'renderer')
const base = impl.config()

export default defineConfig({
  ...base,
  root: rendererDir,
  base: './',
  publicDir: false,
  resolve: {
    ...base.resolve,
    alias: { ...impl.aliases() },
  },
  build: {
    outDir: path.join(root, 'artifacts', 'office-renderer', kind),
    emptyOutDir: true,
    target: 'chrome120',
    assetsInlineLimit: 0,
    cssCodeSplit: true,
    rollupOptions: { input: path.join(rendererDir, `${kind}.html`) },
  },
})
