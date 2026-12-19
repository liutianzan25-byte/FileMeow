#requires -Version 3
<#
  Builds the per-user installer (FileMeow-2.1.1.exe) and its compact Uninstall.exe.
  The setup executable embeds a compressed copy of dist\FileMeow and needs only
  the .NET Framework 4.8 runtime that ships with Windows 10/11.
#>
[CmdletBinding()]
param([switch]$SkipAppBuild)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$dist = Join-Path $root 'dist\FileMeow'
if (-not $SkipAppBuild) {
  & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'build.ps1')
  if ($LASTEXITCODE -ne 0) { throw "native build failed ($LASTEXITCODE)" }
}
if (-not (Test-Path (Join-Path $dist 'FileMeow.exe'))) { throw 'dist\FileMeow missing; run native\build.ps1 first.' }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$setupSrc = Join-Path $here 'installer\Setup.cs'
$build = Join-Path $here 'installer\build'
New-Item -ItemType Directory -Force -Path $build | Out-Null
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll') | ForEach-Object { '/r:' + $_ }
$common = @('/nologo','/utf8output','/langversion:5','/codepage:65001','/platform:x64','/optimize+','/debug-','/target:winexe',('/win32icon:' + (Join-Path $here 'FileMeow.ico')),('/win32manifest:' + (Join-Path $here 'src\app.manifest')))

Write-Host 'compiling Uninstall.exe ...'
$uninstallOut = Join-Path $dist 'Uninstall.exe'
& $csc @common @refs ('/out:' + $uninstallOut) $setupSrc
if ($LASTEXITCODE -ne 0) { throw "Uninstall.exe compile failed ($LASTEXITCODE)" }

foreach ($rel in @('userdata', 'office-module\userdata')) {
  $userData = Join-Path $dist $rel
  if (Test-Path -LiteralPath $userData) { Remove-Item -LiteralPath $userData -Recurse -Force }
}
$payload = Join-Path $build 'payload.zip'
if (Test-Path -LiteralPath $payload) { Remove-Item -LiteralPath $payload -Force }
Write-Host 'compressing payload ...'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($dist, $payload, [IO.Compression.CompressionLevel]::Optimal, $false)

$outDir = Join-Path $root 'installer-out'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$setupOut = Join-Path $outDir ('FileMeow-' + '2.1.1' + '.exe')
Write-Host 'compiling embedded setup ...'
$resourceArg = '/resource:' + $payload + ',FileMeow.Payload.zip'
& $csc @common @refs $resourceArg ('/out:' + $setupOut) $setupSrc
if ($LASTEXITCODE -ne 0) { throw "Setup compile failed ($LASTEXITCODE)" }
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $setupOut).Hash.ToLowerInvariant()
Set-Content -LiteralPath (Join-Path $outDir 'SHA256SUMS.txt') -Value ($hash + '  ' + (Split-Path -Leaf $setupOut)) -Encoding ASCII
$s = Get-Item -LiteralPath $setupOut
$d = Get-ChildItem -LiteralPath $dist -Recurse -File | Measure-Object Length -Sum
Write-Host ("installer: {0:N2} MB -> {1}" -f ($s.Length / 1MB), $setupOut)
Write-Host ("payload : {0:N2} MB; installed files {1}, {2:N2} MB" -f ((Get-Item $payload).Length / 1MB), $d.Count, ($d.Sum / 1MB))
Write-Host ("sha256  : {0}" -f $hash)
