<div align="center">

<img src="public/icon.png" width="96" alt="FileMeow" />

# FileMeow

**Universal File Viewer**

*One place for all your files.*

轻量 · 统一 · 高效

Multi-format Preview · Recent Files · Favorites · Lightweight Editing

</div>

---

> **当前主线：FileMeow 3.0 Native**。主窗口、编辑器、预览与文件工作台使用原生
> .NET WinForms；Word / Excel / PowerPoint 标签页按需在标签内加载系统 WebView2。
> 不捆绑 Chromium，不启动第二个 FileMeow 窗口。
>
> 旧的 Electron 1.1.2 版本和更早的 Rust 2.0 实验都只作为归档保留：
> tag `v1.1.2-electron-backup` / tag `v2.0.0-fail`。失败复盘见
> [docs/filemeow-2.0-postmortem.md](docs/filemeow-2.0-postmortem.md)。

FileMeow 是一个**轻量化文件工作台**（Lightweight File Workspace）。它把文件打开、
查看、轻编辑和小范围工作区管理放在一个安静、快速、低占用的窗口里，而不是把一整套
办公套件搬进内存。

## 功能

| 类别 | 格式 | 能力 |
| --- | --- | --- |
| Markdown | `.md` `.markdown` `.mdx` | 原生预览 / 源码 / 分屏、大纲、任务列表与表格 |
| 源代码 | 60+ 语言 | Scintilla 高亮、行号、折叠、查找替换、多标签独立撤销历史 |
| 文本 / JSON | `.txt` `.log` `.json` `.jsonc` | 编码检测、原子写回、JSON 高亮 |
| CSV / TSV | `.csv` `.tsv` | 表格网格、排序、筛选、编辑写回 |
| Word | `.docx` | 标签内 WebView2 + GenOffice 完整编辑器（标题、段落、表格、格式、保存） |
| Excel | `.xlsx` `.xlsm` | 标签内 WebView2 富预览：多工作表、表头、筛选、排序与数值渲染 |
| PowerPoint | `.pptx` | 标签内 WebView2 富预览：逐页卡片、标题正文、图片与备注 |
| Office 原生回退 | 受支持的 Office 标签 | 工具栏可在「WebView」与「原生只读」之间切换；缺少 WebView2 时自动回退 |
| PDF | `.pdf` | PDFium 原生分页渲染 |
| 图片 | `.png` `.jpg` `.jpeg` `.gif` `.bmp` `.webp` `.ico` `.tif` `.tiff` | 原生图片视图、缩放、适应窗口 |
| 压缩包 | `.zip` `.jar` `.war` `.ear` `.nupkg` `.apk` `.tar` `.gz` `.tgz` | 条目树、文本条目预览 |
| Notebook / HTML / 其他 | `.ipynb` `.html` `.htm` 等 | JSON 源码 / 受控预览 / 外部打开 |

### 文件工作台

- 标签栏：中键 / 右键关闭、`Ctrl+Tab` / `Ctrl+1…9` 切换、未保存黄点。
- `Ctrl+O` 打开文件、`Ctrl+P` 快速打开、`Ctrl+Shift+P` 命令面板、`Ctrl+S` 保存。
- 收藏夹、最近打开与标签会话恢复；保留范围在 设置 → 历史记录与恢复 中调整。
- 资源管理器默认关闭，`Ctrl+B` / `Ctrl+Shift+E` 按需打开；支持全文搜索和工作区。
- 深色 / 浅色主题 `Ctrl+Shift+L`，主题会同步到 WebView Office 页面。
- 设置与 1.x 的 `~/.qoder-file-meow/config.json` 兼容，保留收藏、最近和会话。

## 3.0 Native 架构

```text
native/                 C# WinForms 主程序（不是 Electron）
  src/Core/             分类、编码、配置、历史、原生 Office 文本解析
  src/UI/               自绘标题栏、标签、侧栏、设置、快捷操作与测试入口
  src/Views/            Scintilla、PDFium、图片、Markdown/CSV、Office 原生视图
    OfficeWebDocumentView.cs   标签内 WebView2 Office 宿主
  installer/Setup.cs    单文件安装器 / 卸载器
native/lib/             ScintillaNET、PDFium 与 WebView2 SDK 的最小运行依赖
webview2/src/Server.cs  复用的本地 C# HTTP 服务与 Word RPC 桥
webview2/bridge/        GenOffice 的 WebView2 preload 兼容层
public/office-embed.html + public/js/office-embed.js
                        Excel / PowerPoint 在 WebView2 中的富预览页面
office/                 GenOffice 渲染运行时（发布包携带，源码仓库不入库）
samples/                各格式示例
```

### Office WebView2：按需、在标签内

- 只有打开受支持的 Office 标签才会初始化 WebView2；Markdown、代码、PDF、图片与
  其余原生格式完全不创建浏览器控件。
- **Word**：加载 `/office/renderer/word.html`，注入 `bridge/word-desktop-shim.js` 与
  精简工具栏，直接复用 GenOffice 编辑器；打开、编辑、保存回原路径、脏状态和关闭
  前的保存提示都走同一条桥。
- **Excel**：加载 `/office-embed.html`，用原版 SheetJS 富预览渲染多工作表、筛选、
  排序和单元格类型；**PowerPoint** 用原版逐页卡片渲染，支持标题、正文、图片与备注。
- **不另开窗口**：WebView2 控件属于当前原生标签，切换标签会保留实时编辑器状态。
- **可回退**：每个 Office 标签的路径栏都有「WebView / 原生只读」切换；系统缺少
  WebView2 Runtime 时自动使用原生只读文本解析视图。
- **当前边界**：按照先恢复原版能力、再补编辑引擎的方案，Word 已恢复完整编辑；
  Excel / PowerPoint 目前在 WebView2 中为只读富预览，尚未移植原 Electron 主进程里的
  workbook/slides 会话编辑引擎。需要编辑 Excel / PPT 时可继续使用「外部打开」。

更细的实现与验证说明见 [native/README.md](native/README.md) 和
[webview2/OFFICE-BRIDGE.md](webview2/OFFICE-BRIDGE.md)。

## 构建与运行

要求：Windows 10/11 x64、.NET Framework 4.8（Windows 自带）。构建使用系统自带的
`csc.exe`，不需要 SDK 或 NuGet。仓库按原约定不提交第三方运行时；如果工作区里还没有
`office/` 和 `public/vendor/`，先从 Releases 的 `FileMeow-office-runtime.zip` 解压
并执行 `npm install`（或从已构建工作区复制这些目录）。打开 Office 标签时另需系统
**WebView2 Runtime**（Windows 11 通常已自带，Windows 10 可从 Microsoft 安装 Evergreen
Runtime）。

```powershell
# 编译并组装 dist\FileMeow（原生 exe + Office WebView2 静态资源）
powershell -ExecutionPolicy Bypass -File native\build.ps1

# 生成安装包 installer-out\FileMeow-3.0.0.exe（自带负载与卸载器）
powershell -ExecutionPolicy Bypass -File native\build-installer.ps1

# 运行
dist\FileMeow\FileMeow.exe
```

安装版安装到 `%LOCALAPPDATA%\Programs\FileMeow`，创建开始菜单快捷方式并注册「打开
方式」；升级会替换旧 Electron 文件并保留设置、收藏和最近记录。卸载可在 Windows
设置 → 应用 中进行，或运行安装目录里的 `Uninstall.exe --uninstall`。

## 验证

测试入口直接编译在原生程序里，使用隔离的用户目录即可不碰真实配置：

```powershell
# 50 项核心单元测试
dist\FileMeow\FileMeow.exe --self-test artifacts\selftest.txt .

$env:FILEMEOW_HOME = (Join-Path (Get-Location) 'artifacts\ui-home')
dist\FileMeow\FileMeow.exe --ui-test artifacts\ui-shots .

$env:FILEMEOW_HOME = (Join-Path (Get-Location) 'artifacts\office-home')
dist\FileMeow\FileMeow.exe --office-test artifacts\office-shots .
```

- `--ui-test`：30 项原生 UI 回归（Markdown、源码、PDF、Office 原生回退、设置、
  搜索、保存、会话恢复等）。
- `--office-test`：24 项标签内 WebView2 端到端检查（Excel / PPT 实际渲染内容、Word
  真实插入文字并保存、页内保存按钮、标签切换保留状态、主题联动、原生回退）。
- 两个 UI 测试会截图并把结果写到指定目录（`result.txt` 与测试日志）。

## License

[Apache License 2.0](LICENSE)。Copyright 2026 FileMeow contributors。

FileMeow 的 Office 编辑能力基于 [GenOffice](https://gitcode.com/IntelliOS/GenOffice) /
OpenDesk（Apache-2.0，Copyright 2026 Mainfunc, Inc. 与 BitClub），详见 [NOTICE](NOTICE)。
WebView2 SDK 的许可文本位于 [native/lib/webview2/NOTICE.txt](native/lib/webview2/NOTICE.txt)
和 [native/lib/webview2/LICENSE.txt](native/lib/webview2/LICENSE.txt)。所有第三方组件继续
遵循各自许可证。

## Acknowledgements

- [Microsoft Edge WebView2](https://learn.microsoft.com/microsoft-edge/webview2/)
- [PDFium](https://pdfium.googlesource.com/pdfium/) / PdfiumViewer / ScintillaNET
- [highlight.js](https://highlightjs.org/) / [marked](https://marked.js.org/)
- [pdf.js](https://mozilla.github.io/pdf.js/) / [SheetJS](https://sheetjs.com/)
- [mammoth.js](https://github.com/mwilliamson/mammoth.js) / [fflate](https://github.com/101arrowz/fflate)
- [DOMPurify](https://github.com/cure53/DOMPurify) / [GenOffice / OpenDesk](https://gitcode.com/IntelliOS/GenOffice)
