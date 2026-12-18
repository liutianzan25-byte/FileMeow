# FileMeow 3.0 Native

原生主程序位于此目录。它不依赖 Electron 或 Node；`csc.exe`（.NET Framework 4.8）直接
编译所有 C# 源文件，运行只需要 Windows 自带的 .NET Framework 以及系统 WebView2 Runtime
（仅打开 Office 标签时使用）。仓库按原约定不提交 `office/`（GenOffice 运行时）和
`public/vendor/`（SheetJS、fflate 等第三方前端库）：构建前可从 Releases 的
`FileMeow-office-runtime.zip` 解压，并执行 `npm install` 生成 `public/vendor/`；
若工作区已有这两个目录则无需 Node。

## 构建

```powershell
# 只编译原生程序并组装 Office WebView2 静态资源
powershell -ExecutionPolicy Bypass -File native\build.ps1

# 同时生成安装包和卸载器
powershell -ExecutionPolicy Bypass -File native\build-installer.ps1
```

`build.ps1` 的输入/输出：

- `native/src/**/*.cs` + `webview2/src/Server.cs` → `dist/FileMeow/FileMeow.exe`
- `native/lib/{ScintillaNET,PdfiumViewer,pdfium}.dll` → 输出目录
- `native/lib/webview2/{Microsoft.Web.WebView2.Core,Microsoft.Web.WebView2.WinForms,WebView2Loader}.dll` → 输出目录
- `public/`、`office/`、`webview2/bridge/` → 输出目录的 `office-module/`
- `samples/`、`templates/`、README、LICENSE、NOTICE → 输出目录

WebView2 SDK 的 3 个最小运行 DLL 已随 `native/lib/webview2` 保存（许可文件同目录），
所以构建不再需要 `webview2/sdk`（那是 `webview2/` 独立实验目录使用、被 `.gitignore`
忽略的 NuGet 解包）。如果该目录不在，构建脚本会回退到旧 SDK 位置以兼容旧工作区。

## 标签内 Office WebView2

核心文件：

- `src/Views/OfficeWebDocumentView.cs`
  - `OfficeWebHost`：进程内启动 `webview2/src/Server.cs` 的 `HttpServer`，随机可用
    localhost 端口，提供 `/office/...` 静态资源、`/api/file`、`/api/raw`、`/api/office/*`
    RPC 与 SSE。`HttpServer` 只绑定 `127.0.0.1`，校验 Host，拒绝外部来源。
  - `OfficeWebDocumentView`：原生 `DocumentView` 的子类，内含一个
    `Microsoft.Web.WebView2.WinForms.WebView2` 控件；按需初始化系统 WebView2 环境。
- `../public/office-embed.html` + `../public/js/office-embed.js`
  - Excel 调用原版 `renderSheet`（SheetJS + grid），PowerPoint 调用原版 `renderPptx`
    （逐页卡片），只带页面内容，不带旧 FileMeow 的完整应用外壳。
- `../webview2/src/Server.cs`
  - Word 的完整 RPC 桥（文档字节一次性交接、保存回写、字体枚举等）继续复用；
    主题状态改成由原生程序通过 `SetOfficeTheme()` 写入并沿 SSE 推送给编辑器。

打开时序：

1. `MainForm.CreateOfficeView` 检查 `OfficeWebDocumentView.Supports(tab)`（docx、xlsx、
   xlsm、pptx）、`OfficeWebHost.IsAvailable()`（系统运行时 + 随包资源），通过才创建
   `OfficeWebDocumentView`；否则直接使用原生只读视图。
2. `OfficeWebDocumentView` 只在所在标签可见时初始化 WebView2，并注入 `bridge/*.js`。
   Word 指向 `/office/renderer/word.html?file=...`；Excel/PPT 指向 `/office-embed.html`。
3. Word 页面加载后注入 `public/js/render/compact/word.js` 的精简工具栏；宿主每 650 ms
   取 `window.__fpDocHash()` 与保存基线比较，更新原生 `IsDirty`、标签小黄点、状态栏和
   保存按钮。`__fpSave` 被轻量包装，页内点保存也会触发原生基线同步。
4. 原生 `Ctrl+S` → `OfficeWebDocumentView.SaveTo` → 页面 `__fpSave()` → GenOffice 通过
   `docs:save` RPC 原子写回原路径；宿主等待文件时间戳变化后重新取文档签名并清除未保存
   状态。关闭窗口/关闭标签前会同步当前签名，再走原有的保存 / 不保存 / 取消确认。
5. 切走标签不会销毁 WebView（`IsEvictable` 对 WebView Office 返回 false），所以撤销历史、
   光标/滚动位置和未保存修改都保留。每个 Office 标签的路径栏提供「WebView / 原生只读」，
   隐藏原生视图与原生只读视图可以互相切换。
6. 主题切换通过 `Palette.Changed` 传给 `OfficeWebHost.SetOfficeTheme()`；Word 通过
   `app:theme-changed` SSE 更新，Excel/PPT 的 `office-embed.js` 通过 `__officeSetTheme`
   更新 CSS 变量。

### 当前边界

按照选定的「按需 WebView2」方案，Word 恢复完整编辑；Excel / PowerPoint 当前恢复
FileMeow 原版的富预览（内容与原生只读视图相比是原 WebView 实现），但仍为只读。
原 Electron 主进程里 Excel 的会话/编辑日志引擎与 PowerPoint 的 deck 构建/写回引擎
尚未移植到 WebView2 宿主；它们在旧 WebView2 实验里也没有实现。需要编辑这两种格式时
仍可点路径栏的「外部打开」，或者继续使用归档的 Electron 版本。

不支持的 Office 变体（例如 docm、dotx、xltx、ods、pptm、potx）走原生只读解析视图；
它们不会加载 WebView2。

## 测试

所有测试入口都在 `Program.cs` 里先于单实例守卫处理，因此可直接在隔离环境中运行：

| 命令 | 检查数 | 内容 |
| --- | --- | --- |
| `FileMeow.exe --self-test <report> <repoRoot>` | 50 | 配置、历史/会话、编码、JSON、分类、Markdown、CSV、Office 提取器 |
| `FileMeow.exe --ui-test <outDir> <repoRoot>` | 30 | 原生 UI 回归；设置 `FILEMEOW_OFFICE_AUTO=0` 时使用原生 Office 视图 |
| `FileMeow.exe --office-test <outDir> <repoRoot>` | 24 | 标签内 WebView2 的 Excel/PPT/Word 端到端；真实编辑并保存 Word，验证磁盘内容和脏状态 |

`--office-test` 输出逐项日志、`result.txt`，以及 `01-excel-webview.png`、
`02-powerpoint-webview.png`、`03-word-webview.png` 等截图。测试使用独立的
`FILEMEOW_HOME`；WebView2 profile 在程序目录下 `userdata/office-webview`（正常安装
后优先在 `%LOCALAPPDATA%\FileMeow-WebView2\office-webview`）。`build.ps1` 每次重建
`dist/FileMeow` 时会清掉该测试 profile；`build-installer.ps1` 打包前也会排除
`userdata`。

运行 Office 端到端测试示例：

```powershell
$root = (Get-Location).Path
$env:FILEMEOW_HOME = Join-Path $root 'artifacts\office-home'
Remove-Item $env:FILEMEOW_HOME -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $env:FILEMEOW_HOME | Out-Null
& (Join-Path $root 'dist\FileMeow\FileMeow.exe') --office-test (Join-Path $root 'artifacts\office-shots') $root
```

（`FileMeow.exe` 是 `winexe`；在自动化 PowerShell 里可用 `Start-Process -Wait` 或
`cmd /c start "" /b ...` 并轮询输出目录的 `result.txt`。）

## 已知限制

- Excel / PowerPoint 的 WebView2 视图是富预览，不是完整编辑；见上文边界。
- Word 原生快捷键的「保存」写回原路径；另存为请用编辑器画面里的保存/另存为菜单。
- 当前版本仍保留 `webview2/` 目录作为旧独立宿主实验和 Office 桥接源码；正式入口是
  `native/` 和 `dist/FileMeow/FileMeow.exe`。
