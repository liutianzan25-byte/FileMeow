/* Regenerate the native UI's icon source sheet from the original web icon set.
   The SVGs in public/js/icons.js remain the single source of truth.  Run with:
     node_modules\electron\dist\electron.exe --no-sandbox scripts\make-native-icons.cjs
   Then run scripts/split-native-icons.py to crop/tint the white masks.  The
   native app tints those masks at paint time, so one asset works in both themes. */
const { app, BrowserWindow } = require('electron');
const fs = require('node:fs');
const path = require('node:path');
const { pathToFileURL } = require('node:url');

const ROOT = path.resolve(__dirname, '..');
const OUT = path.join(ROOT, 'artifacts', 'icon-sheet');
const SIZE = 96;
const COLS = 10;

app.commandLine.appendSwitch('force-device-scale-factor', '1');
app.whenReady().then(async () => {
  const mod = await import(pathToFileURL(path.join(ROOT, 'public', 'js', 'icons.js')).href);
  const names = Object.keys(mod.ICONS);
  const cells = names.map((name) =>
    '<div class="cell">' + mod.ICONS[name]
      .replace('<svg ', `<svg width="${SIZE}" height="${SIZE}" `)
      .replace(/currentColor/g, '#ffffff') + '</div>').join('');
  const rows = Math.ceil(names.length / COLS);
  const html = '<!doctype html><meta charset="utf-8"><style>'
    + `html,body{margin:0;background:#000;overflow:hidden} .grid{display:grid;grid-template-columns:repeat(${COLS},${SIZE}px);grid-auto-rows:${SIZE}px;width:${COLS * SIZE}px}`
    + `.cell{width:${SIZE}px;height:${SIZE}px;display:grid;place-items:center;overflow:hidden} svg{display:block}`
    + '</style><div class="grid">' + cells + '</div>';
  fs.mkdirSync(OUT, { recursive: true });
  const page = path.join(OUT, 'icon-sheet.html');
  fs.writeFileSync(page, html, 'utf8');
  fs.writeFileSync(path.join(OUT, 'icons-manifest.json'), JSON.stringify({ size: SIZE, cols: COLS, rows, names }, null, 2), 'utf8');
  const win = new BrowserWindow({
    show: false,
    width: COLS * SIZE,
    height: rows * SIZE,
    useContentSize: true,
    backgroundColor: '#000000',
    webPreferences: { backgroundThrottling: false, offscreen: true },
  });
  await win.loadFile(page);
  await new Promise((r) => setTimeout(r, 450));
  const img = await win.webContents.capturePage();
  fs.writeFileSync(path.join(OUT, 'icons-sheet.png'), img.toPNG());
  console.log(`Wrote ${names.length} icons in ${COLS}x${rows} sheet (${img.getSize().width}x${img.getSize().height}) to ${OUT}`);
  win.destroy();
  app.exit(0);
}).catch((err) => {
  console.error('ICON_GENERATION_FAILED', String((err && err.stack) || err), (() => { try { return JSON.stringify(err); } catch (_) { return ''; } })());
  app.exit(1);
});
