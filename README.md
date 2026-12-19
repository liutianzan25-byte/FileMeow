<div align="center">

<img src="public/icon.png" width="96" alt="FileMeow" />

# FileMeow

**Universal File Viewer**

*One place for all your files.*

轻量 · 统一 · 高效

Multi-format Preview · Recent Files · Favorites · Lightweight Editing

</div>

---

> **当前主线：FileMeow 2.1.1 Native**。主窗口、编辑器与文件工作台使用原生
> .NET WinForms；Markdown 预览在原版同源 HTML 渲染器中呈现，由标签内按需加载的系统
> WebView2 承载；Word / Excel / PowerPoint 标签页同样只在标签内使用系统 WebView2。
> 不捆绑 Chromium，不启动第二个 FileMeow 窗口。
>
> 旧的 Electron 1.1.2 版本和更早的 Rust 2.0 实验都只作为归档保留：
> tag `v1.1.2-electron-backup` / tag `v2.0.0-fail`。失败复盘见
> [docs/filemeow-2.0-postmortem.md](docs/filemeow-2.0-postmortem.md)。
>
> 版本更新记录：[2.1.1](docs/release-notes/v2.1.1.md) ·
> [2.1.0](docs/release-notes/v2.1.0.md) ·
> [2.0.1（重写，含与 1.1.2 的对比）](docs/release-notes/v2.0.1.md)。

FileMeow 是一个**轻量化文件工作台**（Lightweight File Workspace）。它把文件打开、
查看、轻编辑和小范围工作区管理放在一个安静、快速、低占用的窗口里，而不是把一整套
办公套件搬进内存。

## 功能

| 类别 | 格式 | 能力 |
| --- | --- | --- |
| Markdown | `.md` `.markdown` `.mdx` | 原版同源预览 / Scintilla 源码 / 分屏、大纲、任务列表、表格与查找替换 |
| 源代码 | 60+ 语言 | Scintilla 高亮、行号、折叠、查找替换、多标签独立撤销历史 |
| 文本 / JSON | `.txt` `.log` `.json` `.jsonc` | 编码检测、原子写回、JSON 高亮 |
| CSV / TSV | `.csv` `.tsv` | 表格网格、排序、筛选、编辑写回 |
| Word | `.docx` | 标签内 WebView2 桥接 + GenOffice 完整编辑器（标题、段落、表格、格式、保存） |
| Excel | `.xlsx` `.xlsm` | 标签内 WebView2 桥接 + Univer 完整编辑器：单元格、公式、格式、工作表与保存 |
| PowerPoint | `.pptx` | 标签内 WebView2 桥接 + GenOffice 完整编辑器：幻灯片、文本、形状、图片、备注与保存 |
| PDF | `.pdf` | PDFium 原生分页渲染；顶栏 `+ / − / 当前页/总页数`，点击页码跳转，`Ctrl+H` 高亮查找 |
| 图片 | `.png` `.jpg` `.jpeg` `.gif` `.bmp` `.webp` `.ico` `.tif` `.tiff` | 原生图片视图、缩放、适应窗口 |
| 压缩包 | `.zip` `.jar` `.war` `.ear` `.nupkg` `.apk` `.tar` `.gz` `.tgz` | 条目树、文本条目预览 |
| Notebook / HTML / 其他 | `.ipynb` `.html` `.htm` 等 | JSON 源码 / 受控只读预览 |

### 文件工作台

- 标签栏：中键 / 右键关闭、`Ctrl+Tab` / `Ctrl+1…9` 切换、未保存黄点。
- `Ctrl+O` 打开文件、`Ctrl+P` 快速打开、`Ctrl+Shift+P` 命令面板、`Ctrl+S` 保存。
- 标签栏收藏星标右侧是打印按钮（`Ctrl+Alt+P`）：Markdown / 文本 / 代码 / CSV / PDF /
  HTML 在一个打印预览窗口内显示真实分页并打开 WebView2 浏览器级打印预览；Word 使用去工具栏的
  A4 打印排版；Excel / PowerPoint 打开各自原版的页内打印对话框（分页缩略图、页面范围、
  纸张/方向/缩放等），确认后把它生成的分页文档交给同一个 WebView2 打印预览。
- 收藏夹、最近打开与标签会话恢复；保留范围在 设置 → 历史记录与恢复 中调整。
- 窗口四边与四角可拖拽调整宽高（由原生窗口边框处理，内嵌的 WebView2、Scintilla、PDFium
  不会挡住右侧等边缘的缩放光标），最窄可缩至约半屏再窄 50 个逻辑像素；左侧栏分隔线、
  Markdown 预览/源码分隔线可拖动，
  双击恢复默认宽度，并在下次启动时恢复上次的宽窄设置。
- 资源管理器默认关闭，`Ctrl+B` / `Ctrl+Shift+E` 按需打开；支持全文搜索和工作区。
- 深色 / 浅色主题 `Ctrl+Shift+L`，主题会同步到 WebView Office 页面。
- 设置与 1.x 的 `~/.qoder-file-meow/config.json` 兼容，保留收藏、最近和会话。

## 2.1.1 Native 架构

```text
native/                 C# WinForms 主程序（不是 Electron）
  src/Core/             分类、编码、配置、历史、Office 归档解析（构建自测与保存校验）
  src/UI/               自绘标题栏、标签、侧栏、设置、快捷操作与测试入口
  src/Views/            Scintilla、PDFium、图片、Markdown/CSV、Office WebView2 宿主
    MarkdownPreview.cs           标签内系统 WebView2 + 原版 1.1.2 Markdown 渲染器
    OfficeWebDocumentView.cs   标签内 WebView2 Office 宿主
    OfficeEditHost.cs          按需启动/管理的 Node Office 编辑宿主
  installer/Setup.cs    单文件安装器 / 卸载器
native/office-host/     Node 编辑宿主、Electron 兼容 facade 与 preload 桥
native/lib/             ScintillaNET、PDFium 与 WebView2 SDK 的最小运行依赖
native/src/Hosting/Server.cs  进程内本地 HTTP 服务与 Word RPC 桥
native/assets/bridge/         GenOffice 的 WebView2 preload 兼容层
public/office-embed.html + public/js/office-embed.js
                        Excel / PowerPoint 无编辑宿主时的只读富预览回退页
office/                 GenOffice 渲染运行时（发布包携带，源码仓库不入库）
samples/                各格式示例
```

### WebView2 渲染：按需、在标签内

- 只有打开 Markdown 标签或受支持的 Office 标签才会初始化 WebView2；代码、纯文本、
  PDF、图片、归档与其余原生格式不创建浏览器控件，也不启动 Office 编辑宿主。
- **Markdown 与原版 1.1.2 同源**：预览直接复用仓库内原版的 `marked` / `DOMPurify` /
  `highlight.js`、`markdown.css` 与 `public/js/render/markdown.js`，通过回环地址加载
  `markdown.html`。标题、引用、提示框、代码块、frontmatter、任务列表和表格因此使用与
  Electron 原版相同的布局规则；表格在圆角横向滚动容器里排布，单元格内容正常换行而不再
  互相遮挡。源码编辑仍由原生 Scintilla 完成，Ctrl+H 是原版式样的原生浮窗。
- **Word**：加载 `/office/renderer/word.html`，注入 `bridge/word-desktop-shim.js` 与
  精简工具栏，直接复用 GenOffice 编辑器；打开、编辑、保存回原路径、脏状态和关闭
  前的保存提示都走同一条桥。
- **Excel / PowerPoint**：加载 GenOffice 的完整 `sheets.html` / `slides.html` 编辑器。
  原 Electron 主进程里的会话、XLSX 字节引擎、PPTX 编辑/保存引擎在独立的 Node
  `office-host` 中运行（只监听 127.0.0.1）；WebView2 中的原 preload API 通过
  HTTP/SSE 与它通信。单元格/公式编辑、文本/形状/图片/幻灯片编辑、撤销重做、保存、
  未保存提示都可用；不加载 Electron 或 Chromium 运行时。
- **按需运行**：Markdown 预览只初始化系统 WebView2，不启动 Node；Excel/PPT 首次打开时
  才启动按需 Node 编辑宿主，关闭最后一个 Excel/PPT 标签后立即停掉该宿主的 Node 进程，
  下次需要时透明重启。Word 只使用 C# 宿主，不启动 Node；其余原生格式不创建浏览器或编辑
  宿主进程。关闭 Office 标签会释放其 WebView；被标签切换或源码模式隐藏的 Markdown 预览
  会调用 WebView2 的挂起接口，重新显示时恢复。
- **不另开窗口**：WebView2 控件属于当前原生标签，切换标签会保留实时编辑器状态。
- **不再保留原生 Office 渲染**：`WordView`、`WorkbookView`、`SlidesView` 以及
  「WebView / 原生只读」切换均已删除。`.docx`、`.xlsx`、`.xlsm`、`.pptx` 统一进入
  标签内 WebView2 桥接；WebView2 Runtime 或资源不可用时显示可重试的错误提示，
  不会回退到原生视图。旧式 `.doc`、`.xls`、`.ppt`、`.odt` 等变体显示「不支持 WebView2
  桥接」的提示卡。若开发构建缺少 `office-host`，Excel / PowerPoint 仍使用
  `office-embed.html` 的 WebView2 只读网页富预览（不是原生渲染，也不是完整编辑器）；
  正式构建与安装包始终携带完整编辑宿主。
- **界面字体**：原生界面、Office 精简工具栏与代码编辑使用现代字体栈：
  与原版 1.1.2 的 CSS 顺序对齐：Segoe UI Variable Text → Segoe UI → Microsoft YaHei UI
  → Noto Sans SC（中文由系统字体链接回退）；等宽字体 Cascadia Code → Cascadia Mono →
  Consolas；图标使用 Segoe Fluent Icons → Segoe MDL2 Assets。纯文本编辑使用界面字体，
  源代码保持等宽字体。
- **高 DPI 清晰渲染**：主程序声明 PerMonitorV2，启动时按系统 DPI 缩放；所有自绘控件在
  96-DPI 逻辑坐标中布局，再以物理像素绘制，WebView2 的栅格化比例同步到系统缩放。
  在 200% 显示器上，界面和 Word / Excel / PowerPoint 内容都以 3200×2000 物理像素
  渲染，不再由 DWM 把 1600×1000 的位图放大成“蒙了一层布”的效果。
- **预览 / 源码 / 分屏**：模式切换位于标签栏右侧，顺序为眼睛图标 Preview、源码、分屏，
  旁边的星标收藏当前文件。分屏与 1.1.2 一致为左侧预览 54%、右侧源码 46%；模式切换
  保留预览阅读位置，源码编辑后的分屏预览按 240 ms 防抖刷新。Markdown、源代码与 TXT
  共用的源码行号栏按原版 CodeMirror 校准：40px 总宽、行号与正文同字号并使用低对比
  `--txt-4`、43px 行高，续行与首行保持同一正文左边界。快速打开面板支持全局 `Esc`
  与点击外部关闭。
- **打印**：收藏星标右侧的打印机按钮与 `Ctrl+Alt+P` 对应原版 `printActive()`。Markdown
  发送预览产生的 `.md-body`；文本/代码发送转义后的 `print-pre`；CSV/TSV 发送横版
  `.grid-table`；PDF 通过原版 `print.js` 按页渲染；`.html` 直接以 `/preview/` 载入原始
  页面。打印结果复用原版 `print.css` 的纸张规则；预览窗口使用 `CoreWebView2.ShowPrintUI(Browser)`
  打开浏览器级打印预览（含真实页面缩略图、份数、页面范围、双面与打印机选择），替换了
  不支持预览且会在预览窗口之上再弹一个窗口的 Windows 系统对话框。`print.css` 用零边距的
  命名页面并以内边距留白，避免 Chromium 在预览中注入日期、文件 URL 和页码。Word 打印时
  临时切换为 A4 白纸排版（隐藏原版编辑器 ribbon 与 FileMeow 的页内工具条），打印完成后恢复
  原界面。Excel / PowerPoint 的打印按钮把原版的 `menu:action/menu:command` 转发给当前
  渲染器，显示其原有打印预览；点“打印”后，renderer 生成的分页 HTML（PowerPoint 为逐页
  PNG 排成 A4 横版讲义）进入同一个浏览器打印预览，不再直接把带编辑器 chrome 的页面交给
  系统打印。`FILEMEOW_PRINT_PDF_DIR` / `PEEK_PRINT_PDF_DIR` 是离线验证钩子：设置后以
  `PrintToPdfAsync` 输出真实 PDF 而不弹出打印对话框。
- **当前边界**：另存为对话框和图片文件选择器尚未接到原生快捷键；`Ctrl+S` 保存回原文件、
  工具栏保存、页面内选图插入及其余编辑命令均走完整编辑器链路。Excel / PowerPoint 原版
  页内打印对话框里的“打印为 PDF”按钮按取消处理，可在随后的 WebView2 浏览器打印预览里
  选择“另存为 PDF / Microsoft Print to PDF”导出同一份分页文档。

更细的实现与验证说明见 [native/README.md](native/README.md) 和
[docs/office-bridge.md](docs/office-bridge.md)。

## 构建与运行

要求：Windows 10/11 x64、.NET Framework 4.8（Windows 自带）。构建使用系统自带的
`csc.exe` 与 Node 26（用于打包 `office-host`，随发布包附带 `node.exe`），不需要
.NET SDK 或 NuGet。仓库按原约定不提交 `office/` 和 `public/vendor/`：如果工作区里
还没有，先从 Releases 的 `FileMeow-office-runtime.zip` 解压并执行 `npm install`
（或从已构建工作区复制这些目录）。打开 Markdown 预览或 Office 标签时另需系统
**WebView2 Runtime**（Windows 11 通常已自带，Windows 10 可从 Microsoft 安装
Evergreen Runtime）；缺少时 Markdown 与 Office 都显示明确的提示和重试入口，不回退到
原生 Office 渲染。

```powershell
# 编译并组装 dist\FileMeow（原生 exe + Markdown/Office WebView2 资源 + Node 编辑宿主）
powershell -ExecutionPolicy Bypass -File native\build.ps1

# 生成安装包 installer-out\FileMeow-2.1.1.exe（自带负载与卸载器）
powershell -ExecutionPolicy Bypass -File native\build-installer.ps1

# 运行
dist\FileMeow\FileMeow.exe
```

安装版安装到 `%LOCALAPPDATA%\Programs\FileMeow`，创建开始菜单快捷方式并注册「打开
方式」；同时按原版 1.1.2 的 11 个类型族注册 Windows 文件关联图标（Markdown、文本、
Word、表格、演示、PDF、网页、数据、代码、Notebook、压缩包，资源来自仓库 `icons/*.ico`）。
安装器会移除旧实验版遗留的统一 `ShellEx` 图标处理器，并按原版逻辑覆盖当前 `UserChoice`
所选 ProgID 的每用户图标（原始值备份到 `HKCU\Software\FileMeow\IconBackup`，卸载时恢复）。
升级会替换旧 Electron 文件并保留设置、收藏和最近记录。卸载可在 Windows
设置 → 应用 中进行，或运行安装目录里的 `Uninstall.exe --uninstall`。

## 验证

测试入口直接编译在原生程序里，使用隔离的用户目录即可不碰真实配置：

```powershell
# 52 项核心单元测试
dist\FileMeow\FileMeow.exe --self-test artifacts\selftest.txt .

$env:FILEMEOW_HOME = (Join-Path (Get-Location) 'artifacts\ui-home')
dist\FileMeow\FileMeow.exe --ui-test artifacts\ui-shots .

# 19 项 Markdown 对齐截图与 DOM/几何校验（自建文档 samples\渲染对齐检查.md）
$env:FILEMEOW_HOME = (Join-Path (Get-Location) 'artifacts\align-home')
dist\FileMeow\FileMeow.exe --align-test artifacts\align-shots .

$env:FILEMEOW_HOME = (Join-Path (Get-Location) 'artifacts\office-home')
dist\FileMeow\FileMeow.exe --office-test artifacts\office-shots .
```

- `--ui-test`：57 项原生 UI 回归（Markdown、源码、PDF 顶栏缩放/翻页/高亮查找、状态栏
  文件大小、窗口四边/四角及内嵌表面边缘命中、窗口与分栏宽度、设置、搜索、保存、会话恢复、Markdown/PDF 打印输出、
  隐藏 Markdown 预览挂起与恢复等；
  Office 三件套由独立的 `--office-test` 全程在 WebView2 中验证）。
- `--office-test`：33 项标签内 WebView2 端到端检查（Excel 真实改单元格并保存写回、
  PowerPoint 真实加页并保存为 4 页 PPTX、媒体图片加载、Word 真实插入文字并保存、
  页内保存按钮、标签切换保留状态、主题联动、无原生渲染切换、Office 页面打印输出）。
- `--align-test`：19 项对齐校验，以 `samples\渲染对齐检查.md` 打开预览、表格定位、
  宽表容器、预览中 Ctrl+H 转发、源码、查找替换浮窗、浅色主题与左右分屏，并保存
  200% DPI 全尺寸截图；源码/代码/TXT 共用的 Scintilla 行号栏还校验 40px 总宽、同字号
  行号、`--txt-4` 低对比色与 43px 行距等原版 CodeMirror 度量。
- 三个 UI 测试入口都会截图并把结果写到指定目录（`result.txt` 与测试日志）。

## License

[Apache License 2.0](LICENSE)。Copyright 2026 FileMeow contributors。

FileMeow 的 Office 编辑能力基于 [GenOffice](https://gitcode.com/IntelliOS/GenOffice) /
OpenDesk（Apache-2.0，Copyright 2026 Mainfunc, Inc. 与 BitClub），详见 [NOTICE](NOTICE)。
WebView2 SDK 的许可文本位于 [native/lib/webview2/NOTICE.txt](native/lib/webview2/NOTICE.txt)
和 [native/lib/webview2/LICENSE.txt](native/lib/webview2/LICENSE.txt)。Node 运行时和
GenOffice/OpenDesk 的许可文本随 `native/office-host` 一起分发（`Node-LICENSE.txt`、
`GenOffice-LICENSE`、`GenOffice-NOTICE`）。所有第三方组件继续遵循各自许可证。

## Acknowledgements

- [Microsoft Edge WebView2](https://learn.microsoft.com/microsoft-edge/webview2/)
- [PDFium](https://pdfium.googlesource.com/pdfium/) / PdfiumViewer / ScintillaNET
- [highlight.js](https://highlightjs.org/) / [marked](https://marked.js.org/)
- [pdf.js](https://mozilla.github.io/pdf.js/) / [SheetJS](https://sheetjs.com/)
- [mammoth.js](https://github.com/mwilliamson/mammoth.js) / [fflate](https://github.com/101arrowz/fflate)
- [DOMPurify](https://github.com/cure53/DOMPurify) / [GenOffice / OpenDesk](https://gitcode.com/IntelliOS/GenOffice)
