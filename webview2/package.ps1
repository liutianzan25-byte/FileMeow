# Assembles a standalone FileMeow folder for the WebView2 host.
#   powershell -ExecutionPolicy Bypass -File webview2\package.ps1
# Kept ASCII-only on purpose: Windows PowerShell 5.1 reads .ps1 as ANSI, so the
# Chinese launcher/readme live as data files under webview2\assets instead.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$build = Join-Path $here 'build'
$assets = Join-Path $here 'assets'
$out = Join-Path $here 'dist\FileMeow'

if (-not (Test-Path (Join-Path $build 'FileMeow.exe'))) {
  throw 'run webview2\build.ps1 first'
}

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force -Path $out | Out-Null

Copy-Item "$build\*" $out -Recurse -Force
Copy-Item (Join-Path $root 'public') $out -Recurse -Force
Copy-Item (Join-Path $root 'templates') $out -Recurse -Force
Copy-Item (Join-Path $root 'samples') $out -Recurse -Force
Copy-Item (Join-Path $root 'package.json') $out -Force
# The GenOffice renderer (Word/Excel/PPT editors) is what the bridge drives.
# Ship it when present; without it the app falls back to read-only previews.
if (Test-Path (Join-Path $root 'office')) {
  Copy-Item (Join-Path $root 'office') $out -Recurse -Force
}
Copy-Item (Join-Path $assets '*') $out -Force

$files = Get-ChildItem $out -Recurse -File
"packaged: {0:N0} files, {1:N2} MB" -f $files.Count, (($files | Measure-Object Length -Sum).Sum / 1MB)
$files | Sort-Object Length -Descending | Select-Object -First 5 @{n = 'MB'; e = { [math]::Round($_.Length / 1MB, 2) } }, @{n = 'Path'; e = { $_.FullName.Replace($out + '\', '') } } | Format-Table -AutoSize
