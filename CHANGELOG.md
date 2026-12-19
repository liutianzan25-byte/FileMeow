# 更新记录

## 2.1.1 — 2026-12-19

修复了一些问题，提升了使用体验。

- 修复主窗口边缘被 WebView2、Scintilla 与 PDFium 等内嵌控件挡住，鼠标移到右侧不显示缩放
  光标、无法拖动变窄的问题；四边与四角现由原生窗口边框统一提供命中与拖动。
- 最小宽度从 900 逻辑像素降到 750 逻辑像素，可缩到比半屏略窄，便于并排使用。

完整说明见 [docs/release-notes/v2.1.1.md](docs/release-notes/v2.1.1.md)。

## 2.1.0 — 2026-12-19

完整说明见 [docs/release-notes/v2.1.0.md](docs/release-notes/v2.1.0.md)。

- 打印重做：单个 WebView2 浏览器级打印预览，去掉系统对话框、浏览器页眉页脚、预览窗口
  标题栏默认图标与页面四周残影；恢复 Excel / PowerPoint 原版打印预览，并让 Office 输出
  分页文档而不是实时编辑器 UI。
- 内存回收：最后一个 Excel/PPT 标签关闭后立即停止 Node 编辑宿主；关闭 Office 标签释放
  其 WebView2 子进程；隐藏的 Markdown 预览挂起、显示时恢复。
- 修复设置下拉菜单崩溃/错位、标签栏左侧残线；恢复 11 个 Windows 文件类型族图标。
- 回归：50 自检 + 19 对齐 + 31 UI + 33 Office = **133/133 PASS**。

## 2.0.1 — 2026-12-18

2.0.1 是接替 Electron 1.1.2 的原生内核首个正式版。相对于 1.1.2 的改进、沿用的原版
Office 引擎以及当时尚未完成的迁移项，见[重写的 2.0.1 更新说明](docs/release-notes/v2.0.1.md)。

## 历史版本

1.1.2 是 Electron 架构的最终归档版，详见 GitHub Releases 的 `v1.1.2` 与
`v1.1.2-electron-backup` 标签。
