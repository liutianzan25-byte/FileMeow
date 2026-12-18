// Assembles the Node Office edit host next to the app's office runtime.
//   node native/office-host/package.mjs --out <office-module/office-host> [--node-exe <node.exe>]
//
// The two GenOffice host bundles are copied from node_modules and only their
// Electron/asset imports are rewritten to use this folder's facade.  No
// bundler is needed; the original GenOffice license files remain in NOTICE.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..', '..');
function arg(name, fallback) {
  const i = process.argv.indexOf(name);
  return i >= 0 && i + 1 < process.argv.length ? process.argv[i + 1] : fallback;
}
const out = path.resolve(arg('--out', path.join(root, 'native', 'office-host', 'dist')));
const nodeExe = path.resolve(arg('--node-exe', process.execPath));
const pkgDist = path.join(root, 'node_modules', '@bitclub.ai', 'opendesk-office', 'dist');
if (!fs.existsSync(path.join(pkgDist, 'main.js')) || !fs.existsSync(path.join(pkgDist, 'sheets-main.js'))) {
  throw new Error('未找到 @bitclub.ai/opendesk-office 的宿主 bundle，请先执行 npm install');
}
if (!fs.existsSync(nodeExe)) throw new Error('未找到 Node 运行时：' + nodeExe);

function copyFileIfChanged(from, to, transform) {
  let data = fs.readFileSync(from);
  if (transform) {
    const text = transform(data.toString('utf8'));
    data = Buffer.from(text, 'utf8');
  }
  fs.mkdirSync(path.dirname(to), { recursive: true });
  fs.writeFileSync(to, data);
}
function patchBundle(text) {
  return text.replace(/from\s+["']electron["']/g, 'from "../electron-shim.mjs"')
    .replace(/import hbWasmPath from ["']@opendesk-office\/harfbuzz-wasm\?asset["'];?/g, 'import hbWasmPath from "../harfbuzz-asset.mjs";');
}

fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(path.join(out, 'vendor'), { recursive: true });
for (const file of ['host.mjs', 'electron-shim.mjs', 'browser-runtime.js']) {
  copyFileIfChanged(path.join(here, file), path.join(out, file));
}
copyFileIfChanged(path.join(pkgDist, 'main.js'), path.join(out, 'vendor', 'main.mjs'), patchBundle);
copyFileIfChanged(path.join(pkgDist, 'sheets-main.js'), path.join(out, 'vendor', 'sheets-main.mjs'), patchBundle);
fs.copyFileSync(nodeExe, path.join(out, 'node.exe'));
fs.writeFileSync(path.join(out, 'harfbuzz-asset.mjs'), 'export default globalThis.__FILEMEOW_OFFICE_ASSET;\n', 'utf8');

// acorn is the only external npm import left in the slides host bundle.
const acornSrc = path.join(root, 'node_modules', 'acorn');
const acornDst = path.join(out, 'node_modules', 'acorn');
fs.mkdirSync(path.join(acornDst, 'dist'), { recursive: true });
copyFileIfChanged(path.join(acornSrc, 'package.json'), path.join(acornDst, 'package.json'));
copyFileIfChanged(path.join(acornSrc, 'dist', 'acorn.mjs'), path.join(acornDst, 'dist', 'acorn.mjs'));
if (fs.existsSync(path.join(acornSrc, 'LICENSE'))) copyFileIfChanged(path.join(acornSrc, 'LICENSE'), path.join(acornDst, 'LICENSE'));

// Wrap the compiled Electron preloads into document-start scripts for WebView2.
const template = fs.readFileSync(path.join(here, 'browser-runtime.js'), 'utf8');
for (const kind of ['slides', 'sheets']) {
  const preload = path.join(root, 'office', 'preload', kind + '.cjs');
  if (!fs.existsSync(preload)) throw new Error('缺少预加载桥文件：' + preload);
  const source = fs.readFileSync(preload, 'utf8');
  const bridge = template.replace('/*__FILEMEOW_PRELOAD__*/',
    '(function(require,module,exports){\n' + source + '\n})(fakeRequire,{exports:{}},{});');
  fs.writeFileSync(path.join(out, 'browser-' + kind + '.js'), bridge, 'utf8');
}

// Keep the licenses discoverable next to the bundled node runtime and facade.
for (const f of ['LICENSE', 'NOTICE', 'UPSTREAM.md', 'BRANDING.md']) {
  const p = path.join(root, 'node_modules', '@bitclub.ai', 'opendesk-office', f);
  if (fs.existsSync(p)) fs.copyFileSync(p, path.join(out, 'GenOffice-' + f));
}
if (fs.existsSync(path.join(root, 'node_modules', 'node', 'LICENSE'))) {
  fs.copyFileSync(path.join(root, 'node_modules', 'node', 'LICENSE'), path.join(out, 'Node-LICENSE.txt'));
}
const nodeLicense = arg('--node-license', path.join(here, 'Node-LICENSE.txt'));
if (fs.existsSync(nodeLicense)) fs.copyFileSync(nodeLicense, path.join(out, 'Node-LICENSE.txt'));

let bytes = 0;
for (const f of fs.readdirSync(out, { recursive: true })) {
  const p = path.join(out, f);
  if (fs.statSync(p).isFile()) bytes += fs.statSync(p).size;
}
console.log(`office-host packaged: ${out} (${(bytes / 1048576).toFixed(1)} MB, node=${nodeExe})`);
