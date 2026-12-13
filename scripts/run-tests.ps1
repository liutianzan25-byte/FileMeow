# One-command verification for the WebView2 host.
#
#   powershell -ExecutionPolicy Bypass -File scripts\run-tests.ps1 [-Port 4839]
#
# Starts FileMeowServer.exe from webview2\dist\FileMeow (falling back to
# webview2\build), waits for /api/bootstrap, then runs the three contract tests:
#   test-static-assets.mjs, test-ui-api.mjs, office-bridge/test-shim.mjs
# ASCII only on purpose: Windows PowerShell 5.1 reads .ps1 as ANSI.
param([int]$Port = 4839)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$dist = Join-Path $root 'webview2\dist\FileMeow'
$build = Join-Path $root 'webview2\build'
$exe = Join-Path $dist 'FileMeowServer.exe'
$appRoot = $dist
if (-not (Test-Path $exe)) {
  $exe = Join-Path $build 'FileMeowServer.exe'
  $appRoot = $root
}
if (-not (Test-Path $exe)) { throw 'build the host first: webview2\build.ps1' }

$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
$env:FILEMEOW_WV2_PORTFILE = Join-Path $artifacts 'test-port.txt'
$env:FILEMEOW_WV2_DATA = Join-Path $artifacts 'test-data'
$env:FILEMEOW_SAVE_DIR = Join-Path $artifacts 'test-save'
$env:FILEMEOW_NEWFILE_DIR = Join-Path $artifacts 'test-newfile'

$work = Join-Path $artifacts 'test-work'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force -Path $work | Out-Null

$stdout = Join-Path $artifacts 'test-server.out'
$stderr = Join-Path $artifacts 'test-server.err'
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
    throw 'server did not answer /api/bootstrap'
  }

  $base = "http://127.0.0.1:$Port"
  $preload = Join-Path $root 'node_modules\@bitclub.ai\opendesk-office\dist\vendor\apps\docs\src\preload\index.ts'
  $results = @()
  foreach ($test in @(
    @{ name = 'DOM ids'; script = 'scripts\audit-dom-ids.mjs'; args = @($root) },
    @{ name = 'channels'; script = 'scripts\office-bridge\audit-channels.mjs'; args = @($preload, (Join-Path $root 'webview2\src\Server.cs')); requires = $preload },
    @{ name = 'static assets'; script = 'scripts\test-static-assets.mjs'; args = @($base) },
    @{ name = 'UI API'; script = 'scripts\test-ui-api.mjs'; args = @($base, $work) },
    @{ name = 'office bridge'; script = 'scripts\office-bridge\test-shim.mjs'; args = @($base, (Join-Path $root 'samples\test-report.docx')) }
  )) {
    Write-Host ""
    Write-Host ("== " + $test.name + " ==")
    if ($test.requires -and -not (Test-Path $test.requires)) {
      Write-Host ("skipped: " + $test.requires + " not installed")
      $results += [pscustomobject]@{ Test = $test.name; Exit = 0 }
      continue
    }
    & node (Join-Path $root $test.script) @($test.args)
    $code = $LASTEXITCODE
    $results += [pscustomobject]@{ Test = $test.name; Exit = $code }
  }

  Write-Host ""
  $results | Format-Table -AutoSize
  $failed = @($results | Where-Object { $_.Exit -ne 0 })
  if ($failed.Count -gt 0) {
    Write-Host ("FAILED: " + (($failed | ForEach-Object { $_.Test }) -join ', '))
    exit 1
  }
  Write-Host 'ALL TESTS PASSED'
  exit 0
}
finally {
  if ($server -and -not $server.HasExited) { Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue }
}
