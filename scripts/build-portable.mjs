#!/usr/bin/env node
/* Builds a self-contained portable Windows build without external tooling.
 *
 *   npm run dist                 -> dist/FileMeow/
 *   node scripts/build-portable.mjs --out D:\somewhere
 *
 * The app is assembled from the already-installed electron runtime plus the
 * project sources, so it needs no network access and no electron-builder.
 */
import fs from 'node:fs';
import fsp from 'node:fs/promises';
import { stripOfficeLocales } from './strip-office-locales.mjs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const outFlag = args.indexOf('--out');
const out = path.resolve(outFlag >= 0 ? args[outFlag + 1] : path.join(root, 'dist'));
const appDir = path.join(out, 'FileMeow');
const electronDist = path.join(root, 'node_modules', 'electron', 'dist');

if (!fs.existsSync(path.join(electronDist, 'electron.exe'))) {
  console.error('[dist] electron 未安装，请先执行 npm install');
  process.exit(1);
}

const step = (msg) => console.log(`[dist] ${msg}`);

step(`输出目录 ${appDir}`);
await fsp.rm(appDir, { recursive: true, force: true });
await fsp.mkdir(appDir, { recursive: true });

step('复制 Electron 运行时');
await fsp.cp(electronDist, appDir, { recursive: true });
const exeSrc = path.join(appDir, 'electron.exe');
const exeDst = path.join(appDir, 'FileMeowApp.exe');
if (fs.existsSync(exeSrc)) await fsp.rename(exeSrc, exeDst);

// Chromium ships a UI locale pack per language (~49 MB together). FileMeow's
// chrome is Chinese and Chromium falls back to en-US for anything else, so only
// those two ship: keeping the rest added 10% to the installed size for nothing.
const KEEP_LOCALES = new Set(['zh-CN.pak', 'en-US.pak']);
const localesDir = path.join(appDir, 'locales');
let dropped = 0;
for (const name of await fsp.readdir(localesDir).catch(() => [])) {
  if (KEEP_LOCALES.has(name)) continue;
  await fsp.rm(path.join(localesDir, name), { force: true });
  dropped++;
}
if (dropped) step(`裁剪 ${dropped} 个未使用的语言包`);

step('复制应用资源');
const appResources = path.join(appDir, 'resources', 'app');
await fsp.mkdir(appResources, { recursive: true });
for (const entry of ['package.json', 'electron', 'server', 'public', 'office', 'templates']) {
  await fsp.cp(path.join(root, entry), path.join(appResources, entry), { recursive: true });
}
// Only zh + en Office locale chunks ship; the other 184 cost ~9 MB for nothing.
const stripped = stripOfficeLocales(path.join(appResources, 'office', 'renderer', 'assets'));
if (stripped.removed) {
  console.log('  office locales: removed ' + stripped.removed + ' chunks (' + (stripped.bytes / 1048576).toFixed(1) + ' MB)');
}

// Per-file-type Explorer icons live next to the launcher so the installer can
// register a distinct DefaultIcon for each type family.
await fsp.cp(path.join(root, 'icons'), path.join(appDir, 'icons'), { recursive: true });

step('复制运行时依赖与示例文件');
const runtimeDeps = ['iconv-lite', 'safer-buffer'];
for (const dep of runtimeDeps) {
  const from = path.join(root, 'node_modules', dep);
  if (!fs.existsSync(from)) continue;
  await fsp.cp(from, path.join(appResources, 'node_modules', dep), { recursive: true });
}
await fsp.cp(path.join(root, 'samples'), path.join(appDir, 'samples'), { recursive: true });

step('生成 FileMeow.exe 启动器');
const launcherSrc = path.join(root, 'scripts', 'launcher', 'FileMeowLauncher.cs');
const cscCandidates = [
  path.join(process.env.WINDIR || 'C:\\Windows', 'Microsoft.NET', 'Framework64', 'v4.0.30319', 'csc.exe'),
  path.join(process.env.WINDIR || 'C:\\Windows', 'Microsoft.NET', 'Framework', 'v4.0.30319', 'csc.exe'),
];
const csc = cscCandidates.find((candidate) => fs.existsSync(candidate));
if (!csc || !fs.existsSync(launcherSrc)) {
  throw new Error('未找到 csc.exe 或启动器源码，无法生成 FileMeow.exe');
}
const { execFileSync } = await import('node:child_process');
const iconPath = path.join(root, 'scripts', 'installer', 'FileMeow.ico');
const launcherArgs = [
  '/nologo',
  '/target:winexe',
  '/platform:anycpu',
  '/codepage:65001',
  '/out:' + path.join(appDir, 'FileMeow.exe'),
  launcherSrc,
];
if (fs.existsSync(iconPath)) launcherArgs.splice(4, 0, '/win32icon:' + iconPath);
execFileSync(csc, launcherArgs, { stdio: 'inherit' });

const launcher = [
  '@echo off',
  'chcp 65001 >nul',
  'cd /d "%~dp0"',
  'start "" "FileMeow.exe"',
].join('\r\n');
await fsp.writeFile(path.join(appDir, '启动FileMeow.cmd'), `${launcher}\r\n`, 'utf8');

await fsp.writeFile(path.join(appDir, 'README.txt'), [
  'FileMeow · 便携版',
  '',
  '双击 FileMeow.exe（启动器）即可运行；请勿改名或移动 FileMeowApp.exe。',
  '首次启动会在本目录创建 userdata 文件夹保存缓存与配置。',
  'samples 目录中是示例文件；所有数据仅在本机处理。',
  '',
  '按 Ctrl+O 从任意磁盘位置打开文件；左侧资源管理器默认关闭（Ctrl+B 打开）。',
  '按 Ctrl+H 在源码中查找并替换，Ctrl+S 保存回原文件。',
  '按 Ctrl+N（或标签栏右侧 +）新建空白 Word / Excel / PowerPoint / Markdown / 文本文件；',
  '安装版还会在资源管理器右键「新建」中加入这些类型。',
  '工具栏的打印机按钮（Ctrl+Alt+P）可打印 Word / Excel / PPT / PDF / Markdown / 文本 / 表格 / HTML。',
  '支持 Markdown / 代码 / JSON / CSV / Excel / PDF / Word / PPT / 压缩包 / Notebook。',
  'Office 预览与编辑基于 Apache-2.0 的 GenOffice / OpenDesk（Univer、Tiptap、Konva）。',
  '图片、音视频、字体、二进制不提供预览，请用系统程序打开。',
  '',
  '如果 FileMeow.exe 无法启动，可改为双击 启动FileMeow.cmd。',
  '',
].join('\r\n'), 'utf8');

let bytes = 0;
async function sizeOf(dir) {
  for (const e of await fsp.readdir(dir, { withFileTypes: true })) {
    const p = path.join(dir, e.name);
    if (e.isDirectory()) await sizeOf(p);
    else bytes += (await fsp.stat(p)).size;
  }
}
await sizeOf(appDir);
step(`完成：${appDir}（${(bytes / 1024 / 1024).toFixed(1)} MB）`);
