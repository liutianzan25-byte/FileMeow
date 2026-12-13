# WebView2 版 5 分钟验证

自动化能查的都已经进 `scripts\run-tests.ps1`（73 项）。这份清单只留**机器判断不了**的部分：
真实窗口里的渲染与交互。

## 启动

```
D:\deepseekharness\FileMeow\webview2\dist\FileMeow\启动FileMeow.cmd
```

前提：系统已装 Microsoft Edge WebView2 Runtime（Win10/11 一般自带）。

## 五步

| # | 操作 | 期望 | 若不符 |
|---|---|---|---|
| 1 | 打开窗口 | 左侧文件树 + 顶部标签栏出现 | 白屏 → 看日志前两行 |
| 2 | 打开一个 `.md` | 内容显示、可编辑、`Ctrl+S` 后圆点消失 | 宿主问题（API 已测试，一般是路径/权限） |
| 3 | 打开一个 `.docx` | 出现 Word 编辑器（精简工具栏 + 文档内容） | 12 秒后出现「重试/自检/只读打开」卡片 → 点**自检**复制结果 |
| 4 | 在 docx 里打字后 `Ctrl+S` | 圆点消失、资源管理器里修改时间更新 | 保存链路问题，日志里会有 `[page]` 报错 |
| 5 | 关闭有未保存修改的 docx | 弹出「取消 / 不保存 / 保存并关闭」 | 关闭确认未生效 |

补充检查（可选，但很有用）：

- 两个 docx 标签来回切，各自 `Ctrl+S` → 确认**存到各自文件**（上一轮修过一个存错文件的 bug）；
- 从 docx 切到 txt 再 `Ctrl+S` → 确认保存的是 txt；
- 切换主题 → 打开的编辑器跟着变色；
- 用外部程序改一个正在看的文件 → 顶部出现「文件在外部被修改」提示，不覆盖未保存内容。

## 不想跑 FileMeow.exe？用浏览器测桥接

Word 编辑器桥接是纯 Web 技术（fetch + SSE），**任何 Chromium 都能跑**，不需要 WebView2 宿主。

```powershell
powershell -ExecutionPolicy Bypass -File scripts\serve.ps1 -Open
```

它会启动打包后的服务，并打印两个地址：

- `http://127.0.0.1:4850/` —— FileMeow 界面（浏览器模式，Office 走只读预览）；
- `http://127.0.0.1:4850/devtest?file=...` —— **桥接测试页**：用同一份 `word-desktop-shim.js`
  加载 Word 编辑器，20 秒内挂载会在顶部显示「编辑器已挂载，用时 N 秒」。

这条路径能区分两类问题：

- 浏览器里**也挂载失败** → 桥接本身的问题（日志在浏览器控制台 + 服务端 stderr）；
- 浏览器里正常、WebView2 里不正常 → 注入/CSP/窗口相关的问题。

## 出问题要什么

1. `%LOCALAPPDATA%\FileMeowWebView2\host.log`（整份）；
2. 如果编辑器没出来：卡片上点「自检」，把那段 `✓ / ✗` 文本贴上来。

日志里关键三行：

```
bridge shim injected: word-desktop-shim.js (N bytes)
navigation completed: success=True status=None
frame created: ...
[page] {"__fpLog":{...}}      ← 页面抛的异常
```

- 没有 `bridge shim injected` → 垫片没注入（包不完整）；
- 没有 `frame created` → iframe 没建立（office.js 分支没走到）；
- 有 `frame created` 但 12 秒无内容 → 编辑器自身启动失败，看 `[page]`。

## 已知边界（不是 bug）

- Excel / PowerPoint 只读预览（架构原因，见 `OFFICE-BRIDGE.md`）；
- 打印、AI 助手、Zotero、知识库未移植；
- 窗口是系统边框，不是 FileMeow 自绘标题栏。
