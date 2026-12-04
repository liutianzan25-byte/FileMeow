import http from 'node:http';
import fs from 'node:fs';
import fsp from 'node:fs/promises';
import path from 'node:path';
import os from 'node:os';
import { execFile } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import iconv from 'iconv-lite';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const PUBLIC_DIR = path.join(__dirname, '..', 'public');
const CONFIG_DIR = path.join(os.homedir(), '.qoder-file-meow');
const CONFIG_FILE = path.join(CONFIG_DIR, 'config.json');
// Keep favorites / recents / settings across the FileMeow → FileMeow rename.
const LEGACY_CONFIG_DIR = path.join(os.homedir(), '.qoder-file-meow');
try {
  if (!fs.existsSync(CONFIG_DIR) && fs.existsSync(LEGACY_CONFIG_DIR)) {
    fs.cpSync(LEGACY_CONFIG_DIR, CONFIG_DIR, { recursive: true });
  }
} catch { /* first run, read-only home, or already migrated */ }

const MAX_TEXT_BYTES = 12 * 1024 * 1024;
const MAX_RAW_BYTES = 512 * 1024 * 1024;

const BINARY_EXT = new Set([
  'png', 'jpg', 'jpeg', 'gif', 'webp', 'bmp', 'ico', 'avif', 'tiff', 'tif', 'heic', 'psd', 'icns',
  'pdf', 'doc', 'docx', 'xls', 'xlsx', 'xlsm', 'ppt', 'pptx', 'odt', 'ods', 'odp', 'rtf',
  'zip', 'rar', '7z', 'gz', 'tar', 'bz2', 'xz', 'jar', 'war', 'apk', 'ipa', 'dmg', 'iso',
  'mp3', 'wav', 'ogg', 'flac', 'm4a', 'aac', 'wma', 'opus',
  'mp4', 'mkv', 'mov', 'avi', 'webm', 'wmv', 'flv', 'm4v', 'mpg', 'mpeg',
  'ttf', 'otf', 'woff', 'woff2', 'eot',
  'exe', 'dll', 'so', 'dylib', 'bin', 'dat', 'db', 'sqlite', 'sqlite3', 'pyc', 'class', 'o', 'obj',
  'wasm', 'blend', 'sketch', 'fig', 'ai', 'eps',
]);

const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.mjs': 'text/javascript; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.map': 'application/json; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.gif': 'image/gif',
  '.webp': 'image/webp',
  '.avif': 'image/avif',
  '.bmp': 'image/bmp',
  '.ico': 'image/x-icon',
  '.woff': 'font/woff',
  '.woff2': 'font/woff2',
  '.ttf': 'font/ttf',
  '.otf': 'font/otf',
  '.pdf': 'application/pdf',
  '.mp4': 'video/mp4',
  '.webm': 'video/webm',
  '.mov': 'video/quicktime',
  '.m4v': 'video/x-m4v',
  '.mp3': 'audio/mpeg',
  '.wav': 'audio/wav',
  '.ogg': 'audio/ogg',
  '.flac': 'audio/flac',
  '.m4a': 'audio/mp4',
  '.aac': 'audio/aac',
  '.opus': 'audio/opus',
  '.wasm': 'application/wasm',
  '.txt': 'text/plain; charset=utf-8',
  '.md': 'text/plain; charset=utf-8',
};

const IGNORED_DIRS = new Set([
  'node_modules', '.git', '.svn', '.hg', 'dist', 'build', 'out', '.next', '.nuxt', '.cache',
  '__pycache__', '.venv', 'venv', '.idea', '.vscode', '.gradle', 'target', 'vendor',
  '$recycle.bin', 'system volume information', 'appdata', '.qoder', '.qoder-cn',
]);

/* ------------------------------------------------------------------ config */

const defaultConfig = {
  bookmarks: [],
  recent: [],
  settings: { theme: 'dark', fontSize: 14, wordWrap: true, showHidden: false, tabSize: 2 },
};

async function readConfig() {
  try {
    const raw = await fsp.readFile(CONFIG_FILE, 'utf8');
    return { ...defaultConfig, ...JSON.parse(raw) };
  } catch {
    return structuredClone(defaultConfig);
  }
}

async function writeConfig(patch) {
  const current = await readConfig();
  const next = { ...current, ...patch, settings: { ...current.settings, ...(patch.settings || {}) } };
  await fsp.mkdir(CONFIG_DIR, { recursive: true });
  await fsp.writeFile(CONFIG_FILE, JSON.stringify(next, null, 2), 'utf8');
  return next;
}

/* ------------------------------------------------------------------ helpers */

const extOf = (p) => path.extname(p).slice(1).toLowerCase();

function decodeBuffer(buf) {
  if (buf.length >= 3 && buf[0] === 0xef && buf[1] === 0xbb && buf[2] === 0xbf) {
    return { text: buf.subarray(3).toString('utf8'), encoding: 'utf8-bom', bom: 'utf8' };
  }
  if (buf.length >= 2 && buf[0] === 0xff && buf[1] === 0xfe) {
    return { text: iconv.decode(buf.subarray(2), 'utf16-le'), encoding: 'utf16le', bom: 'utf16le' };
  }
  if (buf.length >= 2 && buf[0] === 0xfe && buf[1] === 0xff) {
    return { text: iconv.decode(buf.subarray(2), 'utf16-be'), encoding: 'utf16be', bom: 'utf16be' };
  }
  try {
    return { text: new TextDecoder('utf-8', { fatal: true }).decode(buf), encoding: 'utf8', bom: null };
  } catch {
    for (const enc of ['gbk', 'big5', 'shift_jis', 'latin1']) {
      try {
        const text = iconv.decode(buf, enc);
        if (!text.includes('\uFFFD')) return { text, encoding: enc, bom: null };
      } catch { /* try next */ }
    }
    return { text: buf.toString('latin1'), encoding: 'latin1', bom: null };
  }
}

function encodeText(text, encoding, bom) {
  let body;
  if (encoding === 'utf16le') body = iconv.encode(text, 'utf16-le');
  else if (encoding === 'utf16be') body = iconv.encode(text, 'utf16-be');
  else if (encoding && encoding !== 'utf8' && encoding !== 'utf8-bom') body = iconv.encode(text, encoding);
  else body = Buffer.from(text, 'utf8');
  if (bom === 'utf8') return Buffer.concat([Buffer.from([0xef, 0xbb, 0xbf]), body]);
  if (bom === 'utf16le') return Buffer.concat([Buffer.from([0xff, 0xfe]), body]);
  if (bom === 'utf16be') return Buffer.concat([Buffer.from([0xfe, 0xff]), body]);
  return body;
}

function looksBinary(buf, ext) {
  if (BINARY_EXT.has(ext)) return true;
  const n = Math.min(buf.length, 8000);
  if (n === 0) return false;
  let suspicious = 0;
  for (let i = 0; i < n; i++) {
    const b = buf[i];
    if (b === 0) return true;
    if (b < 7 || (b > 13 && b < 27)) suspicious++;
  }
  return suspicious / n > 0.12;
}

async function readDir(dirPath, showHidden) {
  const dirents = await fsp.readdir(dirPath, { withFileTypes: true });
  const entries = [];
  for (const d of dirents) {
    if (!showHidden && (d.name.startsWith('.') || d.name.startsWith('$'))) continue;
    const full = path.join(dirPath, d.name);
    let size = 0;
    let mtime = 0;
    let isDir = d.isDirectory();
    try {
      const st = await fsp.stat(full);
      size = st.size;
      mtime = st.mtimeMs;
      isDir = st.isDirectory();
    } catch { /* unreadable entry */ }
    entries.push({
      name: d.name,
      path: full,
      dir: isDir,
      symlink: d.isSymbolicLink(),
      size,
      mtime,
      ext: isDir ? '' : extOf(d.name),
    });
  }
  entries.sort((a, b) => (a.dir !== b.dir ? (a.dir ? -1 : 1) : a.name.localeCompare(b.name, 'zh-CN', { numeric: true })));
  return entries;
}

function fuzzyScore(needle, haystack) {
  const n = needle.toLowerCase();
  const h = haystack.toLowerCase();
  if (!n) return 0;
  const direct = h.indexOf(n);
  if (direct >= 0) return 1000 - direct + (direct === 0 ? 400 : 0);
  let hi = 0;
  let score = 0;
  let streak = 0;
  for (let ni = 0; ni < n.length; ni++) {
    const found = h.indexOf(n[ni], hi);
    if (found < 0) return -1;
    streak = found === hi ? streak + 1 : 0;
    score += 10 + streak * 6 - Math.min(found - hi, 12);
    hi = found + 1;
  }
  return score;
}

async function searchFiles(root, query, limit = 300) {
  const results = [];
  const deadline = Date.now() + 4000;
  let visited = 0;
  const stack = [root];
  while (stack.length && results.length < limit && Date.now() < deadline && visited < 120000) {
    const dir = stack.pop();
    let dirents;
    try {
      dirents = await fsp.readdir(dir, { withFileTypes: true });
    } catch { continue; }
    for (const d of dirents) {
      visited++;
      if (d.name.startsWith('.') && d.name !== '.env') continue;
      const full = path.join(dir, d.name);
      if (d.isDirectory()) {
        if (!IGNORED_DIRS.has(d.name.toLowerCase())) stack.push(full);
        continue;
      }
      const rel = path.relative(root, full);
      const score = Math.max(fuzzyScore(query, d.name), fuzzyScore(query, rel) - 120);
      if (score > 0) results.push({ name: d.name, path: full, rel, score, ext: extOf(d.name) });
    }
  }
  results.sort((a, b) => b.score - a.score);
  return results.slice(0, limit);
}

/* ------------------------------------------------------------------ watchers */

const watchers = new Map();
const sseClients = new Set();

function broadcast(payload) {
  const line = `data: ${JSON.stringify(payload)}\n\n`;
  for (const res of sseClients) {
    try { res.write(line); } catch { sseClients.delete(res); }
  }
}

function watchPath(target) {
  const key = path.resolve(target);
  if (watchers.has(key)) {
    watchers.get(key).refs++;
    return;
  }
  let timer = null;
  let closed = false;
  const close = () => {
    if (closed) return;
    closed = true;
    try { w.close(); } catch { /* already closed */ }
    watchers.delete(key);
  };
  try {
    const w = fs.watch(key, { persistent: false }, (event, filename) => {
      clearTimeout(timer);
      timer = setTimeout(() => {
        let exists = true;
        try { fs.statSync(key); } catch { exists = false; }
        if (!exists) {
          broadcast({ type: 'removed', path: key, at: Date.now() });
          close();
          return;
        }
        broadcast({ type: 'change', path: key, event, filename: filename ? String(filename) : null, at: Date.now() });
      }, 120);
    });
    w.on('error', () => { /* ignore */ });
    watchers.set(key, { w, refs: 1 });
  } catch { /* unwatchable */ }
}

function unwatchPath(target) {
  const key = path.resolve(target);
  const rec = watchers.get(key);
  if (!rec) return;
  rec.refs--;
  if (rec.refs <= 0) {
    try { rec.w.close(); } catch { /* already closed */ }
    watchers.delete(key);
  }
}

/* ------------------------------------------------------------------ http utils */

function sendJson(res, status, data) {
  const body = JSON.stringify(data);
  res.writeHead(status, {
    'content-type': 'application/json; charset=utf-8',
    'content-length': Buffer.byteLength(body),
    'cache-control': 'no-store',
  });
  res.end(body);
}

function readBody(req, limit = 64 * 1024 * 1024) {
  return new Promise((resolve, reject) => {
    const chunks = [];
    let total = 0;
    req.on('data', (c) => {
      total += c.length;
      if (total > limit) {
        reject(new Error('payload too large'));
        req.destroy();
        return;
      }
      chunks.push(c);
    });
    req.on('end', () => {
      try {
        resolve(chunks.length ? JSON.parse(Buffer.concat(chunks).toString('utf8')) : {});
      } catch (e) { reject(e); }
    });
    req.on('error', reject);
  });
}

function safePath(p) {
  if (typeof p !== 'string' || !p) throw Object.assign(new Error('缺少路径'), { status: 400 });
  const resolved = path.resolve(p);
  if (resolved.includes('\0')) throw Object.assign(new Error('非法路径'), { status: 400 });
  return resolved;
}

function guardLocal(req) {
  const host = String(req.headers.host || '');
  const ok = /^(127\.0\.0\.1|localhost|\[::1\])(:\d+)?$/.test(host);
  if (!ok) return false;
  const origin = req.headers.origin;
  if (origin && !/^https?:\/\/(127\.0\.0\.1|localhost|\[::1\])(:\d+)?$/.test(origin)) return false;
  return true;
}

/* ------------------------------------------------------------------ api */

async function handleApi(req, res, url) {
  const route = url.pathname;
  const q = url.searchParams;

  if (route === '/api/bootstrap') {
    const cfg = await readConfig();
    return sendJson(res, 200, {
      platform: process.platform,
      sep: path.sep,
      home: os.homedir(),
      cwd: process.cwd(),
      hostname: os.hostname(),
      config: cfg,
      version: '1.0.0',
    });
  }

  if (route === '/api/config' && req.method === 'GET') return sendJson(res, 200, await readConfig());
  if (route === '/api/config' && req.method === 'POST') {
    const body = await readBody(req);
    return sendJson(res, 200, await writeConfig(body));
  }

  if (route === '/api/list') {
    const target = safePath(q.get('path'));
    const showHidden = q.get('hidden') === '1';
    const st = await fsp.stat(target);
    if (!st.isDirectory()) throw Object.assign(new Error('不是目录'), { status: 400 });
    const entries = await readDir(target, showHidden);
    return sendJson(res, 200, {
      path: target,
      parent: path.dirname(target) === target ? null : path.dirname(target),
      entries,
    });
  }

  if (route === '/api/file') {
    const target = safePath(q.get('path'));
    const st = await fsp.stat(target);
    if (st.isDirectory()) throw Object.assign(new Error('目标是目录'), { status: 400 });
    const ext = extOf(target);
    const base = {
      path: target,
      name: path.basename(target),
      dir: path.dirname(target),
      ext,
      size: st.size,
      mtime: st.mtimeMs,
      birthtime: st.birthtimeMs,
      readonly: false,
    };
    try { await fsp.access(target, fs.constants.W_OK); } catch { base.readonly = true; }

    if (st.size > MAX_RAW_BYTES) {
      return sendJson(res, 200, { ...base, kind: 'huge', content: null });
    }
    const fd = await fsp.open(target, 'r');
    try {
      const probe = Buffer.alloc(Math.min(st.size, 8192));
      await fd.read(probe, 0, probe.length, 0);
      if (looksBinary(probe, ext)) {
        return sendJson(res, 200, { ...base, kind: 'binary', content: null });
      }
      const len = Math.min(st.size, MAX_TEXT_BYTES);
      const buf = Buffer.alloc(len);
      await fd.read(buf, 0, len, 0);
      const { text, encoding, bom } = decodeBuffer(buf);
      return sendJson(res, 200, {
        ...base,
        kind: 'text',
        encoding,
        bom,
        truncated: st.size > MAX_TEXT_BYTES,
        content: text,
        lines: text.split('\n').length,
      });
    } finally {
      await fd.close();
    }
  }

  if (route === '/api/raw') {
    const target = safePath(q.get('path'));
    const st = await fsp.stat(target);
    const type = MIME[`.${extOf(target)}`] || 'application/octet-stream';
    const range = req.headers.range;
    if (range) {
      const m = /bytes=(\d*)-(\d*)/.exec(range);
      if (m) {
        let start = m[1] ? parseInt(m[1], 10) : 0;
        let end = m[2] ? parseInt(m[2], 10) : st.size - 1;
        if (!m[1] && m[2]) { start = Math.max(0, st.size - parseInt(m[2], 10)); end = st.size - 1; }
        end = Math.min(end, st.size - 1);
        if (start > end || start >= st.size) {
          res.writeHead(416, { 'content-range': `bytes */${st.size}` });
          return res.end();
        }
        res.writeHead(206, {
          'content-type': type,
          'content-range': `bytes ${start}-${end}/${st.size}`,
          'accept-ranges': 'bytes',
          'content-length': end - start + 1,
          'cache-control': 'no-store',
        });
        if (req.method === 'HEAD') return res.end();
        return fs.createReadStream(target, { start, end }).pipe(res);
      }
    }
    res.writeHead(200, {
      'content-type': type,
      'content-length': st.size,
      'accept-ranges': 'bytes',
      'cache-control': 'no-store',
      'content-disposition': `inline; filename*=UTF-8''${encodeURIComponent(path.basename(target))}`,
    });
    if (req.method === 'HEAD') return res.end();
    return fs.createReadStream(target).pipe(res);
  }

  if (route === '/api/save' && req.method === 'POST') {
    const body = await readBody(req);
    const target = safePath(body.path);
    const st = await fsp.stat(target).catch(() => null);
    if (st && body.baseMtime && Math.abs(st.mtimeMs - body.baseMtime) > 1500 && !body.force) {
      return sendJson(res, 409, { error: '文件已在外部被修改', mtime: st.mtimeMs, size: st.size });
    }
    const encoding = body.encoding || 'utf8';
    const buf = encodeText(String(body.content ?? ''), encoding, body.bom || null);
    const tmp = `${target}.peek-${process.pid}.tmp`;
    await fsp.writeFile(tmp, buf);
    await fsp.rename(tmp, target);
    const after = await fsp.stat(target);
    broadcast({ type: 'saved', path: target, at: Date.now() });
    return sendJson(res, 200, { mtime: after.mtimeMs, size: after.size, path: target });
  }

  if (route === '/api/save-binary' && req.method === 'POST') {
    const body = await readBody(req);
    const target = safePath(body.path);
    const st = await fsp.stat(target).catch(() => null);
    if (st && body.baseMtime && Math.abs(st.mtimeMs - body.baseMtime) > 1500 && !body.force) {
      return sendJson(res, 409, { error: '文件已在外部被修改', mtime: st.mtimeMs, size: st.size });
    }
    const buf = Buffer.from(String(body.base64 || ''), 'base64');
    const tmp = `${target}.peek-${process.pid}.tmp`;
    await fsp.writeFile(tmp, buf);
    await fsp.rename(tmp, target);
    const after = await fsp.stat(target);
    broadcast({ type: 'saved', path: target, at: Date.now() });
    return sendJson(res, 200, { mtime: after.mtimeMs, size: after.size, path: target });
  }

  if (route === '/api/create' && req.method === 'POST') {
    const body = await readBody(req);
    const target = safePath(body.path);
    if (fs.existsSync(target)) throw Object.assign(new Error('同名文件已存在'), { status: 409 });
    if (body.type === 'dir') await fsp.mkdir(target, { recursive: true });
    else {
      await fsp.mkdir(path.dirname(target), { recursive: true });
      await fsp.writeFile(target, body.content ?? '', 'utf8');
    }
    broadcast({ type: 'change', path: path.dirname(target), at: Date.now() });
    return sendJson(res, 200, { path: target });
  }

  if (route === '/api/rename' && req.method === 'POST') {
    const body = await readBody(req);
    const from = safePath(body.path);
    const to = safePath(body.to);
    if (fs.existsSync(to)) throw Object.assign(new Error('目标名称已存在'), { status: 409 });
    await fsp.rename(from, to);
    broadcast({ type: 'rename', path: from, to, at: Date.now() });
    return sendJson(res, 200, { path: to });
  }

  if (route === '/api/duplicate' && req.method === 'POST') {
    const body = await readBody(req);
    const from = safePath(body.path);
    const ext = path.extname(from);
    const stem = from.slice(0, from.length - ext.length);
    let to = `${stem} 副本${ext}`;
    let i = 2;
    while (fs.existsSync(to)) to = `${stem} 副本 ${i++}${ext}`;
    await fsp.copyFile(from, to);
    broadcast({ type: 'change', path: path.dirname(from), at: Date.now() });
    return sendJson(res, 200, { path: to });
  }

  if (route === '/api/delete' && req.method === 'POST') {
    const body = await readBody(req);
    const target = safePath(body.path);
    const st = await fsp.lstat(target);
    if (body.permanent) {
      await fsp.rm(target, { recursive: true, force: true });
    } else if (process.platform === 'win32') {
      const script = st.isDirectory()
        ? `Add-Type -AssemblyName Microsoft.VisualBasic; [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($args[0],'OnlyErrorDialogs','SendToRecycleBin')`
        : `Add-Type -AssemblyName Microsoft.VisualBasic; [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile($args[0],'OnlyErrorDialogs','SendToRecycleBin')`;
      await new Promise((resolve, reject) => {
        execFile('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', script, target],
          { windowsHide: true }, (err) => (err ? reject(err) : resolve()));
      });
    } else {
      await fsp.rm(target, { recursive: true, force: true });
    }
    broadcast({ type: 'change', path: path.dirname(target), at: Date.now() });
    return sendJson(res, 200, { ok: true });
  }

  if (route === '/api/search') {
    const root = safePath(q.get('root'));
    const query = (q.get('q') || '').trim();
    if (!query) return sendJson(res, 200, { results: [] });
    const results = await searchFiles(root, query, Number(q.get('limit')) || 300);
    return sendJson(res, 200, { results, root });
  }

  if (route === '/api/grep') {
    const root = safePath(q.get('root'));
    const query = q.get('q') || '';
    if (!query.trim()) return sendJson(res, 200, { results: [], scanned: 0 });
    const useRegex = q.get('regex') === '1';
    const caseSensitive = q.get('case') === '1';
    const limit = Math.min(Number(q.get('limit')) || 200, 600);
    let re;
    try {
      re = useRegex
        ? new RegExp(query, caseSensitive ? 'g' : 'gi')
        : new RegExp(query.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'), caseSensitive ? 'g' : 'gi');
    } catch (err) {
      return sendJson(res, 400, { error: `正则表达式无效：${err.message}` });
    }
    const results = [];
    const deadline = Date.now() + 6000;
    let scanned = 0;
    const stack = [root];
    while (stack.length && results.length < limit && Date.now() < deadline && scanned < 6000) {
      const dir = stack.pop();
      let dirents;
      try { dirents = await fsp.readdir(dir, { withFileTypes: true }); } catch { continue; }
      for (const d of dirents) {
        if (results.length >= limit || Date.now() > deadline) break;
        if (d.name.startsWith('.')) continue;
        const full = path.join(dir, d.name);
        if (d.isDirectory()) {
          if (!IGNORED_DIRS.has(d.name.toLowerCase())) stack.push(full);
          continue;
        }
        const ext = extOf(d.name);
        if (BINARY_EXT.has(ext)) continue;
        let st;
        try { st = await fsp.stat(full); } catch { continue; }
        if (st.size > 2 * 1024 * 1024 || st.size === 0) continue;
        scanned++;
        let text;
        try {
          const buf = await fsp.readFile(full);
          if (looksBinary(buf.subarray(0, 4096), ext)) continue;
          text = decodeBuffer(buf).text;
        } catch { continue; }
        const lines = text.split('\n');
        for (let i = 0; i < lines.length; i++) {
          re.lastIndex = 0;
          const m = re.exec(lines[i]);
          if (!m) continue;
          results.push({
            path: full,
            rel: path.relative(root, full),
            name: d.name,
            ext,
            line: i + 1,
            col: m.index + 1,
            text: lines[i].slice(0, 400),
            match: m[0].slice(0, 120),
          });
          if (results.length >= limit) break;
        }
      }
    }
    return sendJson(res, 200, { results, scanned, root });
  }

  if (route === '/api/reveal' && req.method === 'POST') {
    const body = await readBody(req);
    const target = safePath(body.path);
    if (process.platform === 'win32') execFile('explorer.exe', [`/select,${target}`], () => {});
    else if (process.platform === 'darwin') execFile('open', ['-R', target], () => {});
    else execFile('xdg-open', [path.dirname(target)], () => {});
    return sendJson(res, 200, { ok: true });
  }

  if (route === '/api/watch' && req.method === 'POST') {
    const body = await readBody(req);
    for (const p of body.paths || []) { try { watchPath(safePath(p)); } catch { /* skip */ } }
    for (const p of body.unwatch || []) { try { unwatchPath(safePath(p)); } catch { /* skip */ } }
    return sendJson(res, 200, { watching: [...watchers.keys()] });
  }

  if (route === '/api/events') {
    res.writeHead(200, {
      'content-type': 'text/event-stream; charset=utf-8',
      'cache-control': 'no-store',
      connection: 'keep-alive',
      'x-accel-buffering': 'no',
    });
    res.write(`data: ${JSON.stringify({ type: 'hello', at: Date.now() })}\n\n`);
    sseClients.add(res);
    const ping = setInterval(() => { try { res.write(': ping\n\n'); } catch { /* closed */ } }, 25000);
    req.on('close', () => { clearInterval(ping); sseClients.delete(res); });
    return;
  }

  if (route === '/api/pick-folder' && req.method === 'POST') {
    if (process.platform === 'win32') {
      const script = `Add-Type -AssemblyName System.Windows.Forms; $d=New-Object System.Windows.Forms.FolderBrowserDialog; $d.ShowNewFolderButton=$true; if($d.ShowDialog() -eq 'OK'){ Write-Output $d.SelectedPath }`;
      const picked = await new Promise((resolve) => {
        execFile('powershell.exe', ['-NoProfile', '-STA', '-NonInteractive', '-Command', script],
          { windowsHide: false }, (err, stdout) => resolve(err ? '' : String(stdout).trim()));
      });
      return sendJson(res, 200, { path: picked || null });
    }
    return sendJson(res, 200, { path: null });
  }

  throw Object.assign(new Error(`未知接口 ${route}`), { status: 404 });
}

/* ------------------------------------------------------- html site mirror */
async function servePreview(req, res, url) {
  let rel;
  try { rel = decodeURIComponent(url.pathname.slice('/preview/'.length)); } catch { rel = ''; }
  if (!rel) { res.writeHead(400).end('bad path'); return; }
  const target = path.resolve(rel);
  let st;
  try { st = await fsp.stat(target); } catch {
    res.writeHead(404, { 'content-type': 'text/plain; charset=utf-8' }).end('404');
    return;
  }
  const file = st.isDirectory() ? path.join(target, 'index.html') : target;
  let fst;
  try { fst = await fsp.stat(file); } catch {
    res.writeHead(404, { 'content-type': 'text/plain; charset=utf-8' }).end('404');
    return;
  }
  const type = MIME[path.extname(file).toLowerCase()] || 'application/octet-stream';
  res.writeHead(200, {
    'content-type': type,
    'content-length': fst.size,
    'cache-control': 'no-store',
    'content-security-policy': "default-src 'self' data: blob: 'unsafe-inline' 'unsafe-eval'; connect-src 'self' data: blob:; frame-src 'none';",
  });
  if (req.method === 'HEAD') return res.end();
  fs.createReadStream(file).pipe(res);
}

/* ------------------------------------------------------------------ static */

async function serveStatic(req, res, url) {
  let rel = decodeURIComponent(url.pathname);
  if (rel === '/' || rel === '') rel = '/index.html';
  const filePath = path.join(PUBLIC_DIR, path.normalize(rel));
  if (!filePath.startsWith(PUBLIC_DIR)) {
    res.writeHead(403).end('forbidden');
    return;
  }
  let st;
  try { st = await fsp.stat(filePath); } catch {
    res.writeHead(404, { 'content-type': 'text/plain; charset=utf-8' }).end('404 Not Found');
    return;
  }
  if (st.isDirectory()) return serveStatic(req, res, new URL('/index.html', 'http://x'));
  const type = MIME[path.extname(filePath).toLowerCase()] || 'application/octet-stream';
  res.writeHead(200, {
    'content-type': type,
    'content-length': st.size,
    'cache-control': 'no-cache',
  });
  if (req.method === 'HEAD') return res.end();
  fs.createReadStream(filePath).pipe(res);
}

/* ------------------------------------------------------------------ server */

export function createServer() {
  return http.createServer(async (req, res) => {
    const url = new URL(req.url, `http://${req.headers.host || '127.0.0.1'}`);
    try {
      if (!guardLocal(req)) {
        sendJson(res, 403, { error: '仅限本机访问' });
        return;
      }
      if (url.pathname.startsWith('/api/')) {
        await handleApi(req, res, url);
        return;
      }
      if (url.pathname.startsWith('/preview/')) {
        await servePreview(req, res, url);
        return;
      }
      await serveStatic(req, res, url);
    } catch (err) {
      const status = err.status || (err.code === 'ENOENT' ? 404 : err.code === 'EACCES' || err.code === 'EPERM' ? 403 : 500);
      const message = err.code === 'ENOENT' ? '路径不存在' : err.code === 'EACCES' ? '没有访问权限' : err.message;
      if (!res.headersSent) sendJson(res, status, { error: message, code: err.code || null });
      else res.end();
    }
  });
}

export function startServer({ port = 4799, host = '127.0.0.1' } = {}) {
  const server = createServer();
  return new Promise((resolve, reject) => {
    const tryPort = (p, attempts) => {
      server.once('error', (err) => {
        if (err.code === 'EADDRINUSE' && attempts > 0) tryPort(p + 1, attempts - 1);
        else reject(err);
      });
      server.listen(p, host, () => {
        const actual = server.address().port;
        resolve({ server, port: actual, url: `http://${host}:${actual}/` });
      });
    };
    tryPort(port, 40);
  });
}

const invokedDirectly = process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url);
if (invokedDirectly) {
  const port = Number(process.env.PEEK_PORT) || 4799;
  startServer({ port }).then(({ url }) => {
    console.log(`\n  FileMeow 本地服务已启动\n  ➜  ${url}\n`);
    if (process.env.PEEK_OPEN === '1') {
      const cmd = process.platform === 'win32' ? 'explorer.exe' : process.platform === 'darwin' ? 'open' : 'xdg-open';
      execFile(cmd, [url], () => {});
    }
  }).catch((err) => {
    console.error('启动失败:', err.message);
    process.exit(1);
  });
}