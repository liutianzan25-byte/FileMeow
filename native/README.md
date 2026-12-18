# FileMeow 2.0.1 Native

原生主程序位于此目录。主窗口与文件工作台是 C# WinForms，不需要 Electron 运行时；
`csc.exe`（.NET Framework 4.8）直接编译所有 C# 源文件。Word / Excel / PowerPoint
标签按需使用系统 WebView2；Excel 与 PowerPoint 的完整编辑会话、XLSX 字节引擎和
PPTX 编辑/保存引擎运行在随程序分发的 Node `office-host` 中，WebView2 只承载编辑器 UI。

仓库按原约定不提交 `office/`（GenOffice 运行时）和 `public/vendor/`（SheetJS、fflate
等第三方前端库）：构建前可从 Releases 的 `FileMeow-office-runtime.zip` 解压，并执行
`npm install` 生成 `public/vendor/`；若工作区已有这两个目录则无需联网。

## 构建

```powershell
# 只编译原生程序并组装 Office WebView2 资源 + Node 编辑宿主
powershell -ExecutionPolicy Bypass -File native\build.ps1

# 同时生成安装包和卸载器
powershell -ExecutionPolicy Bypass -File native\build-installer.ps1
```

`build.ps1` 的输入/输出：

- `native/src/**/*.cs` + `webview2/src/Server.cs` → `dist/FileMeow/FileMeow.exe`
- `native/lib/{ScintillaNET,PdfiumViewer,pdfium}.dll` → 输出目录
- `native/lib/webview2/{Microsoft.Web.WebView2.Core,Microsoft.Web.WebView2.WinForms,WebView2Loader}.dll` → 输出目录
- `public/`、`office/`、`webview2/bridge/` → 输出目录的 `office-module/`
- `native/office-host/` + `node_modules/@bitclub.ai/opendesk-office/dist/{main,sheets-main}.js` → `office-module/office-host/`（由 `package.mjs` 打包，并附带 `node.exe`、acorn、许可证）
- `samples/`、`templates/`、README、LICENSE、NOTICE → 输出目录

WebView2 SDK 的 3 个最小运行 DLL 已随 `native/lib/webview2` 保存（许可文件同目录），
所以构建不再需要 `webview2/sdk`（那是 `webview2/` 独立实验目录使用、被 `.gitignore`
忽略的 NuGet 解包）。如果该目录不在，构建脚本会回退到旧 SDK 位置以兼容旧工作区。

构建 `office-host` 的 Node 运行时来自 `native/office-host/cache/node.exe`（本地缓存，
不入 Git）；没有缓存时使用执行 `package.mjs` 的 Node 26。需要从源码重新准备缓存时，
把官方 `node.exe` 和其 LICENSE 放到该目录即可。发布包里自带 `office-host/node.exe`，
最终用户无需安装 Node。

## 标签内 Office：完整编辑

核心文件：

- `src/Views/OfficeWebDocumentView.cs`
  - `OfficeWebHost`：进程内启动 `webview2/src/Server.cs` 的 `HttpServer`，随机可用
    localhost 端口，提供 Word 的 `/office/...` 静态资源、`/api/office/*` RPC 与 SSE。
  - `OfficeWebDocumentView`：原生 `DocumentView` 子类，内含一个
    `Microsoft.Web.WebView2.WinForms.WebView2` 控件；按需初始化系统 WebView2 环境。
- `src/Views/OfficeEditHost.cs`
  - 管理器：按需启动 `node.exe office-host/host.mjs`，等待端口文件；Node 退出时清理；
    提供 status / save / close / theme / media HTTP 调用。`TEMP`/`TMP` 指向
    `userdata/office-edit/temp`，避免落回不可用的系统临时目录。
  - `office-host/host.mjs`：只监听 `127.0.0.1:4900+` 的本地 HTTP/SSE 服务：
    `/api/office/rpc`（原 `ipcRenderer.invoke`）、`/api/office/send`（原 `ipcRenderer.send`）、
    `/api/office/events`（原 `webContents.send` 事件）、`/api/office/status`、
    `/api/office/save`、`/api/office/close`、`/api/office/theme`、`/api/office/media`
    与 `/api/office/js-result`，同时负责 `/office/renderer/...` 静态文件。
    带 `--parent-pipe` 启动时监听 stdin；FileMeow 退出后宿主自动退出。
  - `office-host/electron-shim.mjs`：最小 Electron facade：`ipcMain` 注册表、
    `webContents` 按页面 token 合成、`app.getPath` 指向受控状态目录、协议表、
    `executeJavaScript` 反向桥。**不模拟 Chromium**，没有渲染窗口。
  - `office-host/browser-runtime.js`：文档开始时注入 WebView2，提供 `contextBridge` /
    `ipcRenderer` / `webFrame` / `webUtils` 的浏览器实现，再原样运行编译后的
    `office/preload/{sheets,slides}.cjs`；因此原编辑器全部 preload API 与校验逻辑都在。
  - `office-host/package.mjs`：复制 GenOffice `dist/main.js`、`dist/sheets-main.js` 并只改写
    其 `electron` 与 `^?asset` import，生成 `vendor/*.mjs`，复制 acorn 和 Node 运行时。

打开时序：

1. `MainForm.CreateOfficeView` 检查 `OfficeWebDocumentView.Supports(tab)`（docx、xlsx、
   xlsm、pptx）、`OfficeWebHost.IsAvailable()`（系统运行时 + 随包资源），通过才创建
   `OfficeWebDocumentView`；否则直接使用原生只读视图。`FILEMEOW_OFFICE_AUTO=0` 可供
   测试强制走原生。
2. `OfficeWebDocumentView` 只在所在标签可见时初始化 WebView2。Word 走 C# `HttpServer`，
   注入 `bridge/word-desktop-shim.js` 和 `compact/word.js`；Excel/PPT 启动 Node 宿主，
   导航到其 `/office/renderer/{sheets,slides}.html?file=...&hostPage=...`，并在文档开始
   注入 `browser-{sheets,slides}.js`。
3. 页面加载后注入 `public/js/render/compact/{word,sheets,slides}.js` 的精简工具栏。
   Word 的未保存状态用 `__fpDocHash()` 与保存基线比较；Excel 用宿主 `pending-edits`
   （来自渲染器自身的 `desktopApi.notifyPendingEdits`）；PowerPoint 用 `slides:is-dirty`。
   三条路径都会同步原生 `IsDirty`、标签黄点、状态栏与保存按钮。
4. 原生 `Ctrl+S` → `OfficeWebDocumentView.SaveTo`：
   - Word：页面 `__fpSave()` → GenOffice `docs:save` RPC 原子写回原路径。
   - PowerPoint：宿主直接调用原 `slides:save` 处理器写出 PPTX，并发出 `slides:host-saved`。
   - Excel：宿主向渲染器发送原 `menu:action = save`，渲染器提交自己的编辑日志后通过
     `desktopApi.saveWorkbookEdits` 写回；宿主 `pending-edits` 随之归零。
   三条路径都在写回前后设置 watcher 的自身写入窗口，等待文件时间戳变化与脏状态清零。
5. 关闭窗口/关闭标签前同步真实脏状态，再走原有保存 / 不保存 / 取消确认。切走标签不会
   销毁 WebView（`IsEvictable` 对 WebView Office 返回 false），撤销历史、光标/滚动位置
   与未保存编辑都保留。路径栏提供「WebView / 原生只读」切换。
6. 主题切换：Word 走 C# `SetOfficeTheme()` + `app:theme-changed` SSE；Excel/PPT 走 Node
   `/api/office/theme` 广播 `app:theme-changed`，页面 `data-theme` 同步切换。
7. 反向 `executeJavaScript`：PowerPoint 打开时要在渲染器里测字体宽度
   （`window.__genOfficeMeasureFontWidths`）。Node 发出 `__filemeow:exec` SSE，页面加载
   完成后求值并 POST 回 `/api/office/js-result`；`genoffice-slide-media://` 的图片地址在
   RPC 返回值里改写为同源 `/api/office/media?url=...`，因此真实 PPT 图片可正常显示。

### 界面字体与高 DPI

`Theme.cs` 的 `UiFonts` 在启动时探测字体：

- 正文/标题：`Segoe UI Variable Text` → `Segoe UI` → `Microsoft YaHei UI` → `Noto Sans SC`
  （与 1.1.2 的 CSS 栈顺序对齐；中文使用系统 GDI 字体链接）
- 等宽：`Cascadia Code` → `Cascadia Mono` → `Consolas`
- 图标：`Segoe Fluent Icons` → `Segoe MDL2 Assets`

Markdown 预览、原生 Office 回退视图、PalettePanel、编辑器标题栏以及 WebView 的精简
工具栏都使用同一字体族；纯文本编辑器使用界面字体，源代码编辑器保留等宽字体。

`app.manifest` 声明 PerMonitorV2，不再让 DWM 对整窗做位图放大。`UI/DpiScaling.cs`
中的 `UiDpi` 用启动时的系统 DPI 计算缩放因子（200% => 2）；`DpiControl` /
`DpiScrollableControl` / `DpiUserControl` / `DpiPanel` 子类继续用 96-DPI 逻辑坐标
编写，但边界转换到物理像素，并在 `WndProc` 中把鼠标坐标换算回逻辑坐标。每个
自绘 `OnPaint` 先 `UiDpi.BeginPaint(e.Graphics)`，GDI+ 图形走 2× 变换；
`UiDraw.Text` / `Icon` 则临时重置变换，在物理像素矩形上用 ClearType 绘制 GDI 文本。
`UiDraw.MeasureText` 在逻辑坐标与物理像素之间换算，保证排版宽度与字体度量一致。
`TextDocumentView` 的 Scintilla 边距、DataGridView 的行头/表头/列宽和内边距同样按
`UiDpi.Px` 缩放。`OfficeWebDocumentView` 把 `CoreWebView2Controller.RasterizationScale`
设为该缩放因子，因此 Word / Excel / PowerPoint 编辑器在 200% 屏上按原生 2× 像素栅格化。

Markdown 预览使用 `MarkdownPreview.Render` 的 `WM_SETREDRAW` 包裹：整篇富文本构建
期间不重绘，结束后统一恢复，并在新打开的预览上显式滚回首行。切换标签时只有预览宽度
变化才会重渲染，否则仅 `Invalidate()`，不再每次重复构建整篇 RichEdit 文档。快速打开
面板的 `Esc` 同时由 `MainForm.ProcessCmdKey` / `PreFilterMessage` 在全局拦截，点击
面板之外的区域也会关闭它。

### 回退与当前边界

- 若 `office-module/office-host` 不可用（例如开发者只构建了部分资源），Excel/PPT
  自动退回 `/office-embed.html` 的只读富预览（SheetJS + 原版逐页卡片），仍不是编辑器。
  正式构建/安装包始终包含完整 `office-host`。
- 不支持的 Office 变体（docm、dotx、xltx、ods、pptm、potx 等）走原生只读解析视图；
  不会加载 WebView2。
- 另存为对话框、打印和系统文件/图片选择器尚未接到原生快捷键；原生 `Ctrl+S` 保存回
  原文件，编辑器内单元格/文本/形状/图片/幻灯片编辑、撤销重做均可使用。
- 当前版本仍保留 `webview2/` 目录作为旧独立 WebView2 实验和桥接源码；正式入口是
  `native/` 和 `dist/FileMeow/FileMeow.exe`。

## 测试

所有测试入口都在 `Program.cs` 里先于单实例守卫处理，可直接在隔离环境中运行：

| 命令 | 检查数 | 内容 |
| --- | --- | --- |
| `FileMeow.exe --self-test <report> <repoRoot>` | 50 | 配置、历史/会话、编码、JSON、分类、Markdown、CSV、Office 提取器 |
| `FileMeow.exe --ui-test <outDir> <repoRoot>` | 30 | 原生 UI 回归；现代字体、设置、搜索、保存、会话恢复、原生 Office 回退 |
| `FileMeow.exe --office-test <outDir> <repoRoot>` | 32 | 标签内 WebView2 完整编辑：Excel 改单元格并保存、PowerPoint 改标题/加页/媒体/保存成 4 页 PPTX、Word 改字并保存、页内保存、主题、回退 |

`--office-test` 输出逐项日志、`result.txt`，以及 `01-excel-editor.png`、
`02-excel-editor-dirty.png`、`04-powerpoint-editor.png`、`07-word-webview.png` 等截图。
每张截图还会另存一张 `-full.png` 原始物理像素版本（本机 200% 缩放下为 3188×1988），
用于直接检查 ClearType 与 WebView2 的原生像素输出。
测试使用独立的 `FILEMEOW_HOME`；WebView2 profile 在程序目录下 `userdata/office-webview`
（正常安装后优先在 `%LOCALAPPDATA%\FileMeow-WebView2\office-webview`）。`build.ps1` 每次
重建 `dist/FileMeow` 时会清掉这些测试 profile；`build-installer.ps1` 打包前也会排除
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
