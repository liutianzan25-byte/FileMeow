# FileMeow 验证报告

最后更新：2026-12-03 · Windows · Electron 45.4.1 · Node 26

本报告记录 FileMeow 在**真实 Electron 运行时**中的自动化验证结果。测试通过
`scripts/ui-test.cjs` 启动真实窗口，用 Chromium 输入管线发送真实键盘/鼠标事件，
逐步断言 DOM/模块状态并截图（`artifacts/`），结束后输出 `artifacts/results-*.json`。

## 复现方式

```powershell
# 全量功能（44 步）
$env:PEEK_STEPS = "scripts/ui-steps-full.json"; $env:PEEK_PORT = "4821"
.\node_modules\electron\dist\electron.exe scripts\ui-test.cjs

# 扩展 & 安全回归（30 步）
$env:PEEK_STEPS = "scripts/ui-steps-extra.json"
.\node_modules\electron\dist\electron.exe scripts\ui-test.cjs
```

> 运行前确保没有设置 `ELECTRON_RUN_AS_NODE=1`（否则 Electron 会以纯 Node 模式启动）。
> 每次运行前可用 `node scripts/make-samples.mjs` 还原示例文件。

最新结果：**74/74 步通过，0 页面异常，0 控制台错误**
（`artifacts/results-full.json` 44 步、`artifacts/results-extra.json` 30 步）。

## 全量功能（44 步）

| 分组 | 覆盖内容 | 关键断言 |
| --- | --- | --- |
| 启动 | 冷启动、会话恢复、示例文档 | `bootMs≈139ms`；资源管理器 13 个节点；Markdown 渲染 1 个 H1 / 4 个 H2 / 1 张表 / 2 个代码块；欢迎页正确隐藏、工具栏 32px |
| 资源树 | 展开 `samples`、逐类打开文件 | 节点懒加载正确，打开后高亮对应文件 |
| JSON | `.json` 折叠树 | 22 个节点 / 20 个 token；根行 `{ … 7 键`（无 `null` 泄漏）；工具栏含展开/折叠/复制/格式化/下载 |
| CSV | `.csv` 表格 | 12 行数据；表头类型识别（Aa / 123）；编辑、排序、筛选、分隔符切换可用 |
| 图片 | `.png` | 480×300 原图；缩放/适应/1:1/旋转/翻转/像素化/棋盘/复制/下载 |
| PDF | `.pdf` 分页 | 3 页 canvas 在 **401 ms** 内完成渲染；页码 1/3…3/3、缩放、适应宽度 |
| HTML | `.html` sandbox | iframe 使用 `allow-scripts allow-forms allow-popups allow-modals allow-downloads`；`/preview/` 沙箱镜像 |
| Excel | `.xlsx` 多工作表 | 8 行 / 6 列；工作表「季度经营」「进度」；**203 ms** 内渲染完成 |
| 文本/代码 | `.txt` 等 | 语言自动检测下拉、行号、查找、大纲 |
| 分屏编辑 | `Ctrl+Shift+D`、真实输入 | CodeMirror 61 行；输入 `AUTOTEST ` 后状态栏 `未保存`；`Ctrl+S` 后文件长度 1180 且内容一致 |
| 快速打开 | `Ctrl+P` | 输入框获得焦点；输入「统计」过滤出 `统计.py`；回车打开正确文件 |
| 命令面板 | `Ctrl+Shift+P` | 命令模糊搜索（输入「浅色」唯一命中主题命令）；执行后主题切换 |
| 全文搜索 | `Ctrl+Shift+F` | 输入框自动聚焦；`registry` 命中 90 处 / 53 个文件 / 8 个分组；点击结果跳转文件 |
| 大纲 / 设置 | `Ctrl+Shift+O`、设置面板 | 大纲 4 个标题；设置 7 行、6 个工作目录 |
| 专注模式 | `Ctrl+Shift+Enter` / `Esc` | 侧栏隐藏/恢复，状态可往返 |
| 标签编辑 | 多标签切换 | 切走再切回后 `tab.doc` 内容仍是 1180 字符，`cm.getDoc() === tab.doc`，保存后磁盘一致；干净标签无未保存圆点，活动脏标签显示关闭按钮，非活动脏标签显示琥珀色圆点 |

## 扩展与安全回归（30 步）

| 场景 | 关键结果 |
| --- | --- |
| 压缩包 | `打包样本.zip` 4 个条目；点击 `README.txt` 直接在包内预览并可返回目录 |
| 二进制 | `样本.bin` 十六进制视图 32 行，签名 `0B 30 55 7A…` |
| Notebook | `分析.ipynb` 3 个单元（2 代码 / 1 文本），导出 `.py` 可用 |
| Diff | `变更.diff` 4 行新增 / 1 行删除着色 |
| 音频 | `提示音.wav` `<audio>` 时长 2.4s，0.5×–2× 倍速与循环 |
| SVG | 480×300 正常渲染，缩放/旋转工具齐全 |
| 字体 | 系统 `consola.ttf` 渲染字重 100–900、斜体样例、名称/元信息，加载成功 |
| Word | `产品说明.docx`：3 个标题、1 张表、4 行；mammoth + DOMPurify；导出 HTML |
| PowerPoint | `产品演示.pptx`：3 页幻灯片卡片、13 段文本，导出 Markdown |
| 外部修改冲突 | 编辑中外部改文件 → 有未保存修改时不自动重载并提示；`Ctrl+S` 弹出「取消 / 放弃我的修改并重载 / 强制覆盖」，取消后磁盘内容保留 |
| 空文档保护 | 人为制造「编辑器空、文件非空」状态后保存 → **拒绝写入**并提示「编辑器内容与文件不一致，已取消保存」；自动恢复内容，磁盘文件保持 78 字节；再次保存成功 |
| 外部同步 | 干净标签外部改文件 → 1.6s 内自动重载并提示「已同步外部修改」；外部删除 → 提示「文件已被外部删除」并标记 `missing` |
| 编码 | 打开 UTF-8 BOM 文件 → `encoding: utf8-bom`；编辑保存后 BOM 保留、内容正确 |
| 保存回写 | 全流程保存均校验磁盘内容与编辑器一致；冲突/异常路径不会写入空内容 |

## 本轮修复（相对上个 AI 的进度）

1. **空文档覆盖文件的保护**：保存前校验编辑器缓冲区与已加载快照，检测到「doc 为空但
   文件非空」的失联状态时拒绝保存并自动恢复；无修改时以磁盘快照为准；超大文件
   （>12 MB 截断加载）禁止保存，避免截断原文件。
2. **外部文件变更监听（SSE）**：客户端事件名与服务端不一致（`change` vs `changed`）
   导致从未生效；服务端新增删除事件；客户端按规范化路径匹配并在外部改动/删除时正确提示。
3. **路径规范化**：打开文件后采用服务端规范的本地路径（反斜杠），修复同一文件因
   正/斜杠不同出现重复标签、SSE/监听匹配失败的问题。
4. **Word 渲染器**：mammoth 资源路径错误（`vendor/mammoth/…`）导致 `.docx` 全部渲染失败，
   已修复。
5. **工具栏图标尺寸**：`tb-label` 内联 SVG 没有尺寸规则，导致工具栏被撑到 78px、
   统计文字换行错乱；补齐 CSS（32px 工具栏、13px 图标）。
6. **`null` 文本泄漏**：`Element.append()` 会把条件表达式产生的 `null` 字符串化，
   快速打开列表与 JSON 根节点出现多余 `null` 字面量，已改为过滤后插入。
7. **启动就绪信号与早期标签**：`window.__peekReady` 在 UI 初始化与初始文件完成后置位；
   修复启动期间被打开的文件永远不渲染的竞态；测试工具据此等待就绪，消除截图/时序抖动。
8. **快速打开焦点**：输入框聚焦由 rAF 改为 rAF + 定时器兜底，窗口被遮挡时也能输入。
9. **根目录标题**：启动时 `root-chip.title` 未同步真实目录（影响 tooltip 与外部调用）。
10. **标签未保存指示**：所有标签都显示琥珀色未保存圆点（干净文件也会误报）；改为
    干净标签无圆点、非活动脏标签显示圆点、活动/悬停脏标签显示关闭按钮。
11. **示例与打包**：新增可复现的 `产品说明.docx` / `产品演示.pptx` 示例；`npm run dist`
    改为零依赖便携打包脚本（原脚本引用的 electron-builder 并未安装），已实测生成并启动
    `dist/FileMeow/FileMeow.exe`。

## 已知限制

- 压缩包仅支持 zip / jar / tar / gz / tgz；rar / 7z / bz2 / xz 需系统工具。
- 旧版 `.doc` / `.ppt` 二进制格式不支持解析，需另存为 OOXML。
- 文本文件超过 12 MB 只展示前 12 MB 并禁止保存。
- 音视频依赖 Chromium 内置编解码器。
- 便携构建仅面向 Windows。
