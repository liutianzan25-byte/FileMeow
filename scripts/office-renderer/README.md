# Rebuilding the embedded Office renderers

FileMeow ships three prebuilt web apps — `office/renderer/{word,slides,sheets}.html`
plus `office/renderer/assets/*` — built from the **vendored GenOffice sources**
inside `node_modules/@bitclub.ai/opendesk-office` (`dist/vendor/apps/...`).

That means the engine UI (the native ribbon, its tabs, dialogs, AI panel, fonts)
**can** be changed or removed — not by editing the minified bundles, but by
rebuilding from those sources.

## Prerequisites

The build needs the engine package and Vite. They are listed in
`devDependencies`, so a normal `npm install` is enough:

```powershell
npm install                 # pulls @bitclub.ai/opendesk-office (~112 MB) + vite
```

> These are build-time only. The shipped app never loads them: `office/` and
> `electron/office-hosts.cjs` are self-contained.

## Rebuild a renderer

```powershell
node scripts/office-renderer/prepare.mjs word      # or: slides
$env:TEMP = "$PWD\artifacts\temp"; $env:TMP = $env:TEMP   # esbuild needs a writable temp
$env:OFFICE_RENDERER_KIND = 'word'                 # or: slides
node node_modules/vite/bin/vite.js build --config scripts/office-renderer/vite.config.mjs
```

Output lands in `artifacts/office-renderer/<kind>/` — **never** straight into
`office/`. Compare it with the current runtime before copying anything:

```powershell
Get-ChildItem artifacts/office-renderer/word -Recurse -File | Measure-Object Length -Sum
```

Copy into the app only after the build is clean:

```powershell
Copy-Item artifacts/office-renderer/word/* office/renderer/ -Recurse -Force
```

`prepare.mjs` regenerates the HTML input from `office/renderer/<kind>.html`, so
the FileMeow chrome CSS, the theme bootstrap and the `fp-ready` gate stay in
sync with the shipped file. The build has to run **inside the package's
renderer directory**: importing the published entry from outside produces an
empty chunk (Rollup drops the side-effect import).

| kind | source app | entry | built main chunk |
| --- | --- | --- | --- |
| word | `vendor/apps/docs` | `main.tsx` | 5.4 MB |
| slides | `vendor/apps/slides` | `main.tsx` | 2.9 MB (+ three.js 729 KB) |

## What the build proved (2026-12-11)

* 607 modules, ~3.5 s, a 5.4 MB `main-*.js` plus fonts/workers for the Word
  renderer.
* Fonts and workers come out **byte-identical** to the shipped ones (same
  content hashes), so the vendored sources are exactly what produced
  `office/renderer`.

## Measured: the ribbon tabs are not the weight

`prune.mjs` blanks the 设计 / 引用 / 邮件 / 审阅 tab branches and drops their
imports. Same pipeline, before vs after:

| build | main chunk |
| --- | --- |
| pristine | 5,463 KB |
| pruned | 5,399 KB |

**64 KB — 1.2 %.** The tab components are small; the bundle is the editor engine
(docx-engine, tiptap/ProseMirror, i18n tables), which Word rendering needs. The
AI assistant surface is already a stub in this package (`assistant-panel.tsx` is
0 bytes), so there is nothing to remove there either.

In other words: cutting unused *UI code* is not how this app gets smaller. The
real wins measured so far were the 14 MB of fonts (needed for fidelity) and the
184 non-Chinese locale chunks (~9.1 MB) that the pinned `zh-CN` locale never
requests.

## Before pruning: the ribbon is not dead weight

FileMeow's band is not drawn from scratch — it *moves native buttons* (font
family/size, B/I/U, 删除线, 段落, 项目符号, 下划线, 页边距, 行距, 页码, and the 插入
groups). Removing those from the engine breaks the band.

Pruning therefore has two separate jobs:

1. **Make the band self-sufficient** — drive the commands through the engine
   API instead of moving native DOM. `public/js/render/compact/slides.js` already
   shows the technique (`ribbonProps()` walks the React fiber to reach
   `onStrike` / `onFormatBrushClick`).
2. **Delete the engine UI** — tabs nobody can reach (设计 / 布局 / 引用 / 邮件),
   the AI panel (`@genoffice/ui/ai-*`), the Word-side PDF preview worker, etc.

Do 1 then 2. Doing only 2 silently removes the controls; doing only 1 leaves the
native ribbon in the bundle.
