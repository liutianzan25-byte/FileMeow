#requires -Version 3
<#
  FileMeow 3 Native - zero-SDK build.
  Uses the .NET Framework 4.8 C# compiler that ships with Windows, plus the
  small native interop DLLs vendored under native\lib. No Node, Electron or
  NuGet restore is needed.
#>
[CmdletBinding()]
param(
  [string]$OutDir = '',
  [switch]$SkipDocs,
  [switch]$SkipOfficeModule
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
if (-not $OutDir) { $OutDir = Join-Path $root 'dist\FileMeow' }
$OutDir = [IO.Path]::GetFullPath($OutDir)
$outLeaf = Split-Path -Leaf $OutDir
if ($outLeaf -in @('', '.', '..') -or $OutDir -eq $root -or $OutDir -eq $here) { throw "Refusing unsafe output directory: $OutDir" }

Write-Host "== FileMeow Native build =="
Write-Host "source : $here"
Write-Host "output : $OutDir"

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }
$refs = @(
  'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll',
  'System.Web.Extensions.dll', 'System.Xml.dll', 'System.Xml.Linq.dll',
  'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'Microsoft.VisualBasic.dll'
) | ForEach-Object { '/r:' + $_ }
$refs += '/r:' + (Join-Path $here 'lib\ScintillaNET.dll')
$refs += '/r:' + (Join-Path $here 'lib\PdfiumViewer.dll')
$webViewLib = Join-Path $here 'lib\webview2'
if (-not (Test-Path (Join-Path $webViewLib 'Microsoft.Web.WebView2.Core.dll'))) {
  # Compatibility for developer checkouts that predate the vendored SDK files.
  $webViewLib = Join-Path $root 'webview2\sdk\lib\net462'
}
$refs += '/r:' + (Join-Path $webViewLib 'Microsoft.Web.WebView2.Core.dll')
$refs += '/r:' + (Join-Path $webViewLib 'Microsoft.Web.WebView2.WinForms.dll')

$sources = Get-ChildItem (Join-Path $here 'src') -Recurse -Filter *.cs | Where-Object { $_.Name -ne 'TestMain.cs' } | ForEach-Object { $_.FullName }
$sources += Join-Path $root 'webview2\src\Server.cs'
if ($sources.Count -lt 10) { throw 'Native source files missing.' }

$buildDir = Join-Path $here '..\artifacts\native-obj'
New-Item -ItemType Directory -Force -Path $buildDir | Out-Null
$exe = Join-Path (Resolve-Path $buildDir).Path 'FileMeow.exe'
$argsList = @(
  '/nologo', '/utf8output', '/langversion:5', '/codepage:65001', '/platform:x64', '/optimize+', '/debug-',
  '/target:winexe', '/main:FileMeow.Native.Program', '/warn:4',
  ('/win32icon:' + (Join-Path $here 'FileMeow.ico')),
  ('/win32manifest:' + (Join-Path $here 'src\app.manifest')),
  ('/out:' + $exe)
) + $refs + $sources
Write-Host 'compiling FileMeow.exe ...'
& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }

if (Test-Path -LiteralPath $OutDir) { Remove-Item -LiteralPath $OutDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Copy-Item -LiteralPath $exe -Destination (Join-Path $OutDir 'FileMeow.exe') -Force
Copy-Item -LiteralPath (Join-Path $here 'src\FileMeow.exe.config') -Destination (Join-Path $OutDir 'FileMeow.exe.config') -Force
foreach ($dll in @('ScintillaNET.dll', 'PdfiumViewer.dll', 'pdfium.dll')) {
  Copy-Item -LiteralPath (Join-Path $here ('lib\' + $dll)) -Destination (Join-Path $OutDir $dll) -Force
}
foreach ($dll in @('Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll')) {
  Copy-Item -LiteralPath (Join-Path $webViewLib $dll) -Destination (Join-Path $OutDir $dll) -Force
}
$webViewLoader = Join-Path $webViewLib 'WebView2Loader.dll'
if (-not (Test-Path $webViewLoader)) {
  $webViewLoader = Join-Path $root 'webview2\sdk\runtimes\win-x64\native\WebView2Loader.dll'
}
Copy-Item -LiteralPath $webViewLoader -Destination (Join-Path $OutDir 'WebView2Loader.dll') -Force
# Original 1.1.2 SVG icon masks, pre-rendered as white PNGs and tinted by the
# native drawing code.  Kept outside the source tree's office-module copy.
$iconAssets = Join-Path $here 'assets\icons'
if (Test-Path -LiteralPath $iconAssets) {
  Copy-Item -LiteralPath $iconAssets -Destination (Join-Path $OutDir 'icons') -Recurse -Force
}
# Original 1.1.2 Windows file-type icons (word.ico, sheet.ico, slides.ico,
# markdown.ico, code.ico, ...). The installer registers these distinct
# DefaultIcons for Explorer; build.ps1 previously copied only the UI masks.
$typeIcons = Join-Path $root 'icons'
if (Test-Path -LiteralPath $typeIcons) {
  $outIcons = Join-Path $OutDir 'icons'
  New-Item -ItemType Directory -Force -Path $outIcons | Out-Null
  Get-ChildItem -LiteralPath $typeIcons -Filter '*.ico' -File | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $outIcons $_.Name) -Force
  }
}
if (-not $SkipDocs) {
  foreach ($dir in @('samples', 'templates')) {
    $src = Join-Path $root $dir
    if (Test-Path $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $OutDir $dir) -Recurse -Force }
  }
  foreach ($file in @('README.md', 'LICENSE', 'NOTICE', 'THIRD-PARTY-NOTICES.md')) {
    $src = Join-Path $root $file
    if (Test-Path $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $OutDir $file) -Force }
  }
}
# In-tab WebView2 Office assets.  Only the renderer/static runtime ships here:
# the WebView2 control runs inside FileMeow.exe against the system runtime (no
# bundled Chromium, no second FileMeow window, no companion executable).
if (-not $SkipOfficeModule) {
  $moduleOut = Join-Path $OutDir 'office-module'
  New-Item -ItemType Directory -Force -Path $moduleOut | Out-Null
  Copy-Item -LiteralPath (Join-Path $root 'public') -Destination (Join-Path $moduleOut 'public') -Recurse -Force
  Copy-Item -LiteralPath (Join-Path $root 'office') -Destination (Join-Path $moduleOut 'office') -Recurse -Force
  Copy-Item -LiteralPath (Join-Path $root 'webview2\bridge') -Destination (Join-Path $moduleOut 'bridge') -Recurse -Force
  Write-Host 'office-webview: in-tab WebView2 assets (system runtime, no bundled Chromium)'

  # Full Excel / PowerPoint editing: GenOffice's original main-process hosts
  # run under a private Node runtime in a loopback-only sidecar.  Node is only
  # loaded when a spreadsheet or presentation editor tab is opened.
  $hostCache = Join-Path $here 'office-host\cache'
  $hostNode = Join-Path $hostCache 'node.exe'
  $packageNode = (Get-Command node -ErrorAction SilentlyContinue | Select-Object -First 1)
  if (-not $packageNode) { throw 'Node.js 26 is required to build the Office edit host (run npm install first)' }
  if (-not (Test-Path -LiteralPath $hostNode)) { $hostNode = $packageNode.Source }
  & $packageNode.Source (Join-Path $here 'office-host\package.mjs') --out (Join-Path $moduleOut 'office-host') --node-exe $hostNode --node-license (Join-Path $here 'office-host\Node-LICENSE.txt')
  if ($LASTEXITCODE -ne 0) { throw "Office edit host packaging failed ($LASTEXITCODE)" }
}

$files = Get-ChildItem -LiteralPath $OutDir -Recurse -File
$bytes = ($files | Measure-Object -Property Length -Sum).Sum
Write-Host ("built: {0} files, {1:N2} MB -> {2}" -f $files.Count, ($bytes / 1MB), (Join-Path $OutDir 'FileMeow.exe'))

$report = [ordered]@{
  version = '2.1.0'; edition = 'Native'; builtAt = (Get-Date).ToString('o')
  files = $files.Count; bytes = $bytes
  exeBytes = (Get-Item (Join-Path $OutDir 'FileMeow.exe')).Length
  compiler = (& $csc 2>&1 | Select-Object -First 1)
}
$report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutDir 'build-info.json') -Encoding UTF8
