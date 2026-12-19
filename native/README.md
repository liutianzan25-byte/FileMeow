# FileMeow 2.1.0 Native

原生主程序位于此目录。主窗口、编辑器与文件工作台是 C# WinForms，不需要 Electron
运行时；`csc.exe`（.NET Framework 4.8）直接编译所有 C# 源文件。Markdown 预览在标签内
用系统 WebView2 承载原版 1.1.2 的 HTML 渲染器（`public/markdown.html` +
`public/js/markdown-embed.js`）；Word / Excel / PowerPoint 标签同样按需使用系统
WebView2。Excel 与 PowerPoint 的完整编辑会话、XLSX 字节引擎和 PPTX 编辑/保存引擎运行
在随程序分发的 Node `office-host` 中，WebView2 只承载编辑器 UI。代码、纯文本、PDF、
图片与归档不创建 WebView2，也不启动 Office 编辑宿主。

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
- `native/assets/icons/*.png` → `dist/FileMeow/icons/`（原版 SVG 文件类型图标掩码）
- `native/lib/{ScintillaNET,PdfiumViewer,pdfium}.dll` → 输出目录
- `native/lib/webview2/{Microsoft.Web.WebView2.Core,Microsoft.Web.WebView2.WinForms,WebView2Loader}.dll` → 输出目录
- `public/`（含新增的 `markdown.html`、`js/markdown-embed.js` 与原版 1.1.2 渲染资源）、`office/`、`webview2/bridge/` → 输出目录的 `office-module/`
- `native/office-host/` + `node_modules/@bitclub.ai/opendesk-office/dist/{main,sheets-main}.js` → `office-module/office-host/`（由 `package.mjs` 打包，并附带 `node.exe`、acorn、许可证）
- `samples/`、`templates/`、README、LICENSE、NOTICE → 输出目录

WebView2 SDK 的 3 个最小运行 DLL 已随 `native/lib/webview2` 保存（许可文件同目录），
所以构建不再需要 `webview2/sdk`（那是 `webview2/` 独立实验目录使用、被 `.gitignore`
忽略的 NuGet 解包）。如果该目录不在，构建脚本会回退到旧 SDK 位置以兼容旧工作区。

构建 `office-host` 的 Node 运行时来自 `native/office-host/cache/node.exe`（本地缓存，
不入 Git）；没有缓存时使用执行 `package.mjs` 的 Node 26。需要从源码重新准备缓存时，
把官方 `node.exe` 和其 LICENSE 放到该目录即可。发布包里自带 `office-host/node.exe`，
最终用户无需安装 Node。

## 标签内 Markdown 与 Office：原版渲染与完整编辑

### Markdown 预览对齐

- `src/Views/MarkdownPreview.cs`：每个 Markdown 标签内的预览控件是系统 `WebView2`，
  通过进程内 `OfficeWebHost` 的随机回环端口加载 `office-module/public/markdown.html`。
  文本与主题通过 WebView 消息传递；首次渲染完成后公开 `LastTableCount`、`LastScrollTop`、
  `LastError` 等诊断量供测试校验。缺少 WebView2 Runtime 或资源时显示明确的失败原因。
- `public/markdown.html` + `public/js/markdown-embed.js`：嵌入式宿主只渲染预览面板，复用
  1.1.2 原有 `public/js/render/markdown.js` 与 `css/markdown.css`，不重写 Markdown 解析
  或表格布局。`marked`、`DOMPurify`、`highlight.js`、提示框、任务列表、frontmatter 和
  `.md-table-wrap` 都与原版一致，因此表格、行内代码和主题色不会再次出现原生富文本近似
  导致的遮挡。预览 `keepScroll` 在重渲染时保留当前阅读位置，新打开则从首行开始。
- `src/UI/FileIcons.cs` 与 `native/assets/icons/`：按原版 `public/js/icons.js` 的扩展名 /
  文件名映射渲染同一套 SVG 图标（启动时由 `scripts/make-native-icons.cjs` 与
  `scripts/split-native-icons.py` 从原版图标生成掩码，运行时按主题着色）。标签、侧栏、
  快速打开、归档条目、欢迎页最近记录和命令面板统一使用文件类型图标。
- `src/Views/TextDocumentView.cs` 与 `src/UI/FindWidget.cs`：保留原生 Scintilla 源码编辑；
  分屏为左预览 54%、右源码 46%（原版 `--split-w: 46%` 的源码宽度）。`Ctrl+F` / `Ctrl+H`
  在预览时先切到源码，再在源码区右上角 18px 内边距处打开 402px 宽浮窗：查找、替换两行，
  匹配计数、Aa / ab / .* 开关、上下个、Esc/Enter/Tab 键位、匹配高亮、单次替换、全部替换
  与正则替换（`$1`、`$&`、`$$`）都在原生浮窗中实现；编辑后按 140 ms 防抖重算匹配。
  Markdown 预览中的键盘焦点由 WebView2 持有，`CoreWebView2Controller.AcceleratorKeyPressed`
  将 Ctrl+F/H/R/S/V 等应用快捷键转回原生命令，因此从预览按 Ctrl+H 会切换到源码并打开
  同一浮窗；`Ctrl+Alt+P` 打印也会从预览转发到原生打印命令。
- `src/UI/PrintPreviewForm.cs`、`MainForm.Print.cs`：复刻 1.1.2 的打印按钮（收藏星标右侧）与
  `Ctrl+Alt+P`。预览窗口是独立的系统标题栏窗口，用 WebView2 载入原版 `print.html`：
  Markdown 传 `.md-body`、TXT/代码传 `<pre class="print-pre">`、CSV/TSV 传横版
  `<div class="print-table">`、PDF 传 `{path}` 由原版 `print.js` + PDF.js 逐页绘制、HTML
  直接载入 `/preview/<path>`；随后用 `CoreWebView2.ShowPrintUI(Browser)` 打开浏览器级
  打印预览。它和页面预览在同一个窗口内，含真实分页缩略图、份数、页面范围、双面与打印机
  选择。`print.css` 的命名零边距页面 + 内容内边距避免浏览器注入日期/URL/页码。
  `FILEMEOW_PRINT_PDF_DIR` / `PEEK_PRINT_PDF_DIR` 使用 `PrintToPdfAsync` 输出实际打印作业，
  供 `--ui-test` / `--office-test` 在无阻塞环境下验证。Word 打印前注入 A4 白纸打印排版
  （隐藏 ribbon 与 `#fp-office-bar`，打印完成后恢复）后打开浏览器打印预览。Excel /
  PowerPoint 的打印按钮经 `OfficeEditHost.SendMenuCommand` 发回原版 `menu:action` /
  `slides:menu = print`，弹出各自原版页内打印对话框；点击其中的“打印”后，宿主覆盖
  `workbook:print` / `slides:print`，把 renderer 已经生成的分页 HTML（Excel）或逐页 PNG
  按原版版式重排的 HTML（PowerPoint，A4 横版逐页居中）排队，由原生 `PrintPreviewForm`
  的 `full` 模式接走并打开浏览器打印预览。`/api/office/push` 是宿主向渲染器发事件的新端点，
  `/api/office/print-job` 供 C# 取队列。这样不会打印实时编辑器的 ribbon/网格 UI。
- **进程生命周期**：`OfficeEditHost` 对 Excel/PPT 编辑器做引用计数；关闭最后一个完整编辑
  标签时释放 Node 宿主（`ReleaseEditor → Shutdown`），重新打开时自动启动。关闭 Office
  标签后对应 `office-webview` 的 browser/GPU/renderer 子进程也会退出。Markdown 预览在
  被另一标签隐藏或切到源码模式时调用 `CoreWebView2.TrySuspendAsync()`，显示时
  `Resume()`；这减少了后台活动，并让 Windows 在内存压力下回收其渲染器内存。只有在仍打开
  Markdown 标签时才会继续看到 `markdown-webview` 的 WebView2 进程，关闭它后这些子进程
  全部退出。
- 源码 / 代码 / TXT 共用的 Scintilla 行号栏对齐原版 CodeMirror：数值边距 32px（随位数
  每多一位加 7px）、同背景填充 7px、1px `--line-soft` 分隔，合起来 40px；行号使用与源码
  相同的字号（13px 基准）、`--txt-4` 颜色并右对齐；通过 `ExtraAscent` / `ExtraDescent`
  得到原版 43px（逻辑 21.5px）行距。三条边距的组合使 93 行测试文档的正文、行号右边界、
  首行基线都与 Electron 1.1.2 重拍图对齐。
- `native/installer/Setup.cs` 的 `Families` 注册原版 11 个 Windows 文件类型族（Word、
  Sheet、Slides、PDF、Markdown、Text、Web、Data、Code、Notebook、Archive）；构建时把
  根 `icons/*.ico` 复制到发布目录 `icons/`。安装器设置 `.ext\DefaultIcon`、家族 ProgID 与
  `HKCU\Software\FileMeow\IconBackup`，并像原版 `OverrideTypeIcons()` 一样按当前
  `UserChoice` 给关联 ProgID 设置对应的类型图标。还会移除旧实验版留在扩展名
  `ShellEx` 下、会让所有文件显示同一图标的两个遗留图标处理器 GUID。卸载时先从
  `IconBackup` 恢复第三方 ProgID 图标，再清理 FileMeow 自己的注册项。

### Office：完整编辑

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

1. `MainForm.CreateOfficeView` 只对 Office 三件套中受 WebView2 桥接支持的格式
   （docx、xlsx、xlsm、pptx）创建 `OfficeWebDocumentView`。办公三件套的原生只读视图
   （旧 `WordView` / `WorkbookView` / `SlidesView`）和 `WebView / 原生只读` 切换已删除；
   缺少 WebView2 Runtime 或资源时由视图显示可重试错误，不会回退到原生渲染。旧变体
   （doc、xls、ppt、docm、dotx、xltx、ods、pptm、potx 等）显示不支持的格式卡片。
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
   与未保存编辑都保留；标签栏不提供原生渲染切换。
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

PalettePanel、编辑器标题栏、原生界面以及 WebView 的精简工具栏使用同一字体族；纯文本
编辑器使用界面字体，源代码编辑器保留等宽字体。Markdown 预览与 Office 编辑器布局由各自
原版 CSS 字体栈控制。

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

Markdown 的预览 DOM 由原版 renderer 在 WebView2 内部布局，栅格化比例与主窗口的
`UiDpi.Scale` 同步，因此在 200% DPI 下使用 2× 物理像素输出。原版 1.1.2 的标题、引用、
提示框、代码块、任务列表和表格样式均由随包的 `app.css`、`markdown.css`、`preview.css`
直接控制；源码仍由 Scintilla 编辑，扫描与替换不依赖 Chromium。快速打开面板的 `Esc`
同时由 `MainForm.ProcessCmdKey` / `PreFilterMessage` 在全局拦截，点击面板之外的区域
也会关闭它。

### 回退与当前边界

- 若 `office-module/office-host` 不可用（例如开发者只构建了部分资源），Excel/PPT
  在 WebView2 内退回 `/office-embed.html` 的只读网页富预览（SheetJS + 原版逐页卡片）；
  这仍是 WebView 渲染而不是原生 Office 渲染，也不是完整编辑器。正式构建/安装包始终包含
  完整 `office-host`，因此 Word / Excel / PowerPoint 都进入前面的桥接完整编辑器。
- 不支持的 Office 变体（doc、xls、ppt、docm、dotx、xltx、ods、pptm、potx 等）显示
  「不支持 WebView2 桥接」的提示卡，不再有原生只读解析视图。
- 另存为对话框和系统文件/图片选择器尚未接到原生快捷键；原生 `Ctrl+S` 保存回原文件，
  编辑器内单元格/文本/形状/图片/幻灯片编辑、撤销重做均可使用。Excel / PowerPoint 原版
  页内打印对话框中的“打印为 PDF”按钮仍按取消处理；在后续 WebView2 打印预览里选择
  “另存为 PDF / Microsoft Print to PDF”即可导出同一份分页文档。
- 当前版本仍保留 `webview2/` 目录作为旧独立 WebView2 实验和桥接源码；正式入口是
  `native/` 和 `dist/FileMeow/FileMeow.exe`。

## 测试

所有测试入口都在 `Program.cs` 里先于单实例守卫处理，可直接在隔离环境中运行：

| 命令 | 检查数 | 内容 |
| --- | --- | --- |
| `FileMeow.exe --self-test <report> <repoRoot>` | 50 | 配置、历史/会话、编码、JSON、分类、Markdown、CSV、Office 提取器 |
| `FileMeow.exe --ui-test <outDir> <repoRoot>` | 31 | 原生 UI 回归；现代字体、设置、搜索、保存、会话恢复、Markdown 与 PDF 打印输出、隐藏预览挂起/恢复（Office 三件套由 `--office-test` 全程验证） |
| `FileMeow.exe --align-test <outDir> <repoRoot>` | 19 | 自建 Markdown 对齐文档的截图、DOM 尺寸、表格无裁切、预览中 Ctrl+H 转发、浮窗、行号栏与原版分屏比例校验 |
| `FileMeow.exe --office-test <outDir> <repoRoot>` | 33 | 标签内 WebView2 完整编辑：Excel 改单元格并保存、PowerPoint 改标题/加页/媒体/保存成 4 页 PPTX、Word 改字并保存、页内保存、主题、无原生渲染切换、Office 打印输出 |

`--align-test` 使用与 Electron 1.1.2 原版相同大小的 1466×859 逻辑窗口（本机 200% DPI
输出 2932×1718 原始截图），按同一脚本步骤打开 `samples/渲染对齐检查.md` 并输出
`native-md-01-top`、`native-md-02-table`、`native-md-03-wide-table`、
`native-md-04-source`、`native-md-05-find-replace`、`native-md-06-light`、
`native-md-07-split`（均有 `-full.png` 物理像素版）以及 `alignment-results.json`。
`artifacts/align-orig2/` 保留同一份最终测试文档在 Electron 1.1.2 中的重拍截图与 DOM
数据，供逐张人工或脚本对照；`artifacts/alignment-final/` 是最终验收输出。

`--office-test` 输出逐项日志、`result.txt`，以及 `01-excel-editor.png`、
`02-excel-editor-dirty.png`、`04-powerpoint-editor.png`、`07-word-webview.png`、
`10-word-webview-remains.png` 等截图。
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
