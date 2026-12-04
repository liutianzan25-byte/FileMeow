@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
title FileMeow

if not exist "public\vendor\marked.esm.js" (
  echo  [FileMeow] 正在准备前端依赖…
  call node scripts\copy-vendor.mjs
)

if exist "node_modules\electron\dist\electron.exe" (
  start "" "node_modules\electron\dist\electron.exe" .
  exit /b 0
)

echo.
echo  [FileMeow] 未检测到桌面运行时，改用浏览器模式启动…
echo.
set PEEK_OPEN=1
node server\index.js
pause