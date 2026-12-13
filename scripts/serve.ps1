# Starts the packaged WebView2 host service and prints a URL for browser-based
# testing (the editor bridge runs in any Chromium, not only WebView2).
#
#   powershell -ExecutionPolicy Bypass -File scripts\serve.ps1 [-Port 4850] [-Open]
#
# Ctrl+C stops the service.
param([int]$Port = 4850, [switch]$Open)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$dist = Join-Path $root 'webview2\dist\FileMeow'
$exe = Join-Path $dist 'FileMeowServer.exe'
$appRoot = $dist
if (-not (Test-Path $exe)) {
  $exe = Join-Path $root 'webview2\build\FileMeowServer.exe'
  $appRoot = $root
}
if (-not (Test-Path $exe)) { throw 'build the host first: webview2\build.ps1' }

$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
$env:FILEMEOW_WV2_PORTFILE = Join-Path $artifacts 'serve-port.txt'
$env:FILEMEOW_WV2_DATA = Join-Path $artifacts 'serve-data'

$stdout = Join-Path $artifacts 'serve.out'
$stderr = Join-Path $artifacts 'serve.err'
$server = Start-Process -FilePath $exe -ArgumentList $appRoot, $Port -PassThru -WindowStyle Hidden `
  -RedirectStandardOutput $stdout -RedirectStandardError $stderr

try {
  $ready = $false
  for ($i = 0; $i -lt 40; $i++) {
    Start-Sleep -Milliseconds 250
    & curl.exe -s --max-time 2 -o NUL "http://127.0.0.1:$Port/api/bootstrap" 2>$null
    if ($LASTEXITCODE -eq 0) { $ready = $true; break }
  }
  if (-not $ready) {
    Get-Content $stderr -ErrorAction SilentlyContinue | Select-Object -Last 10
    throw 'server did not start'
  }

  $sample = Join-Path $appRoot 'samples\test-report.docx'
  $editor = "http://127.0.0.1:$Port/devtest?file=" + [uri]::EscapeDataString($sample)
  Write-Host ""
  Write-Host "FileMeow service:  http://127.0.0.1:$Port/"
  Write-Host "Office bridge test: $editor"
  Write-Host ""
  Write-Host "Open the bridge-test URL in Edge/Chrome: it loads the Word editor in a frame"
  Write-Host "with the same shim the WebView2 host injects and reports whether it mounted."
  Write-Host "Ctrl+C stops the service."
  if ($Open) { Start-Process $editor }
  Wait-Process -Id $server.Id
}
finally {
  if ($server -and -not $server.HasExited) { Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue }
}
