#!/usr/bin/env node
/* Builds the Windows installer for FileMeow.
 *
 *   node scripts/build-installer.mjs [--app D:\...\dist\FileMeow] [--out D:\...\installer]
 *
 * Produces:
 *   <out>\FileMeow-<version>.exe   single self-extracting installer (IExpress)
 *   <out>\FileMeowDeploy.exe            plain installer (needs payload.zip beside it)
 *   <out>\payload.zip          app payload
 */
import fs from 'node:fs';
import fsp from 'node:fs/promises';
import path from 'node:path';
import { execFileSync, spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const arg = (name, fallback) => {
  const i = args.indexOf(name);
  return i >= 0 ? path.resolve(args[i + 1]) : fallback;
};
const appDir = arg('--app', path.join(root, 'dist', 'FileMeow'));
const outDir = arg('--out', path.join(root, 'installer-out'));
const staging = path.join(outDir, 'staging');
const fw = path.join(process.env.WINDIR || 'C:\\Windows', 'Microsoft.NET', 'Framework64', 'v4.0.30319');
const csc = path.join(fw, 'csc.exe');
const icon = path.join(root, 'scripts', 'installer', 'FileMeow.ico');
const setupCs = path.join(root, 'scripts', 'installer', 'Setup.cs');
const setupExe = path.join(outDir, 'FileMeowDeploy.exe');
const payloadZip = path.join(outDir, 'payload.zip');
const pkg = JSON.parse(fs.readFileSync(path.join(root, 'package.json'), 'utf8'));
const version = String(pkg.version || '0.0.0');
const installerName = `FileMeow-${version}.exe`;
const finalExe = path.join(outDir, installerName);

const step = (msg) => console.log(`[installer] ${msg}`);

if (!fs.existsSync(path.join(appDir, 'FileMeowApp.exe'))) {
  console.error(`[installer] app directory not found: ${appDir}`);
  process.exit(1);
}
if (!fs.existsSync(csc)) {
  console.error(`[installer] csc.exe not found: ${csc}`);
  process.exit(1);
}
await fsp.rm(outDir, { recursive: true, force: true });
await fsp.mkdir(outDir, { recursive: true });
await fsp.mkdir(staging, { recursive: true });

step('编译安装器 FileMeowDeploy.exe');
const refs = [
  'System.Windows.Forms.dll',
  'System.IO.Compression.dll',
  'System.IO.Compression.FileSystem.dll',
  'Microsoft.CSharp.dll',
].map((name) => '/r:' + path.join(fw, name));
const compileArgs = [
  '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001',
  '/win32icon:' + icon,
  '/win32manifest:' + path.join(root, 'scripts', 'installer', 'app.manifest'),
  '/out:' + setupExe,
  ...refs,
  setupCs,
];
execFileSync(csc, compileArgs, { stdio: 'inherit' });

step('生成 payload.zip');
const python = process.env.PYTHON || 'python';
const zipRun = spawnSync(python, [path.join(root, 'scripts', 'installer', 'make_payload.py'), appDir, payloadZip], { stdio: 'inherit' });
if (zipRun.status !== 0) {
  console.error('[installer] payload compression failed');
  process.exit(zipRun.status || 1);
}

step('准备 IExpress 自解压安装包');
await fsp.copyFile(setupExe, path.join(staging, 'FileMeowDeploy.exe'));
await fsp.copyFile(payloadZip, path.join(staging, 'payload.zip'));
await fsp.writeFile(path.join(staging, 'install.cmd'), [
  '@echo off',
  'chcp 65001 >nul',
  '"%~dp0FileMeowDeploy.exe"',
  'exit /b %errorlevel%',
  '',
].join('\r\n'), 'utf8');

const sedName = path.join(staging, 'filemeow.sed');
const iexpressTarget = finalExe;
const sed = [
  '[Version]',
  'Class=IEXPRESS',
  'SEDVersion=3',
  '[Options]',
  'PackagePurpose=InstallApp',
  'ShowInstallProgramWindow=1',
  'HideExtractAnimation=0',
  'UseLongFileName=1',
  'InsideCompressed=0',
  'CAB_FixedSize=0',
  'CAB_ResvCodeSigning=0',
  'RebootMode=N',
  'InstallPrompt=',
  'DisplayLicense=',
  'FinishMessage=',
  'TargetName=' + iexpressTarget,
  'FriendlyName=FileMeow 安装程序',
  'AppLaunched=install.cmd',
  'PostInstallCmd=<None>',
  'AdminQuietInstCmd=',
  'UserQuietInstCmd=',
  'SourceFiles=SourceFiles',
  '[SourceFiles]',
  `SourceFiles0=${staging}\\`,
  '[SourceFiles0]',
  '%FILE0%=',
  '%FILE1%=',
  '%FILE2%=',
  '[Strings]',
  'FILE0=FileMeowDeploy.exe',
  'FILE1=payload.zip',
  'FILE2=install.cmd',
  '',
].join('\r\n');
await fsp.writeFile(sedName, sed, 'utf8');

const iexpress = path.join(process.env.WINDIR || 'C:\\Windows', 'System32', 'iexpress.exe');
let singleExeOk = false;
if (fs.existsSync(iexpress)) {
  try {
    execFileSync(iexpress, ['/N', '/Q', sedName], { stdio: 'inherit', cwd: staging });
    singleExeOk = fs.existsSync(finalExe) && fs.statSync(finalExe).size > 1024 * 1024;
  } catch (err) {
    console.error('[installer] IExpress failed:', err.message);
  }
}
if (!singleExeOk) {
  step('IExpress 不可用，保留 FileMeowDeploy.exe + payload.zip 作为安装包');
} else {
  step('已生成单文件安装包');
}

// Clean up the staging directory (IExpress may keep extracted copies there).
try { await fsp.rm(staging, { recursive: true, force: true }); } catch { /* ignore */ }

const readme = [
  'FileMeow Windows 安装包',
  '',
  `安装：双击 ${installerName}。`,
  '  安装位置：%LOCALAPPDATA%\\Programs\\FileMeow',
  '  会创建开始菜单快捷方式、写入“已安装的应用”并注册支持格式的“打开方式”。',
  '',
  '卸载：Windows 设置 → 应用 → 已安装的应用 → FileMeow → 卸载。',
  '     或运行安装目录中的 Uninstall.exe --uninstall',
  '',
  '如果不使用单文件安装包，也可在 FileMeowDeploy.exe 与 payload.zip 同目录下运行 FileMeowDeploy.exe。',
  '',
].join('\r\n');
await fsp.writeFile(path.join(outDir, 'README.txt'), readme, 'utf8');

const sizeMb = (p) => (fs.statSync(p).size / 1024 / 1024).toFixed(1);
step(`完成：${outDir}`);
for (const f of [installerName, 'FileMeowDeploy.exe', 'payload.zip', 'README.txt']) {
  const p = path.join(outDir, f);
  if (fs.existsSync(p)) step(`  ${f}  (${sizeMb(p)} MB)`);
}
