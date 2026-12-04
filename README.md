<div align="center">

<img src="public/icon.png" width="96" alt="FileMeow" />

# FileMeow

**Universal File Viewer**

*One place for all your files.*

轻量 · 统一 · 高效

Multi-format Preview · Recent Files · Favorites · Lightweight Editing

[下载 Windows 版](https://github.com/liutianzan25-byte/FileMeow/releases/latest) ·
[功能](#功能) ·
[快速开始](#快速开始) ·
[Development](#development) ·
[License](#license)

</div>

---

FileMeow 是一个面向 AI 时代的**轻量化文件工作台**（Lightweight File Workspace）。

它要做的不是把 AI 塞进你的软件，而是重新定义普通用户每天打开文件时真正需要什么。

Agent 已经可以完成大部分 PPT / Word / Excel，人的工作正在变成「大部分交给 Agent，小部分自己调整」。但传统办公软件为此准备了十年也用不完的功能、层层叠叠的菜单和按钮，界面也因此变得沉重。FileMeow 的出发点很简单：**在保证界面排版美观的同时，不丢失基本的编辑能力，让打开、浏览、修改文件重新变得轻快。**

## 三个关键词

### 一、轻量化

轻量化不只是安装包小、内存占用低，还包括：

- **操作路径短**：`Ctrl+O` 直接打开磁盘任意位置的文件，`Ctrl+P` 模糊搜索，`Ctrl+Shift+P` 命令面板，常用动作不需要翻菜单。
- **界面干净**：自绘标题栏、单行工具栏、默认关闭的侧栏，打开文件后立即看到内容。
- **学习成本低**：没有工作目录、没有工程概念，标签页就是全部。
- **打开即内容**：Markdown、代码、JSON、表格、PDF、Word、PPT 都在一个窗口里原样呈现。

### 二、统一化

支持几十种代码语言，以及 Markdown、Word、Excel、PowerPoint、TXT、HTML、JSON、CSV、PDF、压缩包、Notebook 等格式。用户不需要为了看一眼内容而启动五个不同的软件，也不需要为了一次小修改安装整套 Office。

### 三、文件工作台

收藏文件、最近打开、标签页、快速打开、全文搜索、大纲——这些能力让 FileMeow 不再只是一个「文件预览器」，而是每天都会打开的轻量文件工作台。

> 核心体验：**打开快、找得到、看得清、改得动。**

## 设计原则

过去，软件需要尽可能多地提供功能，因为用户必须亲自完成各种操作。现在，越来越多复杂操作可以交给 AI，软件本身反而可以变得更简单。

FileMeow 试着把软件从「**功能中心**」转向「**内容中心**」：界面为主角让路，基本编辑能力保留，复杂排版交给 Agent，微调留给你。

## 截图

![FileMeow 主界面](docs/images/screenshot-markdown.png)

<p align="center">
  <img src="docs/images/screenshot-code-dirty.png" width="49%" alt="源码模式与未保存黄点" />
  <img src="docs/images/screenshot-word.png" width="49%" alt="Word 编辑" />
</p>

## 功能

### 多格式预览

| 类别 | 格式 | 能力 |
| --- | --- | --- |
| Markdown | `.md` `.markdown` `.mdx` | GFM、目录、任务列表、提示块、代码高亮 |
| 源代码 | 60+ 语言 | 高亮、行号、语言切换、代码折叠、查找替换、大纲 |
| JSON | `.json` `.jsonc` `.json5` | 折叠树、键值搜索、格式化、压缩/缩进 |
| CSV / TSV | `.csv` `.tsv` | 表格网格、排序、筛选、单元格编辑写回 |
| Excel | `.xlsx` `.xlsm` `.xlsb` `.ods` | 多工作表、网格浏览与编辑 |
| PDF | `.pdf` | 分页渲染、缩放、适应宽度、文本层、跳页 |
| Word | `.docx` | 内嵌编辑器、标题大纲、表格、保存 |
| PowerPoint | `.pptx` | 内嵌编辑器、逐页卡片、备注、图片、保存 |
| HTML | `.html` `.htm` | sandbox iframe 实时预览、重载、查看源码 |
| 压缩包 | `.zip` `.jar` `.tar` `.tgz` `.gz` | 条目树、文本条目预览、解压统计 |
| Notebook | `.ipynb` | 单元格渲染（Markdown / 代码 / 输出） |
| 其它 | 日志 / diff / 配置 | diff 着色、键值高亮 |

图片、音视频、字体、二进制等类型不提供应用内渲染，会显示文件信息占位页，可直接用系统默认程序打开。

### 轻量编辑

- CodeMirror 5：多标签独立撤销历史、括号匹配、自动闭合、注释、查找替换、跳行、Tab 缩进、自动换行、行号、主题切换。
- `Ctrl+H` 打开 VS Code 风格查找替换浮层（区分大小写、全字匹配、正则、上一个/下一个、替换、全部替换）。
- `Ctrl + 鼠标滚轮` 调整正文与源码字号。
- `Ctrl+S` 原子写入（临时文件 + rename），保留原编码（UTF-8 / UTF-8 BOM / UTF-16 / GBK 等）与 BOM。
- Word / Excel / PowerPoint 使用内嵌编辑器，关闭前有保存 / 不保存 / 取消提示；未保存的标签会显示**小黄点**。
- 外部修改：文本文件未修改时自动同步；Office 文件只在状态栏安静提示，不打断编辑。

### 文件工作台

- 标签栏：拖拽排序、拖出独立窗口、中键/右键关闭、`Ctrl+Tab` / `Ctrl+1…9` 切换、未保存黄点。
- `Ctrl+O` 从任意磁盘位置打开，`Ctrl+P` 快速打开，`Ctrl+Shift+P` 命令面板。
- 收藏夹、最近打开（默认保留 3 天）、标签页会话恢复。
- 资源管理器默认关闭，`Ctrl+B` / `Ctrl+Shift+E` 按需打开，支持筛选与显示隐藏文件。
- 全文搜索 `Ctrl+Shift+F`、大纲 `Ctrl+Shift+O`。
- 预览 / 源码 / 分屏三种视图；深色 / 浅色主题 `Ctrl+Shift+L`。
- 打印 Word / Excel / PPT / PDF / Markdown / 文本 / 表格 / HTML。

### 你可能还没注意到的细节

- **没有工作目录**：文件夹只是资源管理器的临时浏览位置，不会要求你先「打开项目」。
- **打开方式 / 新建菜单**：安装版会注册受支持格式的「打开方式」，并在资源管理器右键「新建」里加入 Word / Excel / PowerPoint / Markdown / 文本；不同文件类型显示不同彩色图标。
- **单实例、多窗口**：从资源管理器双击文件会复用已有窗口；标签可以拖出成为独立窗口。
- **本地优先**：所有解析都在本机完成，服务只监听 `127.0.0.1`，没有账号、没有遥测。
- **安全保护**：超大文件只读展示；空缓冲区与文件内容不一致时拒绝保存，避免「空文档覆盖文件」。
- **安静的外部修改处理**：Office 文档被其他程序保存时不再自动重载、不闪烁、不弹窗、不生成副本。
- **没有自动恢复弹窗**：未保存内容只留在编辑器里，由关闭提示决定去留。

## 快速开始

### Windows 安装版

从 [Releases](https://github.com/liutianzan25-byte/FileMeow/releases/latest) 下载 `FileMeow-1.0.0.exe`，双击安装到当前用户目录：

- 安装位置：`%LOCALAPPDATA%\Programs\FileMeow`
- 创建开始菜单快捷方式、写入「已安装的应用」、注册受支持格式的「打开方式」
- 卸载：Windows 设置 → 应用 → FileMeow，或安装目录中的 `Uninstall.exe --uninstall`

### 从源码运行（开发）

```powershell
git clone https://github.com/liutianzan25-byte/FileMeow.git
cd FileMeow
npm install          # 同时把 CodeMirror / highlight.js / marked / pdf.js / xlsx 等复制到 public/vendor
npm start            # 浏览器模式：http://127.0.0.1:4799
npm run desktop      # Electron 桌面窗口
```

> **Office 运行时**：`office/` 与 `electron/office-hosts.cjs` 是随 Release 分发的预构建第三方 Apache-2.0 运行时（约 85 MB），不提交进源码仓库。需要 Word / Excel / PowerPoint 编辑时，从 [Releases](https://github.com/liutianzan25-byte/FileMeow/releases/latest) 下载 `FileMeow-office-runtime.zip`，解压到项目根目录即可。没有它时其余格式照常使用，Office 标签会提示安装运行时。

### 构建

```powershell
npm run dist         # 生成便携版 dist/FileMeow/
npm run installer    # 生成安装包 installer-out/FileMeow-1.0.0.exe（Windows + .NET csc + Python 3）
```

## 项目结构

```text
electron/          Electron 主进程：无边框窗口、菜单、IPC、内嵌本地服务
server/index.js    零依赖 HTTP 服务：静态资源、文件 API、SSE 文件监听
public/            纯前端（ES Module，无构建步骤）
  js/main.js       工作台外壳：标签、模式、快捷键、事件
  js/editor.js     CodeMirror 封装（每标签一个 Document）
  js/preview.js    渲染器注册表
  js/render/*.js   各格式渲染器与内嵌 Office 宿主
  js/sidebar.js    资源管理器 / 搜索 / 大纲 / 设置
  js/quickopen.js  快速打开与命令面板
scripts/           示例生成、依赖复制、便携打包、安装器、UI 测试
samples/           21 个示例文件，覆盖所有支持的格式
templates/         新建空白 Word / Excel / PPT 模板
```

- 前端不使用框架与打包器，`index.html` 直接加载 ES Module，便于独立分发。
- 每个标签持有自己的 `CodeMirror.Doc`，切换标签用 `swapDoc`，撤销历史互不干扰。
- 渲染器统一签名 `renderXxx(ctx) → { outline, dispose, scrollTop… }`，负责注册大纲与释放资源。
- 服务端文件接口全部走 `path.resolve` 与本地 Host/Origin 校验，不提供目录穿越。

## 测试

仓库自带真实 Electron 运行时 UI 测试：启动无边框窗口，通过 Chromium 输入管线发送真实键盘/鼠标事件，逐步执行脚本并截图。

```powershell
$env:PEEK_STEPS = "scripts/ui-steps-full.json"
$env:PEEK_PORT = "4821"
.\node_modules\electron\dist\electron.exe scripts\ui-test.cjs
```

测试步骤文件是 JSON 数组，支持 `click` / `type` / `press` / `js` / `shot` / `reload` / `nodeWrite` 等命令，结果写入 `artifacts/results.json`。

## License

[Apache License 2.0](LICENSE)。Copyright 2026 FileMeow contributors。

FileMeow 的 Office 编辑能力基于 [GenOffice](https://gitcode.com/IntelliOS/GenOffice) / OpenDesk（Apache-2.0，Copyright 2026 Mainfunc, Inc. 与 BitClub），详见 [NOTICE](NOTICE)。所有第三方组件继续遵循各自许可证。

## Acknowledgements

- [Electron](https://www.electronjs.org/)
- [CodeMirror](https://codemirror.net/)
- [highlight.js](https://highlightjs.org/)
- [marked](https://marked.js.org/)
- [pdf.js](https://mozilla.github.io/pdf.js/)
- [SheetJS](https://sheetjs.com/)
- [mammoth.js](https://github.com/mwilliamson/mammoth.js)
- [fflate](https://github.com/101arrowz/fflate)
- [DOMPurify](https://github.com/cure53/DOMPurify)
- [GenOffice / OpenDesk](https://gitcode.com/IntelliOS/GenOffice)

---

# Development

FileMeow is a lightweight file workspace for the AI era: **not "AI inside your editor"**, but a rethinking of what people actually need when they open a file.

**Lightweight.** Short paths, clean chrome, instant content. `Ctrl+O` opens any file on disk; `Ctrl+P` quick-opens; `Ctrl+Shift+P` opens the command palette.

**Unified.** Markdown, 60+ programming languages, JSON, CSV, Excel, PDF, Word, PowerPoint, HTML, archives and Notebooks in one window — no app switching just to read a file.

**A file workspace.** Favorites, recents, persistent tabs, full-text search, outline, split view, tear-off windows. Built for the workflow where an agent does most of the document work and you make the final small edits.

## Quick start (English)

```powershell
git clone https://github.com/liutianzan25-byte/FileMeow.git
cd FileMeow
npm install
npm run desktop      # Electron desktop app
npm start            # browser mode on http://127.0.0.1:4799
```

The prebuilt Office runtime (`office/` + `electron/office-hosts.cjs`, Apache-2.0 GenOffice/OpenDesk) is distributed as `FileMeow-office-runtime.zip` on the Releases page because of its size. Extract it at the repository root to enable Word / Excel / PowerPoint editing; all other formats work without it.

End users can simply download `FileMeow-1.0.0.exe` from the latest Release (Windows, per-user install).

## Why FileMeow?

Agent workflows are changing document creation: most of a deck, report or spreadsheet is generated, and people only adjust the last 20%. Traditional office suites are optimized for the opposite world — thousands of commands, dense ribbons, heavy startup. FileMeow keeps the beautiful, quiet parts of a modern editor and the basic editing you actually need, and hands the complex work to your agent.

The core experience is simple: **open fast, find it, see it clearly, change what matters.**

## License

Apache-2.0. Office editing is powered by GenOffice / OpenDesk under the Apache License 2.0; see [NOTICE](NOTICE) for attribution.
