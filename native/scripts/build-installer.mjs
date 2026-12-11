#!/usr/bin/env node
/* Builds the Windows installer for the native FileMeow 2.0.0 app.
 * Produces, in native/installer-out:
 *   FileMeow-<version>.exe          single self-extracting installer (IExpress)
 *   FileMeowDeploy.exe              plain installer (needs payload.zip beside it)
 *   payload.zip / portable zip      app files
 *   SHA256SUMS.txt
 */
import fs from 'node:fs';
import fsp from 'node:fs/promises';
import path from 'node:path';
import crypto from 'node:crypto';
import { execFileSync, spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const repo = path.resolve(root, '..');
const releaseDir = path.join(root, 'target', 'release');
const outDir = path.join(root, 'installer-out');
const staging = path.join(outDir, 'staging');
const payloadDir = path.join(staging, 'payload');
const fw = path.join(process.env.WINDIR || 'C:\\Windows', 'Microsoft.NET', 'Framework64', 'v4.0.30319');
const csc = path.join(fw, 'csc.exe');
const icon = path.join(repo, 'scripts', 'installer', 'FileMeow.ico');
const manifest = path.join(repo, 'scripts', 'installer', 'app.manifest');
const setupCs = path.join(root, 'installer', 'Setup.cs');
const pkgText = fs.readFileSync(path.join(root, 'Cargo.toml'), 'utf8');
const version = /^\s*version\s*=\s*"([^"]+)"/m.exec(pkgText)?.[1] || '0.0.0';
const installerName = `FileMeow-${version}.exe`;
const finalExe = path.join(outDir, installerName);
const setupExe = path.join(outDir, 'FileMeowDeploy.exe');
const payloadZip = path.join(outDir, 'payload.zip');
const step = (m) => console.log(`[installer] ${m}`);

for (const f of ['filemeow.exe', 'pdfium.dll']) {
  if (!fs.existsSync(path.join(releaseDir, f))) {
    console.error(`[installer] missing ${f} in ${releaseDir} (run cargo build --release)`);
    process.exit(1);
  }
}
if (!fs.existsSync(csc)) {
  console.error(`[installer] csc.exe not found: ${csc}`);
  process.exit(1);
}

await fsp.rm(outDir, { recursive: true, force: true });
await fsp.mkdir(payloadDir, { recursive: true });
for (const f of ['filemeow.exe', 'pdfium.dll']) {
  await fsp.copyFile(path.join(releaseDir, f), path.join(payloadDir, f));
}
await fsp.copyFile(path.join(repo, 'LICENSE'), path.join(payloadDir, 'LICENSE'));
for (const f of ['betteroffice-NOTICE.txt', 'betteroffice-LICENSE.txt', 'docmux-NOTICE.txt']) {
  await fsp.copyFile(path.join(root, 'installer', f), path.join(payloadDir, f));
}
await fsp.writeFile(
  path.join(payloadDir, 'README.txt'),
  [
    `FileMeow ${version} (native Rust build)`,
    '',
    '将 filemeow.exe 与 pdfium.dll 放在同一目录即可运行；pdfium.dll 用于 PDF 预览。',
    '设置、收藏、最近打开保存在 %APPDATA%\\FileMeow\\native-2.json。',
    '',
  ].join('\r\n'),
  'utf8',
);

step('生成 payload.zip');
const python = process.env.PYTHON || 'python';
const zipRun = spawnSync(python, [
  path.join(repo, 'scripts', 'installer', 'make_payload.py'), payloadDir, payloadZip,
], { stdio: 'inherit' });
if (zipRun.status !== 0) {
  console.error('[installer] payload compression failed');
  process.exit(zipRun.status || 1);
}

const refs = ['System.Windows.Forms.dll', 'System.IO.Compression.dll',
  'System.IO.Compression.FileSystem.dll', 'Microsoft.CSharp.dll']
  .map((n) => '/r:' + path.join(fw, n));

step('编译卸载器');
const uninstallExe = path.join(outDir, 'Uninstall.exe');
execFileSync(csc, [
  '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001',
  '/win32icon:' + icon,
  '/win32manifest:' + manifest,
  '/out:' + uninstallExe,
  ...refs,
  setupCs,
], { stdio: 'inherit' });

step(`编译安装器 (${version})`);
execFileSync(csc, [
  '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001',
  '/win32icon:' + icon,
  '/win32manifest:' + manifest,
  '/resource:' + payloadZip + ',payload.zip',
  '/resource:' + uninstallExe + ',Uninstall.exe',
  '/out:' + setupExe,
  ...refs,
  setupCs,
], { stdio: 'inherit' });

step('生成单文件安装包');
await fsp.copyFile(setupExe, finalExe);
step(`已生成 ${installerName}（内嵌 payload）`);

// portable zip: same payload under a friendlier name
const portable = path.join(outDir, `FileMeow-${version}-portable.zip`);
await fsp.copyFile(payloadZip, portable);

// verify the deploy exe can really extract the payload
const testDir = path.join(outDir, 'extract-test');
try {
  const run = spawnSync(setupExe, [`--extract-only=${testDir}`, '--silent'], { timeout: 30000 });
  const ok = fs.existsSync(path.join(testDir, 'filemeow.exe'))
    && fs.existsSync(path.join(testDir, 'pdfium.dll'));
  step(`extract-only 自检: ${ok ? '通过' : '失败'}${ok ? '' : ` (exit ${run.status})`}`);
  if (!ok) process.exitCode = 1;
} finally {
  await fsp.rm(testDir, { recursive: true, force: true });
  await fsp.rm(staging, { recursive: true, force: true });
}

const sha = (p) => crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
const lines = [];
for (const f of [installerName, 'FileMeowDeploy.exe', 'payload.zip', path.basename(portable)]) {
  const p = path.join(outDir, f);
  if (fs.existsSync(p)) lines.push(`${sha(p)}  ${f}`);
}
await fsp.writeFile(path.join(outDir, 'SHA256SUMS.txt'), lines.join('\r\n') + '\r\n', 'utf8');
await fsp.writeFile(path.join(outDir, 'README.txt'), [
  `FileMeow ${version} 安装包`,
  '',
  `安装：双击 ${installerName}。`,
  '安装位置：%LOCALAPPDATA%\\Programs\\FileMeow',
  '卸载：Windows 设置 → 应用 → 已安装的应用 → FileMeow 2.0.0 → 卸载，',
  '      或运行安装目录里的 Uninstall.exe --uninstall。',
  '',
  `便携版：${path.basename(portable)}（解压即用，filemeow.exe 与 pdfium.dll 必须在同一目录）。`,
  '',
].join('\r\n'), 'utf8');

step(`完成：${outDir}`);
for (const f of fs.readdirSync(outDir)) {
  const p = path.join(outDir, f);
  if (fs.statSync(p).isFile()) step(`  ${f} (${(fs.statSync(p).size / 1024 / 1024).toFixed(1)} MB)`);
}
