// Node loader hook for the sidecar.
//   - `electron`   -> our API implementation
//   - `*?asset`    -> a module exporting the real file path (Vite's asset plugin
//                     only ever ships one: @opendesk-office/harfbuzz-wasm)
import path from 'node:path'
import { pathToFileURL } from 'node:url'

export async function resolve(specifier, context, next) {
  if (specifier === 'electron') {
    return { url: new URL('./electron-api.mjs', import.meta.url).href, shortCircuit: true }
  }
  if (specifier.endsWith('?asset')) {
    const appRoot = process.env.SIDECAR_APP_ROOT || process.cwd()
    const file = path.join(appRoot, 'office', 'assets', 'harfbuzz.wasm')
    const url = 'data:text/javascript,' + encodeURIComponent('export default ' + JSON.stringify(file))
    return { url, shortCircuit: true }
  }
  return next(specifier, context)
}

export async function load(url, context, next) {
  return next(url, context)
}
