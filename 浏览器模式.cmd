@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
title FileMeow 浏览器模式

if not exist "public\vendor\marked.esm.js" call node scripts\copy-vendor.mjs
set PEEK_OPEN=1
node server\index.js
pause