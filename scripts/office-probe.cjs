/* One-off office webview probe: opens a file in FileMeow, waits for the embedded
   GenOffice webview, then runs a JS probe inside the guest and captures shots. */
const { app, BrowserWindow, webContents, ipcMain, desktopCapturer } = require('electron');
const path = require('node:path');
const fs = require('node:fs');
const { pathToFileURL } = require('node:url');

const ROOT = path.resolve(__dirname, '..');
const OUT = path.join(ROOT, 'artifacts');
fs.mkdirSync(OUT, { recursive: true });
// Must be required before app ready: it registers the office media schemes.
const officeHosts = require('../electron/office-hosts.cjs');
try { app.setPath('userData', path.join(OUT, 'probe-userdata')); } catch { /* default path */ }
try { app.setPath('sessionData', path.join(OUT, 'probe-userdata')); } catch { /* default path */ }
const probeTemp = path.join(OUT, 'probe-temp');
fs.mkdirSync(probeTemp, { recursive: true });
process.env.TEMP = probeTemp;
process.env.TMP = probeTemp;

const file = process.env.PEEK_PROBE_FILE || path.join(ROOT, 'samples', '欢迎使用.md');
const kind = process.env.PEEK_PROBE_KIND || 'sheets';
let guestJs = process.env.PEEK_PROBE_JS || '';
if (process.env.PEEK_PROBE_JS_FILE) {
  try { guestJs = fs.readFileSync(process.env.PEEK_PROBE_JS_FILE, 'utf8'); } catch (err) { console.log('JS_FILE_FAIL', err.message); }
}
const mainJs = process.env.PEEK_PROBE_MAIN_JS || '';
const inputText = process.env.PEEK_PROBE_INPUT || '';
const clickPoints = (process.env.PEEK_PROBE_CLICK || '')
  .split(';')
  .map((entry) => entry.trim())
  .filter(Boolean)
  .map((entry) => {
    const [x, y] = entry.split(',').map((value) => Number(value.trim()));
    return { x, y };
  })
  .filter((point) => Number.isFinite(point.x) && Number.isFinite(point.y));
const doubleClickPoints = (process.env.PEEK_PROBE_DBLCLICK_AT || '')
  .split(';')
  .map((entry) => entry.trim())
  .filter(Boolean)
  .map((entry) => {
    const [x, y] = entry.split(',').map((value) => Number(value.trim()));
    return { x, y };
  })
  .filter((point) => Number.isFinite(point.x) && Number.isFinite(point.y));
const doSave = process.env.PEEK_PROBE_SAVE === '1';
const dblclick = process.env.PEEK_PROBE_DBLCLICK === '1';
const saveAfter = process.env.PEEK_PROBE_SAVE_AFTER === '1';
const theme = process.env.PEEK_PROBE_THEME || 'dark';
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function withTimeout(promise, ms, label) {
  return Promise.race([
    promise,
    new Promise((_resolve, reject) => setTimeout(() => reject(new Error('timeout: ' + label)), ms)),
  ]);
}

async function screenShot(name) {
  const sources = await withTimeout(desktopCapturer.getSources({ types: ['screen'], thumbnailSize: { width: 1600, height: 1000 } }), 4000, 'desktopCapturer');
  const src = sources[0];
  if (!src) throw new Error('no screen source');
  const p = path.join(OUT, name + '-screen.png');
  fs.writeFileSync(p, src.thumbnail.toPNG());
  return p;
}

async function shot(wc, name) {
  try {
    const img = await withTimeout(wc.capturePage(), 3500, 'capturePage');
    const p = path.join(OUT, name + '.png');
    fs.writeFileSync(p, img.toPNG());
    console.log('SHOT', p, img.getSize());
    return p;
  } catch (err) {
    console.log('SHOT_FAIL', name, err.message);
    try {
      const p = await screenShot(name);
      console.log('SHOT_SCREEN', p);
      return p;
    } catch (err2) {
      console.log('SHOT_SCREEN_FAIL', name, err2.message);
      return null;
    }
  }
}

async function main() {
  const mod = await import(pathToFileURL(path.join(ROOT, 'server', 'index.js')).href);
  const { url } = await mod.startServer({ port: 4833 });
  const win = new BrowserWindow({
    width: 1480, height: 920, show: true, backgroundColor: '#101317',
    webPreferences: {
      preload: path.join(ROOT, 'electron', 'preload.cjs'),
      contextIsolation: true, nodeIntegration: false, sandbox: false,
      webviewTag: true, backgroundThrottling: false,
      additionalArguments: ['--peek-office-root=' + ROOT],
    },
  });
  win.show(); win.focus(); win.moveTop();
  try { win.setAlwaysOnTop(true, 'screen-saver'); } catch { /* ignore */ }
  try { await officeHosts.setupOfficeHosts(win); } catch (err) { console.error('OFFICE_HOSTS_FAIL', err); }
  const logs = [];
  win.webContents.on('console-message', (...args) => {
    const ev = args[0];
    const msg = (ev && typeof ev === 'object' && 'message' in ev) ? ev.message : args[2];
    if (msg) logs.push(String(msg).slice(0, 300));
  });
  const guests = [];
  app.on('web-contents-created', (_e, wc) => {
    if (wc.getType() === 'webview') {
      guests.push(wc);
      console.log('GUEST_CREATED', wc.getURL());
      wc.on('render-process-gone', (_ev, details) => console.log('GUEST_GONE', JSON.stringify(details)));
      wc.on('did-fail-load', (_ev, code, desc, url) => console.log('GUEST_FAIL_LOAD', code, desc, url));
      wc.on('console-message', (...args) => {
        const ev = args[0];
        const level = (ev && typeof ev === 'object' && 'level' in ev) ? ev.level : args[1];
        const msg = (ev && typeof ev === 'object' && 'message' in ev) ? ev.message : args[2];
        if (String(level) === 'error' || String(level) === 'warning' || Number(level) >= 2) console.log('GUEST_CONSOLE', level, String(msg).slice(0, 300));
      });
      wc.on('destroyed', () => console.log('GUEST_DESTROYED'));
    }
  });
  // Mirror the theme bridge from electron/main.cjs so the probe exercises the
  // same app:theme-changed path the real shell uses.
  ipcMain.on('peek:set-office-theme', (_e, t) => {
    globalThis.__peekOfficeTheme = t;
    for (const g of guests) { try { g.send('app:theme-changed', t); } catch { /* gone */ } }
  });
  await win.loadURL(url);
  for (let i = 0; i < 100; i++) {
    try { if (await win.webContents.executeJavaScript('!!window.__peekReady')) break; } catch { /* loading */ }
    await sleep(120);
  }
  await sleep(600);
  const p = file.replace(/\\/g, '/');
  await win.webContents.executeJavaScript(`window.__peekOpen(${JSON.stringify(p)}); true`);
  let guest = null;
  for (let i = 0; i < 120; i++) {
    guest = guests.find((g) => !g.isDestroyed() && g.getURL().includes('/office/renderer/' + kind + '.html'));
    if (guest) break;
    await sleep(200);
  }
  if (!guest) throw new Error('office guest not found; guests=' + JSON.stringify(guests.map((g) => (g.isDestroyed() ? '<destroyed>' : g.getURL()))));
  console.log('GUEST_URL', guest.getURL());
  for (let i = 0; i < 150; i++) {
    try {
      const ready = await guest.executeJavaScript(`document.readyState === 'complete' && !!document.querySelector('#root') && (document.querySelector('#root').childElementCount > 0 || document.querySelector('.app-shell, .excel-header, .ribbon-tabs'))`);
      if (ready) break;
    } catch { /* navigating */ }
    await sleep(200);
  }
  // Wait for the document/workbook itself to finish opening, not just the shell.
  for (let i = 0; i < 120; i++) {
    try {
      const loading = await guest.executeJavaScript(`Boolean(document.querySelector('.workbook-opening-screen, .doc-loading, .opening-screen'))`);
      if (!loading) break;
    } catch { /* destroyed or navigating */ }
    await sleep(300);
  }
  await sleep(2500);
  if (inputText || dblclick) {
    try {
      const point = await withTimeout(guest.executeJavaScript(`(() => {
        const candidates = [];
        for (const el of document.querySelectorAll('[contenteditable="true"], .doc-page, .page, .page-canvas, canvas, .univer-canvas')) {
          const r = el.getBoundingClientRect();
          if (r.width < 20 || r.height < 20 || r.x < 0 || r.y < 0) continue;
          candidates.push({ x: Math.round(r.x + r.width / 2), y: Math.round(r.y + r.height * 0.42), area: r.width * r.height });
        }
        candidates.sort((a, b) => b.area - a.area);
        return candidates[0] ? { x: candidates[0].x, y: candidates[0].y } : null;
      })()`), 5000, 'input-point');
      const target = kind === 'sheets' ? { x: 320, y: 320 } : (point || { x: 260, y: 260 });
      {
        guest.focus();
        guest.sendInputEvent({ type: 'mouseMove', x: target.x, y: target.y });
        guest.sendInputEvent({ type: 'mouseDown', x: target.x, y: target.y, button: 'left', clickCount: dblclick ? 2 : 1 });
        await sleep(80);
        guest.sendInputEvent({ type: 'mouseUp', x: target.x, y: target.y, button: 'left', clickCount: dblclick ? 2 : 1 });
        await sleep(400);
        for (const ch of inputText) { guest.sendInputEvent({ type: 'char', keyCode: ch }); await sleep(25); }
        if (kind === 'sheets' && inputText) {
          guest.sendInputEvent({ type: 'keyDown', keyCode: 'Enter' });
          guest.sendInputEvent({ type: 'char', keyCode: '\r' });
          guest.sendInputEvent({ type: 'keyUp', keyCode: 'Enter' });
        }
        await sleep(1200);
        console.log('INPUT_DONE', JSON.stringify(target));
      }
    } catch (err) { console.log('INPUT_FAIL', err.message); }
  }
  for (const point of doubleClickPoints) {
    try {
      guest.focus();
      guest.sendInputEvent({ type: 'mouseMove', x: point.x, y: point.y });
      await sleep(60);
      guest.sendInputEvent({ type: 'mouseDown', x: point.x, y: point.y, button: 'left', clickCount: 1 });
      await sleep(40);
      guest.sendInputEvent({ type: 'mouseUp', x: point.x, y: point.y, button: 'left', clickCount: 1 });
      await sleep(70);
      guest.sendInputEvent({ type: 'mouseDown', x: point.x, y: point.y, button: 'left', clickCount: 2 });
      await sleep(40);
      guest.sendInputEvent({ type: 'mouseUp', x: point.x, y: point.y, button: 'left', clickCount: 2 });
      await sleep(700);
      console.log('DBLCLICK_DONE', JSON.stringify(point));
    } catch (err) {
      console.log('DBLCLICK_FAIL', point, err.message);
    }
  }
  for (const point of clickPoints) {
    try {
      guest.focus();
      guest.sendInputEvent({ type: 'mouseMove', x: point.x, y: point.y });
      await sleep(60);
      guest.sendInputEvent({ type: 'mouseDown', x: point.x, y: point.y, button: 'left', clickCount: 1 });
      await sleep(60);
      guest.sendInputEvent({ type: 'mouseUp', x: point.x, y: point.y, button: 'left', clickCount: 1 });
      await sleep(700);
      console.log('CLICK_DONE', JSON.stringify(point));
    } catch (err) {
      console.log('CLICK_FAIL', point, err.message);
    }
  }
  if (doSave) {
    try {
      const saved = await withTimeout(guest.executeJavaScript('window.__fpSave ? window.__fpSave() : false'), 8000, 'save');
      await sleep(2500);
      const st = fs.statSync(file);
      console.log('SAVE_RESULT', JSON.stringify({ saved, mtime: st.mtimeMs, size: st.size }));
    } catch (err) { console.log('SAVE_FAIL', err.message); }
  }
  await shot(win.webContents, `probe-${kind}-window`);
  await shot(guest, `probe-${kind}-guest`);
  const base = await guest.executeJavaScript(`(() => {
    const de = document.documentElement;
    const sample = (sel, n=12) => [...document.querySelectorAll(sel)].slice(0, n).map(e => ({ tag: e.tagName, cls: (e.className && String(e.className).slice(0,80)) || '', aria: e.getAttribute('aria-label') || '', text: (e.textContent||'').replace(/\\s+/g,' ').trim().slice(0,40), w: Math.round(e.getBoundingClientRect().width), h: Math.round(e.getBoundingClientRect().height) }));
    return {
      theme: de.dataset.theme || null, docTheme: de.dataset.docTheme || null,
      lang: de.lang, title: document.title,
      bodyBg: getComputedStyle(document.body).backgroundColor,
      rootChildren: [...document.getElementById('root')?.children || []].map(e => e.tagName + '.' + String(e.className).slice(0,80)),
      heads: sample('header, [class*="header"], [class*="ribbon"], [class*="menu-bar"], [class*="toolbar"], [class*="status"]', 30),
      buttons: sample('button, [role="button"]', 60),
      cssVars: ['--bg-color','--color-bg','--univer-color-bg','--genoffice-bg','--color-text','--text-color'].map(k => [k, getComputedStyle(de).getPropertyValue(k)]),
    };
  })()`);
  console.log('BASE', JSON.stringify(base, null, 2));
  fs.writeFileSync(path.join(OUT, `probe-${kind}-base.json`), JSON.stringify(base, null, 2));
  const inventory = await withTimeout(guest.executeJavaScript(`(() => {
    const rect = (e) => { const r = e.getBoundingClientRect(); return [Math.round(r.x), Math.round(r.y), Math.round(r.width), Math.round(r.height)]; };
    const visible = (e) => { const r = e.getBoundingClientRect(); return r.width > 0 && r.height > 0; };
    const btns = [...document.querySelectorAll('button, [role="button"]')].filter(visible).map(e => ({
      aria: e.getAttribute('aria-label') || '', title: e.getAttribute('title') || '',
      text: (e.textContent||'').replace(/\\s+/g,' ').trim().slice(0,30),
      cls: String(e.className || '').slice(0,70), rect: rect(e), id: e.id || ''
    }));
    const combos = [...document.querySelectorAll('select, input, [role="combobox"], [class*="combo"], [class*="dropdown"]')].filter(visible).slice(0,40).map(e => ({
      tag: e.tagName, cls: String(e.className||'').slice(0,70), aria: e.getAttribute('aria-label')||'',
      value: e.value ?? null, text: (e.textContent||'').replace(/\\s+/g,' ').trim().slice(0,30), rect: rect(e)
    }));
    return { viewport: [innerWidth, innerHeight], header: rect(document.querySelector('.excel-header') || document.body), btns, combos };
  })()`), 8000, 'inventory');
  fs.writeFileSync(path.join(OUT, `probe-${kind}-inventory.json`), JSON.stringify(inventory, null, 2));
  console.log('INVENTORY_COUNTS', { buttons: inventory.btns.length, combos: inventory.combos.length, header: inventory.header });
  if (guestJs) {
    try {
      const value = await withTimeout(guest.executeJavaScript('(async () => { ' + guestJs + ' })()'), 20000, 'guest-js');
      console.log('GUEST_JS', JSON.stringify(value, null, 2));
    } catch (err) {
      console.log('GUEST_JS_FAIL', err.message);
    }
    if (process.env.PEEK_PROBE_SHOT_AFTER === '1') {
      await sleep(Number(process.env.PEEK_PROBE_WAIT_AFTER || 700));
      await shot(guest, `probe-${kind}-after`);
    }
  }
  if (saveAfter) {
    try {
      await withTimeout(guest.executeJavaScript('window.__fpSave ? window.__fpSave() : false'), 5000, 'save-after');
    } catch (err) {
      console.log('SAVE_AFTER_BRIDGE', err.message);
    }
    await sleep(6000);
    try {
      const st = fs.statSync(file);
      console.log('SAVE_AFTER_RESULT', JSON.stringify({ mtime: st.mtimeMs, size: st.size }));
    } catch (err) {
      console.log('SAVE_AFTER_STAT_FAIL', err.message);
    }
  }
  if (mainJs) {
    try {
      const value = await withTimeout(win.webContents.executeJavaScript('(async () => { ' + mainJs + ' })()'), 15000, 'main-js');
      console.log('MAIN_JS', JSON.stringify(value, null, 2));
      await sleep(1500);
      await shot(guest, `probe-${kind}-mainjs`);
    } catch (err) {
      console.log('MAIN_JS_FAIL', err.message);
    }
  }
  if (theme) {
    try {
      await withTimeout(win.webContents.executeJavaScript(`window.peekDesktop.setOfficeTheme(${JSON.stringify(theme)}); true`), 4000, 'set-theme');
      await sleep(1800);
      await shot(guest, `probe-${kind}-guest-${theme}`);
      const after = await withTimeout(guest.executeJavaScript(`(() => {
        const de = document.documentElement;
        return { theme: de.dataset.theme || null, bodyBg: getComputedStyle(document.body).backgroundColor,
          rootBg: getComputedStyle(document.getElementById('root')).backgroundColor,
          pageBg: getComputedStyle(document.body).background };
      })()`), 5000, 'theme-after');
      console.log('THEME_AFTER', JSON.stringify(after));
      await withTimeout(guest.executeJavaScript(`document.documentElement.dataset.theme='light'; true`), 4000, 'set-light');
      await sleep(700);
      await shot(guest, `probe-${kind}-guest-light`);
    } catch (err) {
      console.log('THEME_STAGE_FAIL', err.message);
    }
  }
  fs.writeFileSync(path.join(OUT, `probe-${kind}-logs.json`), JSON.stringify(logs, null, 2));
  await sleep(200);
  try { win.destroy(); } catch { /* gone */ }
  app.exit(0);
}

app.whenReady().then(main).catch((err) => { console.error('PROBE_ERROR', err); app.exit(1); });
app.on('window-all-closed', () => app.quit());
