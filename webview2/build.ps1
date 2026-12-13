# Builds the WebView2 host without a .NET SDK, using the Framework compiler.
#   powershell -ExecutionPolicy Bypass -File webview2\build.ps1
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$out = Join-Path $here 'build'
New-Item -ItemType Directory -Force -Path $out | Out-Null

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

$sdk = Join-Path $here 'sdk\lib\net462'
$refs = @(
  'System.dll',
  'System.Core.dll',
  'System.Drawing.dll',
  'System.Windows.Forms.dll',
  'System.Web.Extensions.dll',
  'Microsoft.VisualBasic.dll',
  (Join-Path $sdk 'Microsoft.Web.WebView2.Core.dll'),
  (Join-Path $sdk 'Microsoft.Web.WebView2.WinForms.dll')
) | ForEach-Object { if ($_ -match '\\') { "/reference:$_" } else { "/reference:$_" } }

$common = @(
  '/nologo',
  '/langversion:5',
  '/optimize+',
  '/platform:x64'
)
$refArgs = $refs
$serverSrc = Join-Path $here 'src\Server.cs'

Write-Host 'compiling FileMeow.exe (WinForms + WebView2)'
& $csc @common /target:winexe "/out:$out\FileMeow.exe" @refArgs $serverSrc (Join-Path $here 'src\Program.cs')
if ($LASTEXITCODE -ne 0) { throw 'FileMeow.exe compile failed' }

Write-Host 'compiling FileMeowServer.exe (console test host)'
& $csc @common /target:exe "/out:$out\FileMeowServer.exe" @refArgs $serverSrc (Join-Path $here 'src\ServerMain.cs')
if ($LASTEXITCODE -ne 0) { throw 'FileMeowServer.exe compile failed' }

Copy-Item (Join-Path $sdk 'Microsoft.Web.WebView2.Core.dll') $out -Force
Copy-Item (Join-Path $sdk 'Microsoft.Web.WebView2.WinForms.dll') $out -Force
Copy-Item (Join-Path $here 'sdk\runtimes\win-x64\native\WebView2Loader.dll') $out -Force

# The wordDesktop shim is injected into every document by the host.
$bridge = Join-Path $here 'bridge'
if (Test-Path $bridge) {
  # Copy the contents: copying the folder into an existing destination nests it.
  $dest = Join-Path $out 'bridge'
  if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
  New-Item -ItemType Directory -Force -Path $dest | Out-Null
  Copy-Item (Join-Path $bridge '*') $dest -Recurse -Force
}

Get-ChildItem $out -File | Select-Object Name, @{n = 'KB'; e = { [math]::Round($_.Length / 1KB) } } | Format-Table -AutoSize
