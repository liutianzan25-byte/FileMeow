import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import * as XLSX from 'xlsx';
import { zipSync, strToU8 } from 'fflate';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const out = path.join(root, 'samples');
fs.mkdirSync(out, { recursive: true });
const write = (name, data) => fs.writeFileSync(path.join(out, name), data);

/* ---------------------------------------------------------------- markdown */
write('欢迎使用.md', `# 欢迎使用 FileMeow

> [!TIP]
> 这是一个**独立的文件预览器**。按 Ctrl+O 直接从磁盘打开文件，右侧即时渲染，需要改动时切到 \`源码\` 或 \`分屏\`，按 <kbd>Ctrl</kbd>+<kbd>S</kbd> 写回原文件。

## 三分钟上手

1. 按 <kbd>Ctrl</kbd>+<kbd>O</kbd> 从任意磁盘位置打开文件；也可以按 <kbd>Ctrl</kbd>+<kbd>P</kbd> 在当前文件夹中快速搜索。
2. 在标签栏右侧切换 **Preview / 源码 / 分屏** 三种视图。
3. 面包屑右侧的工具条可以刷新、分屏与关闭。按 <kbd>Ctrl</kbd>+<kbd>H</kbd> 在源码中查找并替换。

- [x] 支持 Markdown 实时渲染
- [x] 支持 60+ 语言语法高亮
- [ ] 试着勾选这一行 —— 它会直接改写源文件

## 支持的文件类型

| 类别 | 扩展名 | 能力 |
| --- | --- | --- |
| 文档 | \`.md\` \`.docx\` \`.pdf\` \`.pptx\` | 渲染正文、目录、分页 |
| 数据 | \`.json\` \`.csv\` \`.tsv\` \`.xlsx\` | 折叠树、排序筛选、单元格编辑 |
| 代码 | \`.js\` \`.ts\` \`.py\` \`.go\` \`.rs\` … | 高亮、行号、查找、替换、大纲 |
| 归档 | \`.zip\` \`.tar\` \`.gz\` | 条目浏览与内部文本预览 |

## 代码示例

\`\`\`js
// 渲染器注册表：每种格式一个入口
const REGISTRY = {
  markdown: renderMarkdown,
  json: renderJson,
  pdf: renderPdf,
};

export function pickRenderer(tab) {
  const kind = fileKind(tab.name, tab.ext).kind;
  return REGISTRY[kind] ?? renderCode;
}
\`\`\`

\`\`\`python
def fib(n: int) -> int:
    a, b = 0, 1
    for _ in range(n):
        a, b = b, a + b
    return a
\`\`\`

## 排版细节

正文使用 \`1.78\` 行高，表格带边框与斑马纹，引用块左侧有强调条。
行内代码像 \`npm start\` 这样呈现，链接会指向 [示例目录](./数据样本.json)。

> [!WARNING]
> 删除文件会移入**回收站**，不会直接抹掉数据。

---

*所有解析都在本机完成，服务只监听 127.0.0.1。*
`);

write('设计系统落地规划.md', `# 设计系统落地规划

## 一、目标与范围

把散落在各业务线的视觉规范收敛为一套可维护的设计系统，覆盖 **颜色、字体、间距、圆角、阴影、动效** 六个维度。

| 阶段 | 时间 | 交付物 | 负责人 |
| --- | --- | --- | --- |
| 盘点 | 第 1–2 周 | 现状清单、差异报告 | 设计组 |
| 定义 | 第 3–4 周 | Token 表、命名规范 | 设计 + 前端 |
| 落地 | 第 5–8 周 | 组件库 v1、迁移指南 | 前端组 |
| 治理 | 持续 | 校验脚本、看板 | 平台组 |

## 二、颜色体系

- **主色**：石墨底 \`#101317\` + 青绿强调 \`#38d9c0\`
- **语义色**：成功 \`#57d98a\`、警告 \`#f0b429\`、危险 \`#f2685f\`、信息 \`#6ea8fe\`
- **中性色**：背景 / 表面 / 浮层 / 遮罩四层，保证层次可辨

\`\`\`css
:root {
  --accent: #38d9c0;
  --surface: #161a1f;
  --line: #2a313a;
}
\`\`\`

## 三、风险

1. 历史页面改造成本高 —— 采用**渐进替换**，先新后旧。
2. Token 命名分歧 —— 以语义命名优先，禁止 \`blue-500\` 式命名进入业务层。
3. 深色模式对比度不足 —— 所有文本配对需通过 4.5:1 校验。
`);

/* ---------------------------------------------------------------- code */
write('渲染管线.js', `import { fileKind } from './icons.js';

const REGISTRY = new Map();

export function register(kind, renderer) {
  if (REGISTRY.has(kind)) console.warn(\`覆盖渲染器: \${kind}\`);
  REGISTRY.set(kind, renderer);
}

export async function render(tab, ctx) {
  const kind = fileKind(tab.name, tab.ext).kind;
  const fn = REGISTRY.get(kind) ?? REGISTRY.get('code');
  const controller = new AbortController();
  try {
    return await fn({ ...ctx, signal: controller.signal });
  } catch (err) {
    if (err.name === 'AbortError') return null;
    throw err;
  }
}

register('markdown', async (ctx) => {
  const html = marked.parse(ctx.text);
  return { html, outline: collectHeadings(html) };
});
`);

write('主题.ts', `export type ThemeName = 'dark' | 'light';

export interface Token {
  name: string;
  value: string;
  role: 'background' | 'surface' | 'text' | 'accent' | 'semantic';
}

export const TOKENS: Record<ThemeName, Token[]> = {
  dark: [
    { name: 'bg', value: '#101317', role: 'background' },
    { name: 'surface', value: '#161a1f', role: 'surface' },
    { name: 'accent', value: '#38d9c0', role: 'accent' },
  ],
  light: [
    { name: 'bg', value: '#f4f6f8', role: 'background' },
    { name: 'surface', value: '#ffffff', role: 'surface' },
    { name: 'accent', value: '#0f9e8c', role: 'accent' },
  ],
};

export function contrast(a: string, b: string): number {
  const lum = (hex: string) => {
    const n = parseInt(hex.slice(1), 16);
    const c = [(n >> 16) & 255, (n >> 8) & 255, n & 255].map((v) => {
      const s = v / 255;
      return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
    });
    return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
  };
  const [x, y] = [lum(a), lum(b)].sort((m, n) => n - m);
  return (x + 0.05) / (y + 0.05);
}
`);

write('统计.py', `from collections import Counter
from pathlib import Path

IGNORED = {"node_modules", ".git", "dist", "vendor"}


def scan(root: Path) -> Counter:
    counter: Counter = Counter()
    for p in root.rglob("*"):
        if any(part in IGNORED for part in p.parts):
            continue
        if p.is_file():
            counter[p.suffix.lower() or "(无扩展名)"] += 1
    return counter


if __name__ == "__main__":
    stats = scan(Path.cwd())
    for ext, count in stats.most_common(12):
        print(f"{ext:<16}{count:>6}")
`);

write('样式.css', `:root {
  --accent: #38d9c0;
  --bg: #101317;
  --surface: #161a1f;
  --line: #2a313a;
  --radius: 8px;
}

.card {
  background: var(--surface);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  padding: 16px 18px;
  transition: transform .18s cubic-bezier(.22, .68, .32, 1);
}

.card:hover {
  transform: translateY(-2px);
  border-color: color-mix(in srgb, var(--accent) 40%, var(--line));
}

.card__title {
  font-size: 14px;
  font-weight: 650;
  letter-spacing: -.2px;
}
`);

write('页面.html', `<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="UTF-8">
<title>预览沙箱示例</title>
<style>
  body { margin: 0; font-family: "Segoe UI", "Microsoft YaHei", sans-serif;
         background: linear-gradient(150deg, #101317, #1b2027 60%, #16221f); color: #e8ecf2; }
  .wrap { max-width: 720px; margin: 0 auto; padding: 48px 28px; }
  h1 { font-size: 28px; margin: 0 0 10px; }
  h1 span { color: #38d9c0; }
  p { color: #a7b1bf; line-height: 1.8; }
  .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(160px, 1fr)); gap: 10px; margin-top: 22px; }
  .tile { border: 1px solid #2a313a; border-radius: 10px; padding: 14px; background: #161a1f; }
  .tile b { display: block; color: #38d9c0; font-size: 22px; }
  .tile span { font-size: 12px; color: #6d7784; }
  button { margin-top: 22px; padding: 9px 16px; border-radius: 8px; border: 1px solid #38d9c0;
           background: rgba(56,217,192,.14); color: #38d9c0; cursor: pointer; font-size: 13px; }
</style>
</head>
<body>
  <div class="wrap">
    <h1>HTML 在<span>沙箱</span>里渲染</h1>
    <p>这个页面通过本地路径镜像路由加载，iframe 使用不透明源，脚本可以运行但无法访问应用本身的数据。</p>
    <div class="grid">
      <div class="tile"><b>14</b><span>支持格式</span></div>
      <div class="tile"><b>60+</b><span>高亮语言</span></div>
      <div class="tile"><b>0</b><span>上传字节</span></div>
    </div>
    <button onclick="this.textContent='点击生效 ✓'">测试交互</button>
  </div>
</body>
</html>
`);

/* ---------------------------------------------------------------- data */
write('数据样本.json', JSON.stringify({
  project: 'FileMeow',
  version: '1.0.0',
  private: true,
  bind: { host: '127.0.0.1', port: 4799, autoIncrement: true },
  renderers: [
    { kind: 'markdown', ext: ['md', 'markdown'], editable: true },
    { kind: 'json', ext: ['json', 'jsonc'], editable: true },
    { kind: 'csv', ext: ['csv', 'tsv'], editable: true },
    { kind: 'pdf', ext: ['pdf'], editable: false },
    { kind: 'image', ext: ['png', 'jpg', 'svg', 'webp'], editable: false },
  ],
  limits: { maxTextBytes: 4194304, maxRawBytes: 268435456, grepBudgetMs: 6000 },
  stats: { files: 1284, bytes: 91827364, updatedAt: '2026-12-03T09:20:00+08:00' },
}, null, 2));

write('销售数据.csv', `日期,区域,产品,单价,数量,金额,负责人
2026-11-01,华东,预览器 Pro,299,12,3588,林岚
2026-11-01,华北,预览器 Pro,299,7,2093,赵越
2026-11-02,华南,团队版,899,3,2697,陈默
2026-11-02,华东,团队版,899,5,4495,林岚
2026-11-03,西南,预览器 Pro,299,9,2691,周砚
2026-11-03,华北,个人版,99,24,2376,赵越
2026-11-04,华南,个人版,99,31,3069,陈默
2026-11-04,华东,团队版,899,2,1798,林岚
2026-11-05,西北,预览器 Pro,299,6,1794,周砚
2026-11-05,华北,团队版,899,4,3596,赵越
2026-11-06,华东,个人版,99,18,1782,林岚
2026-11-06,华南,预览器 Pro,299,11,3289,陈默
`);

const wb = XLSX.utils.book_new();
const sheet1 = XLSX.utils.aoa_to_sheet([
  ['季度', '产品线', '收入(万元)', '成本(万元)', '毛利(万元)', '同比'],
  ['Q1', '预览器 Pro', 128.4, 46.2, 82.2, 0.18],
  ['Q1', '团队版', 96.7, 31.5, 65.2, 0.24],
  ['Q2', '预览器 Pro', 143.9, 49.8, 94.1, 0.21],
  ['Q2', '团队版', 118.3, 35.1, 83.2, 0.29],
  ['Q3', '预览器 Pro', 162.5, 52.4, 110.1, 0.26],
  ['Q3', '团队版', 141.0, 38.9, 102.1, 0.33],
  ['Q4', '预览器 Pro', 187.2, 55.6, 131.6, 0.31],
  ['Q4', '团队版', 168.4, 42.3, 126.1, 0.38],
]);
sheet1['!cols'] = [{ wch: 8 }, { wch: 16 }, { wch: 12 }, { wch: 12 }, { wch: 12 }, { wch: 10 }];
XLSX.utils.book_append_sheet(wb, sheet1, '季度经营');
const sheet2 = XLSX.utils.aoa_to_sheet([
  ['模块', '负责人', '状态', '完成度'],
  ['本地服务', '林岚', '已完成', 1],
  ['渲染器', '赵越', '进行中', 0.82],
  ['编辑器', '陈默', '进行中', 0.74],
  ['桌面壳', '周砚', '待开始', 0.1],
]);
XLSX.utils.book_append_sheet(wb, sheet2, '进度');
XLSX.writeFile(wb, path.join(out, '经营报表.xlsx'));

write('分析.ipynb', JSON.stringify({
  cells: [
    { cell_type: 'markdown', metadata: {}, source: ['# 文件类型分布分析\n', '统计当前文件夹下各扩展名的出现次数。'] },
    { cell_type: 'code', execution_count: 1, metadata: {}, source: ['from pathlib import Path\n', 'from collections import Counter\n', '\n', 'c = Counter(p.suffix for p in Path(".").rglob("*") if p.is_file())\n', 'c.most_common(8)'],
      outputs: [{ output_type: 'execute_result', execution_count: 1, metadata: {}, data: { 'text/plain': "[('.js', 42), ('.md', 18), ('.json', 11), ('.css', 7)]" } }] },
    { cell_type: 'code', execution_count: 2, metadata: {}, source: ['total = sum(c.values())\n', 'print(f"共 {total} 个文件")'],
      outputs: [{ output_type: 'stream', name: 'stdout', text: ['共 78 个文件\n'] }] },
  ],
  metadata: { kernelspec: { display_name: 'Python 3', language: 'python', name: 'python3' }, language_info: { name: 'python', version: '3.12.0' } },
  nbformat: 4, nbformat_minor: 5,
}, null, 1));

write('运行.log', `2026-12-03 09:12:04 INFO  server listening on http://127.0.0.1:4799
2026-12-03 09:12:04 INFO  vendor bundles ready (19)
2026-12-03 09:12:07 DEBUG GET /api/bootstrap 200 12ms
2026-12-03 09:12:07 DEBUG GET /api/list?path=C%3A%5CUsers 200 31ms
2026-12-03 09:12:09 WARN  encoding fallback: gbk for 说明.txt
2026-12-03 09:12:11 DEBUG GET /api/file?path=...欢迎使用.md 200 8ms
2026-12-03 09:12:15 ERROR pdf worker failed to start, retrying with fake worker
2026-12-03 09:12:15 INFO  pdf rendered 3 pages
2026-12-03 09:12:22 DEBUG POST /api/save 200 14ms
2026-12-03 09:12:22 INFO  watcher fired: 欢迎使用.md
`);

write('变更.diff', `diff --git a/public/js/preview.js b/public/js/preview.js
index 3f9a1c2..b7d40e8 100644
--- a/public/js/preview.js
+++ b/public/js/preview.js
@@ -12,7 +12,9 @@ const REGISTRY = {
   markdown: renderMarkdown,
   code: renderCode,
   json: renderJson,
+  csv: renderCsv,
+  sheet: renderSheet,
 };
@@ -40,6 +42,7 @@ export function pickRenderer(tab) {
-  return 'code';
+  if (tab.meta?.kind === 'binary') return 'binary';
+  return 'code';
 }
`);

write('说明.txt', `FileMeow 示例目录
=================

这里放着用来体验各种渲染器的真实文件：

  欢迎使用.md        Markdown 渲染、任务清单、代码块
  设计系统落地规划.md 表格与长文档排版
  渲染管线.js        JavaScript 高亮与大纲
  主题.ts            TypeScript 类型与函数
  统计.py            Python 缩进与注释
  样式.css           CSS 变量
  页面.html          沙箱内可交互的网页
  数据样本.json      可折叠的 JSON 树
  销售数据.csv       可排序筛选的表格
  经营报表.xlsx      多工作表 Excel
  分析.ipynb         Notebook 单元与输出
  运行.log           日志着色
  变更.diff          差异着色
  打包样本.zip       压缩包条目浏览
  文档.pdf           PDF 分页渲染

试试：选中文件后按 Ctrl+Shift+D 进入分屏，改几个字再按 Ctrl+S。
`);

/* ---------------------------------------------------------------- pdf */
function makePdf() {
  const lines = [
    ['FileMeow Sample Document', 22, 720],
    ['This PDF is generated locally so the PDF renderer can be exercised', 11, 690],
    ['without any network access. It contains three pages of plain text.', 11, 674],
    ['Page 1 - Overview', 15, 630],
    ['The preview panel streams pages lazily with IntersectionObserver,', 11, 606],
    ['renders each page to a canvas at device pixel ratio (capped at 2),', 11, 590],
    ['and can overlay a selectable text layer on demand.', 11, 574],
    ['Zoom, fit-width and page navigation live in the toolbar above.', 11, 542],
  ];
  const page2 = [
    ['Page 2 - Editing model', 15, 720],
    ['Text files open in CodeMirror with per-tab undo history.', 11, 690],
    ['Ctrl+S writes back through an atomic temp-file rename.', 11, 674],
    ['If the file changed on disk meanwhile, a conflict dialog appears', 11, 642],
    ['offering: cancel, discard and reload, or force overwrite.', 11, 626],
  ];
  const page3 = [
    ['Page 3 - Privacy', 15, 720],
    ['The server binds 127.0.0.1 only and rejects foreign Host headers.', 11, 690],
    ['No file content ever leaves this machine.', 11, 674],
    ['Deletions go to the Windows Recycle Bin.', 11, 658],
  ];
  const streams = [lines, page2, page3].map((rows) => {
    const body = rows.map(([text, size, y]) => `BT /F1 ${size} Tf 60 ${y} Td (${text.replace(/[()\\]/g, '\\$&')}) Tj ET`).join('\n');
    return body;
  });
  const objects = [];
  const pageIds = [4, 6, 8];
  objects[1] = '<< /Type /Catalog /Pages 2 0 R >>';
  objects[2] = `<< /Type /Pages /Kids [${pageIds.map((i) => `${i} 0 R`).join(' ')}] /Count 3 >>`;
  objects[3] = '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>';
  streams.forEach((body, i) => {
    const pid = pageIds[i];
    objects[pid] = `<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents ${pid + 1} 0 R >>`;
    objects[pid + 1] = `<< /Length ${Buffer.byteLength(body)} >>\nstream\n${body}\nendstream`;
  });
  let pdf = '%PDF-1.4\n';
  const offsets = [];
  for (let i = 1; i < objects.length; i++) {
    offsets[i] = Buffer.byteLength(pdf);
    pdf += `${i} 0 obj\n${objects[i]}\nendobj\n`;
  }
  const xref = Buffer.byteLength(pdf);
  pdf += `xref\n0 ${objects.length}\n0000000000 65535 f \n`;
  for (let i = 1; i < objects.length; i++) pdf += `${String(offsets[i]).padStart(10, '0')} 00000 n \n`;
  pdf += `trailer\n<< /Size ${objects.length} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`;
  return Buffer.from(pdf, 'latin1');
}
write('文档.pdf', makePdf());

/* ---------------------------------------------------------------- archive */
const zip = zipSync({
  'README.txt': strToU8('这是压缩包内的说明文件。\nFileMeow 可以直接预览压缩包中的文本条目。\n'),
  'config.json': strToU8(JSON.stringify({ name: 'nested', port: 4799, features: ['preview', 'edit'] }, null, 2)),
  'src/index.js': strToU8('export const hello = () => "来自压缩包内部";\n'),
  'assets/icon.svg': strToU8('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"><rect width="64" height="64" rx="14" fill="#101317"/><circle cx="32" cy="32" r="16" fill="none" stroke="#38d9c0" stroke-width="4"/></svg>'),
}, { level: 6 });
write('打包样本.zip', Buffer.from(zip));

/* ---------------------------------------------------------------- docx */
function makeDocx() {
  const W = 'http://schemas.openxmlformats.org/wordprocessingml/2006/main';
  const para = (style, runs) => `<w:p><w:pPr>${style ? `<w:pStyle w:val="${style}"/>` : ''}</w:pPr>${runs}</w:p>`;
  const run = (text, opts = {}) => `<w:r>${opts.bold ? '<w:rPr><w:b/></w:rPr>' : opts.italic ? '<w:rPr><w:i/></w:rPr>' : ''}<w:t xml:space="preserve">${text}</w:t></w:r>`;
  const cell = (text, header) => `<w:tc><w:tcPr/>${para(null, run(text, { bold: !!header }))}</w:tc>`;
  const table = `<w:tbl><w:tblPr/><w:tblGrid><w:gridCol w:w="2400"/><w:gridCol w:w="2400"/><w:gridCol w:w="2400"/></w:tblGrid>
${[['格式', '渲染器', '能力'], ['Markdown', 'markdown', '实时渲染 / 任务列表'], ['PDF', 'pdf', '分页 / 缩放'], ['Excel', 'sheet', '多工作表 / 排序']]
  .map((row, i) => `<w:tr>${row.map((c) => cell(c, i === 0)).join('')}</w:tr>`).join('\n')}
</w:tbl>`;
  const document = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:document xmlns:w="${W}"><w:body>
${para('Heading1', run('FileMeow Word 示例文档'))}
${para(null, run('这是一份在本地生成的 .docx 文件，用来验证 Word 预览器：标题、正文、粗体、斜体、列表与表格都会被解析为 HTML。'))}
${para('Heading1', run('支持的能力'))}
${para(null, run('段落解析：') + run('mammoth', { bold: true }) + run(' 会把 OOXML 转换为干净的 HTML，再用 DOMPurify 清洗。'))}
${para(null, run('样式映射：') + run('Title / Heading 1 / Heading 2 / Strong / Emphasis', { italic: true }) + run(' 都会映射为对应标签。'))}
${para(null, run('表格：下方是一张示例表格。'))}
${table}
${para('Heading2', run('为什么要在本地转换'))}
${para(null, run('所有解析都在本机完成，文件内容不会上传到任何服务器。'))}
<w:sectPr/></w:body></w:document>`;
  const styles = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:styles xmlns:w="${W}">
<w:style w:type="paragraph" w:styleId="Heading1"><w:name w:val="heading 1"/></w:style>
<w:style w:type="paragraph" w:styleId="Heading2"><w:name w:val="heading 2"/></w:style>
<w:style w:type="character" w:styleId="Strong"><w:name w:val="Strong"/></w:style>
<w:style w:type="character" w:styleId="Emphasis"><w:name w:val="Emphasis"/></w:style>
</w:styles>`;
  const contentTypes = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
<Default Extension="xml" ContentType="application/xml"/>
<Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
<Override PartName="/word/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"/>
</Types>`;
  const rootRels = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
</Relationships>`;
  const docRels = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
</Relationships>`;
  return zipSync({
    '[Content_Types].xml': strToU8(contentTypes),
    '_rels/.rels': strToU8(rootRels),
    'word/document.xml': strToU8(document),
    'word/styles.xml': strToU8(styles),
    'word/_rels/document.xml.rels': strToU8(docRels),
  }, { level: 6 });
}
write('产品说明.docx', Buffer.from(makeDocx()));

/* ---------------------------------------------------------------- pptx */
function makePptx() {
  const slide = (title, paras) => `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<p:sld xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main">
<p:cSld><p:spTree><p:nvGrpSpPr><p:cNvPr id="1" name=""/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr/>
<p:sp><p:nvSpPr><p:cNvPr id="2" name="Title"/><p:cNvSpPr><a:spLocks noGrp="1"/></p:cNvSpPr><p:nvPr><p:ph type="title"/></p:nvPr></p:nvSpPr><p:spPr/><p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:r><a:rPr lang="zh-CN" dirty="0"/><a:t>${title}</a:t></a:r></a:p></p:txBody></p:sp>
<p:sp><p:nvSpPr><p:cNvPr id="3" name="Content"/><p:cNvSpPr><a:spLocks noGrp="1"/></p:cNvSpPr><p:nvPr><p:ph idx="1"/></p:nvPr></p:nvSpPr><p:spPr/><p:txBody><a:bodyPr/><a:lstStyle/>
${paras.map(({ text, lvl }) => `<a:p><a:pPr lvl="${lvl}"/><a:r><a:rPr lang="zh-CN" dirty="0"/><a:t>${text}</a:t></a:r></a:p>`).join('\n')}
</p:txBody></p:sp>
</p:spTree></p:cSld></p:sld>`;
  const slides = [
    slide('FileMeow 演示文稿示例', [
      { text: '在本地解析 OOXML，不依赖 Office', lvl: 0 },
      { text: '幻灯片按页渲染为卡片，可提取大纲', lvl: 1 },
      { text: '支持备注、图片与文本层级', lvl: 1 },
    ]),
    slide('覆盖的文件格式', [
      { text: '文档：Markdown / Word / PDF / PowerPoint', lvl: 0 },
      { text: '数据：JSON / CSV / TSV / Excel', lvl: 0 },
      { text: '其余：代码 / 压缩包 / Notebook', lvl: 0 },
    ]),
    slide('安全边界', [
      { text: '服务只监听 127.0.0.1，并校验 Host 与 Origin', lvl: 0 },
      { text: 'HTML 预览运行在 sandbox iframe 中', lvl: 0 },
      { text: '删除文件默认进入回收站', lvl: 0 },
    ]),
  ];
  const contentTypes = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
<Default Extension="xml" ContentType="application/xml"/>
<Override PartName="/ppt/presentation.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml"/>
${slides.map((_, i) => `<Override PartName="/ppt/slides/slide${i + 1}.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.slide+xml"/>`).join('\n')}
</Types>`;
  const rootRels = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="ppt/presentation.xml"/>
</Relationships>`;
  const presentation = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<p:presentation xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main">
<p:sldIdLst>${slides.map((_, i) => `<p:sldId id="${256 + i}" r:id="rId${i + 1}"/>`).join('')}</p:sldIdLst>
<p:sldSz cx="12192000" cy="6858000"/><p:notesSz cx="6858000" cy="9144000"/>
</p:presentation>`;
  const presRels = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
${slides.map((_, i) => `<Relationship Id="rId${i + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide" Target="slides/slide${i + 1}.xml"/>`).join('\n')}
</Relationships>`;
  const entries = {
    '[Content_Types].xml': strToU8(contentTypes),
    '_rels/.rels': strToU8(rootRels),
    'ppt/presentation.xml': strToU8(presentation),
    'ppt/_rels/presentation.xml.rels': strToU8(presRels),
  };
  slides.forEach((xml, i) => { entries[`ppt/slides/slide${i + 1}.xml`] = strToU8(xml); });
  return zipSync(entries, { level: 6 });
}
write('产品演示.pptx', Buffer.from(makePptx()));

console.log(`[samples] ${fs.readdirSync(out).length} files written to ${out}`);