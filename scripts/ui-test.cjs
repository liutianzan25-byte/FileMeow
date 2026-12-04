/* Real-runtime UI test harness: launches the desktop app, drives genuine
   pointer/key events through the Chromium input pipeline, captures screenshots. */
const { app, BrowserWindow } = require('electron');
const path = require('node:path');
const fs = require('node:fs');
const { pathToFileURL } = require('node:url');

const ROOT = path.resolve(__dirname, '..');
const OUT = path.join(ROOT, 'artifacts');
fs.mkdirSync(OUT, { recursive: true });

const stepsFile = process.env.PEEK_STEPS || path.join(__dirname, 'ui-steps.json');
const steps = JSON.parse(fs.readFileSync(stepsFile, 'utf8'));
const logs = [];
let win = null;

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function keyEvent(type, key, modifiers) {
  win.webContents.sendInputEvent({ type, keyCode: key, modifiers });
}

function parseCombo(combo) {
  const parts = combo.split('+');
  const key = parts.pop();
  const modifiers = parts.map((p) => ({ ctrl: 'control', control: 'control', shift: 'shift', alt: 'alt', meta: 'meta' }[p.toLowerCase()] || p.toLowerCase()));
  return { key, modifiers };
}

async function press(combo) {
  const { key, modifiers } = parseCombo(combo);
  keyEvent('keyDown', key, modifiers);
  if (key.length === 1) keyEvent('char', key, modifiers);
  await sleep(30);
  keyEvent('keyUp', key, modifiers);
  await sleep(120);
}

async function typeText(text) {
  for (const ch of text) {
    win.webContents.sendInputEvent({ type: 'char', keyCode: ch });
    await sleep(12);
  }
  await sleep(150);
}

async function rectOf(selector, nth = 0) {
  return win.webContents.executeJavaScript(`(() => {
    const nodes = [...document.querySelectorAll(${JSON.stringify(selector)})];
    const n = nodes[${nth}];
    if (!n) return null;
    n.scrollIntoView({ block: 'center', inline: 'center' });
    const r = n.getBoundingClientRect();
    return { x: Math.round(r.x + r.width / 2), y: Math.round(r.y + r.height / 2), w: r.width, h: r.height, text: (n.textContent || '').slice(0, 60) };
  })()`);
}

async function clickAt(x, y, opts = {}) {
  win.webContents.sendInputEvent({ type: 'mouseMove', x, y });
  await sleep(40);
  win.webContents.sendInputEvent({ type: 'mouseDown', x, y, button: opts.button || 'left', clickCount: 1 });
  await sleep(40);
  win.webContents.sendInputEvent({ type: 'mouseUp', x, y, button: opts.button || 'left', clickCount: 1 });
  await sleep(opts.after || 220);
}

async function clickSelector(selector, nth = 0, opts = {}) {
  const r = await rectOf(selector, nth);
  if (!r) throw new Error(`selector not found: ${selector}[${nth}]`);
  if (r.w === 0 || r.h === 0) throw new Error(`element has no box: ${selector}[${nth}]`);
  await clickAt(r.x, r.y, opts);
  return r;
}

async function shot(name) {
  // capturePage can transiently fail (UnknownVizError) right after reloads or
  // while the compositor is still catching up — retry a few frames before giving up.
  let lastErr = null;
  for (let attempt = 0; attempt < 5; attempt++) {
    try {
      const img = await win.webContents.capturePage();
      const file = path.join(OUT, `${name}.png`);
      fs.writeFileSync(file, img.toPNG());
      return { file, size: img.getSize() };
    } catch (err) {
      lastErr = err;
      await sleep(220);
      try { win.webContents.invalidate(); } catch { /* window gone */ }
    }
  }
  throw lastErr;
}

async function injectErrorCapture() {
  try {
    await win.webContents.executeJavaScript(`(() => {
      window.__pageErrors = window.__pageErrors || [];
      if (!window.__errHooked) {
        window.__errHooked = true;
        window.addEventListener('error', (e) => window.__pageErrors.push({ kind: 'error', message: String(e.message), file: e.filename, line: e.lineno, col: e.colno }));
        window.addEventListener('unhandledrejection', (e) => window.__pageErrors.push({ kind: 'rejection', message: String((e.reason && (e.reason.stack || e.reason)) || '') }));
      }
      return true;
    })()`);
  } catch { /* page busy navigating */ }
}

async function waitReady(timeout = 30000) {
  const start = Date.now();
  while (Date.now() - start < timeout) {
    try {
      const ready = await win.webContents.executeJavaScript('!!window.__peekReady');
      if (ready) return true;
    } catch { /* navigation in progress */ }
    await sleep(140);
  }
  throw new Error(`app did not become ready within ${timeout}ms`);
}

async function run() {
  const mod = await import(pathToFileURL(path.join(ROOT, 'server', 'index.js')).href);
  const { url } = await mod.startServer({ port: Number(process.env.PEEK_PORT) || 4820 });

  win = new BrowserWindow({
    width: 1480, height: 920, show: true, backgroundColor: '#101317',
    webPreferences: {
      preload: path.join(ROOT, 'electron', 'preload.cjs'),
      contextIsolation: true, nodeIntegration: false, sandbox: false,
      // The harness window is often occluded by the terminal; without this Chromium
      // throttles rAF/timers and screenshots go stale.
      backgroundThrottling: false,
    },
  });
  win.show();
  win.focus();
  win.moveTop();
  win.webContents.on('console-message', (...args) => {
    // Electron >= 30 passes a single event object; older versions pass (event, level, message, line, source).
    const ev = args[0];
    let level; let message; let line; let source;
    if (ev && typeof ev === 'object' && 'message' in ev) {
      level = ev.level; message = ev.message; line = ev.lineNumber; source = ev.sourceId;
    } else {
      [, level, message, line, source] = args;
    }
    const bad = level === 'error' || level === 'warning' || Number(level) >= 2;
    if (bad) logs.push({ level, message, source, line });
  });
  win.webContents.on('render-process-gone', (_e, d) => logs.push({ fatal: 'render-process-gone', d }));
  await win.loadURL(url);
  await waitReady();
  await injectErrorCapture();

  const results = [];
  for (const step of steps) {
    const entry = { name: step.name };
    try {
      if (step.wait) await sleep(step.wait);
      if (step.click) {
        const r = await clickSelector(step.click, step.nth || 0, { button: step.button, after: step.after });
        entry.clicked = r.text;
      }
      if (step.clickAt) await clickAt(step.clickAt[0], step.clickAt[1], { button: step.button });
      if (step.press) for (const c of [].concat(step.press)) await press(c);
      if (step.type) await typeText(step.type);
      if (step.nodeWrite) {
        // Simulate an external program touching files (used by the SSE sync test).
        for (const w of [].concat(step.nodeWrite)) {
          fs.mkdirSync(path.dirname(w.path), { recursive: true });
          fs.writeFileSync(w.path, w.content ?? '', w.encoding || 'utf8');
        }
      }
      if (step.nodeDelete) { try { fs.unlinkSync(step.nodeDelete); } catch { /* missing */ } }
      if (step.settle) await sleep(step.settle);
      if (step.js) entry.value = await win.webContents.executeJavaScript(`(async () => { ${step.js} })()`);
      if (step.nodeRead) { try { entry.nodeRead = fs.readFileSync(step.nodeRead, 'utf8'); } catch (err) { entry.nodeRead = `<error: ${err.message}>`; } }
      if (step.waitAfter) await sleep(step.waitAfter);
      if (step.reload) { await waitReady(); await injectErrorCapture(); }
      if (step.shot !== false) entry.shot = (await shot(step.name)).file;
      entry.ok = true;
    } catch (err) {
      entry.ok = false;
      entry.error = err.message;
      try { entry.shot = (await shot(`${step.name}-FAIL`)).file; } catch { /* no surface */ }
    }
    results.push(entry);
    console.log(JSON.stringify(entry));
  }

  let pageErrors = [];
  try { pageErrors = await win.webContents.executeJavaScript('window.__pageErrors || []'); } catch { pageErrors = ['<unavailable>']; }
  fs.writeFileSync(path.join(OUT, 'results.json'), JSON.stringify({ results, logs, pageErrors }, null, 2));
  console.log('PAGE_ERRORS ' + JSON.stringify(pageErrors.slice(0, 20)));
  console.log('CONSOLE_ISSUES ' + JSON.stringify(logs.slice(0, 40)));
  await sleep(300);
  // A dirty editor installs a beforeunload guard that can veto a normal quit,
  // so tear the window down explicitly and exit the process.
  try { win.destroy(); } catch { /* already gone */ }
  app.exit(0);
}

app.whenReady().then(run).catch((err) => { console.error('HARNESS_ERROR', err); app.exit(1); });
app.on('window-all-closed', () => app.quit());