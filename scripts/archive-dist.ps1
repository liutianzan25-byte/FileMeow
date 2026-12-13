# Zips the packaged folder so it can be copied to another machine as-is.
#
#   powershell -ExecutionPolicy Bypass -File scripts\archive-dist.ps1
param([string]$Out)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$dist = Join-Path $root 'webview2\dist\FileMeow'
if (-not (Test-Path $dist)) { throw 'package first: webview2\package.ps1' }

$version = '1.1.1'
try {
  $pkg = Get-Content (Join-Path $dist 'package.json') -Raw | ConvertFrom-Json
  if ($pkg.version) { $version = $pkg.version }
} catch { }
if (-not $Out) { $Out = Join-Path $root ("webview2\dist\FileMeow-webview2-" + $version + ".zip") }
if (Test-Path $Out) { Remove-Item $Out -Force }

Compress-Archive -Path (Join-Path $dist '*') -DestinationPath $Out -CompressionLevel Optimal
$zip = Get-Item $Out
$files = (Get-ChildItem $dist -Recurse -File).Count
"archive: {0}  ({1:N2} MB, {2} files)" -f $zip.FullName, ($zip.Length / 1MB), $files
