# GenOffice → WebView2 bridge: migration notes

> This is the bridge design/migration record. The old Electron host, standalone
> `webview2/` experiment and legacy test scripts have been removed. The current
> shared implementation lives in `native/src/Hosting/Server.cs` and
> `native/assets/bridge/word-desktop-shim.js`; paths below describe the
> historical investigation unless stated otherwise.

Status: **server half done, renderer half not started.**

## What the Electron host did

`electron/office-hosts.cjs` (built from `office-hosts-entry.mjs`) used the
package's `createOpenDeskOfficeHost()`: it registered custom protocols
(`genoffice-docx-media:`, `genoffice-slide-media:`), a `session` partition,
~119 IPC channels, and injected `office/preload/*.cjs` into each `<webview>`.
The preload exposed `window.wordDesktop` (78 methods used by the renderer) and
`window.openDeskOfficeWordHostBridge`.

## Inventory (measured from the vendored sources)

* `dist/vendor/apps/docs/src/preload/index.ts` — **119** `ipcRenderer` channels
  (`invoke`/`send`/`on`). Groups: `app:*`, `docs:*`, `files:*`, `spell:*`,
  `office:*`, `ai:*`, `zotero:*`, `kb:*`, `project:*`, `win:*`.
* `dist/vendor/apps/docs/src/renderer` — **78** `wordDesktop.*` methods actually
  called, e.g. `consumePendingOpenDocx`, `openDocxPath`, `saveDocx`,
  `saveDocxAs`, `saveDocxTo`, `getTheme`, `getDocumentTheme`, `getLanguage`,
  `fontMetrics`, `listFontFamilies`, `pickImage`, `exportPdf`, `print`,
  `onCloseCheck` / `reportCloseCheck`, `onCloseSaveRequest` /
  `reportCloseSaveResult`, `onThemeChanged`, `onOpenDocx`.
* `OpenDocxResult = { path, name, dataUrl, hash, encrypted }` (or
  `{ needsPassword: true }`, or `null`). The docx bytes reach the renderer as
  a `dataUrl` string. `saveDocx*` take `(path, data: ArrayBuffer, ...)`.
* Not yet located: the `handOffBytes()` implementation that builds `dataUrl`
  (it is not in `dist/main.js` nor `docs-main.ts`; imported from a package and
  likely a `genoffice-docx-media:` URL). **First task next round**: find it and
  reproduce the same URL shape over `http://127.0.0.1:<port>/office-media/...`.

## Server half implemented (C#, tested)

| Endpoint | Purpose | Verified |
| --- | --- | --- |
| `GET /office/*` | serves `office/renderer/*` + 47.6 MB of assets | `word.html` 200 / 2586 B; `word-*.js` 200 / 726 B |
| `GET /api/office/bytes?path=` | file → `{path,name,size,mtime,base64}` | 产品说明.docx: size 2254, base64 3008 chars |
| `POST /api/office/write` | `{path, base64}` → atomic binary write | `hello docx` round-trip |
| `POST /api/office/handoff` + `GET /office-media/handoff/<token>` | one-shot document bytes, same contract as `handOffBytes()`/`takeHandoff()` | docx 2254 B: first GET 200 with identical SHA-256, second GET 404 |

Package with the editor assets: **772 files / 55.69 MB** (`office/` = 47.64 MB),
still ~1/7 of the 412.6 MB Electron install.

## Open path, decoded

`loadDocx()` returns `{ path, name, dataUrl, hash, encrypted }` where
`dataUrl = handOffBytes(bytes)` → `${LAZY_MEDIA_SCHEME}://handoff/<uuid>`
(`genoffice-docx-media://`). The renderer `fetch()`es that URL.
The C# host reproduces it as an HTTP token URL (verified above), so open can be
bridged without a custom scheme.

## Known gap: the media scheme

Embedded images inside a docx are requested as `genoffice-docx-media://…`
directly by the engine (`lazy-media`), not through the handoff. WebView2 cannot
register a scheme like Electron's `protocol.handle`; the equivalent is
`CoreWebView2.AddWebResourceRequestedFilter("genoffice-docx-media://*")` plus a
`WebResourceRequested` handler that resolves the entry from the docx zip. That is
the next implementation piece, together with the `wordDesktop` shim.

## Plan

1. **Open/save only**: implement a `window.wordDesktop` shim injected into the
   editor frame (`AddScriptToExecuteOnDocumentCreatedAsync`) plus a C# channel
   dispatcher; map `consumePendingOpenDocx`, `openDocxPath`, `saveDocx`,
   `saveDocxAs`, `saveDocxTo`, theme/language.
2. **Frame hosting**: FileMeow's `render/office.js` uses a `<webview>` element
   that WebView2 does not have. Add an iframe path (`/office/renderer/word.html`)
   and a small parent-side relay (iframe ↔ top page ↔ C#).
3. **Close/dirty flow**: `docs:close-check` / `docs:close-save-request` are how
   the Electron host asked the editor whether it is dirty; reproduce with the
   same channels.
4. **Stubs**: AI / zotero / kb / project / merge / password channels answer with
   neutral values (FileMeow does not use them).

## Renderer half: the wordDesktop shim (implemented)

`scripts/office-bridge/gen-word-desktop-shim.mjs` parses the package preload
(`preload/index.ts`) and generates `webview2/bridge/word-desktop-shim.js`:
**119 methods** mapped to their channels (88 invoke, 18 on, 9 send, 1 sendSync,
3 special). The host injects it into every document with
`AddScriptToExecuteOnDocumentCreatedAsync`, so `window.wordDesktop` and
`window.openDeskOfficeWordHostBridge` exist before the editor boots.

Transport: `POST /api/office/rpc {channel, args}` -> `{ok, result}`; ArrayBuffer
arguments travel as `{ "$b64": "..." }`; `on*` subscriptions use
`GET /api/office/events` (SSE).

Verified over HTTP (the same code path the shim uses):

| Flow | Result |
| --- | --- |
| `app:get-theme` / language / author | `dark`, `zh-CN`, `FileMeow` |
| `word-host:prepare-open-path` -> `docs:consume-pending-open` | `{path,name,dataUrl,hash,encrypted}`; fetching `dataUrl` yields identical SHA-256 |
| `docs:save` with `{ "$b64": ... }` | file written, `{ok:true}` |
| `docs:save-as` | SaveFileDialog (or `FILEMEOW_SAVE_DIR`), writes and returns the path |

## Remaining after this round

1. Frame hosting in FileMeow UI: `public/js/render/office.js` builds a
   `<webview>`; load `/office/renderer/word.html?file=...` in an iframe instead.
2. Media scheme for embedded images: `AddWebResourceRequestedFilter` +
   `WebResourceRequested` serving the entry from the docx zip.
3. Close/dirty handshake (`docs:close-check`, `docs:close-save-request`).
4. Stubs for AI / zotero / kb / project / merge / password channels.

## Frame hosting (this round)

- The shim now advertises `window.__filemeowOfficeRoot = "/office"`, so
  `preview.pickRenderer()` routes docx/xlsx/pptx to the editor instead of the
  read-only preview (Electron still keys off `peekDesktop.officeRoot`).
- `render/office.js` has a frame mode (`window.chrome.webview` present): the
  editor page `/office/renderer/<kind>.html?file=...` runs in a same-origin
  iframe, the lite chrome is evaluated inside it, and `window.__filemeowOffice`
  exposes `execute()` so `saveActive()` drives `window.__fpSave()` in both hosts.
- Package: 774 files / 55.73 MB.

Still open: the `genoffice-docx-media://` scheme for embedded images, the
dirty/close handshake, and any visual verification (no GUI in this sandbox).

## Dirty tracking without the Electron poll (this round)

The Word and Sheets chrome publish `window.__fpDocHash()` (a hash of the
ProseMirror / workbook model). In frame mode `render/office.js` polls that
signature every 1.2 s, compares it with `tab.savedHash` captured at open and
after every save (`main.js saveActive()`), and updates the tab dot. Undo back
to the saved text therefore clears the dot. Slides has no such signature and
is left without a dirty indicator for now.

## Media: the custom scheme is not needed on this path

Electron slims large docx files (`openLazyDocx`, >= 1 MB of media) and serves
the stripped pictures from `genoffice-docx-media://`. That trimming happens in
the Electron main process; the WebView2 host hands the renderer the *full*
docx (handoff URL), so no placeholder ever references the custom scheme and the
renderer decodes pictures from the archive itself. If photo-heavy files turn out
to need the scheme after all, it is `AddWebResourceRequestedFilter` + a zip
lookup in C#.

Still open: slides dirty state, close/quit confirmation with unsaved Office
edits, and visual verification (no GUI in this sandbox).

## Close confirmation (this round)

Electron intercepted the window close in the main process and asked each Office
editor for its dirty state. The WebView2 host does the same from the form side:

- `Program.cs` `OnFormClosing` cancels the close, runs
  `JSON.stringify(window.__filemeowDirtyCheck())` in the page, and shows a
  Save / Discard / Cancel prompt; Save runs `window.__filemeowSaveAllDirty()`
  (sequentially: activate → saveActive) before closing.
- `main.js` exposes those two hooks; they read `state.tabs` dirty flags, which
  the Office dirty poll maintains through `__fpDocHash`.

Not covered: closing a single Office *tab* with unsaved edits still closes
without prompting (the Electron build asks the guest editor).

Verification status: compiles; the page hooks are in the package. The prompt
itself needs a real window (no GUI in this sandbox).

## Diagnostics log (this round)

The host writes `%LOCALAPPDATA%\FileMeowWebView2\host.log` (override with
`FILEMEOW_WV2_LOG`): startup URL, shim injection size, navigation result,
`FrameCreated`, `ProcessFailed`, and page errors/rejections forwarded from both
the top document and the editor iframe (the shim posts them; the host listens on
`WebMessageReceived` and on each `CoreWebView2Frame`).

SDK note: this WebView2 build has no `ConsoleMessageReceived`, so `console.*`
output is not captured — only real `error`/`unhandledrejection` events.

Batch close: `closeMany()` already loops `requestClose()`, so the dirty guard
applies to 关闭其他 / 全部关闭 as well (verified in `public/js/main.js`).

## Per-frame open tokens (this round)

The bridge used one global "pending open path" slot. With two Office tabs
booting together the second `prepareDocxPath()` overwrote the first, and the
first editor would consume the wrong document. Now:

- the shim derives a token per frame (`?fpToken=` or a random id) and sends it
  with `word-host:prepare-open-path`;
- the host keys pending opens by that token (`Dictionary<string,string>`);
- `consumePendingOpenDocx()` is generated to pass the same token.

Verified over RPC: prepare(A=doc1), prepare(B=doc2) -> consume(A) returns doc1,
consume(B) returns doc2, re-consuming A returns null, and an unknown token
returns null.

Found by inspection rather than by the user: `consumePendingOpenDocx` was
forwarding no arguments at all, so with token keying every open would have come
back null (a blank editor). The generator now special-cases that method.

## Scope: Word only, for now (this round)

The three editors expose *different* preload globals:

| app | globals |
| --- | --- |
| docs (Word) | `wordDesktop`, `aiNamingApi`, `projectApi` (the last two are type-only in this renderer) |
| slides (PPT) | `slidesApi`, `aiNamingApi`, `desktop`, `projectApi` |
| sheets (Excel) | `desktopApi`, `aiNamingApi`, `nativeSpell` |

The generated shim only covers `wordDesktop`, so routing xlsx/pptx to the
WebView2 editor would open renderers whose own APIs are undefined. `pickRenderer`
now sends Excel/PowerPoint to the read-only previews in that host and only docx
to the editor; `renderOffice` refuses non-Word frames as a second guard.

Porting Excel/PPT means generating `slidesApi` / `desktopApi` shims (same
generator, different preload file and global name) plus host handlers for their
open/save channels — a separate step.

## Boot-shape audit (this round)

- `app:get-language` returned `zh-CN`, but the renderer types the reply as
  `"zh" | "en" | ...`; now returns `zh`.
- `office:list-font-families` returned `[]`; now enumerates real OS families
  via `System.Drawing.FontFamily.Families` (298 names on this machine).
- Confirmed the reply shapes against the package types: `AutoSaveDefault`
  `{ on, updatedAt }` and `AiPanelPrefs` `{ side, fontSize, customFontSize,
  spellcheck, openInNewDocs, showAiSidebar }`.
- Served every asset type the editor loads and checked status + MIME:
  `word-*.js`, 11 MB `main-*.js`, `.mjs` worker, `.css`, `.ttf`, `.woff2` (CJK
  subsets) all return 200 with `text/javascript`, `text/css`, `font/ttf` or
  `font/woff2`. Relative `./assets/...` paths resolve under `/office/renderer/`.
- `word.html` has no CSP, so the injected shim and same-origin fetches are not
  blocked.

## SSE lifetime fix + theme push (this round)

Bug: both event streams returned from the request handler immediately after
writing the hello frame, and `ClientLoop` closes the socket when the handler
returns — so every SSE connection died right after hello. The UI would have
shown no live file-watch updates, and every `on*` subscription in the shim would
have reconnected forever. Both endpoints now share `ServeSse()`, which holds the
handler (and therefore the socket) open and pings every 25 s.

Verified: `GET /api/office/events` stays open and receives
`app:theme-changed light` then `dark`; `/api/events` stays separate and only
sees its own `hello` (no cross-talk between the two channels).

Theme push: `applyTheme()` posts `/api/office/theme` when running under
WebView2, and the host broadcasts `app:theme-changed` to editor frames, which
the shim delivers to `wordDesktop.onThemeChanged`.

## Boot contract read from the real chunk (this round)

`word.html` loads a 726-byte bootstrap that does exactly this:

1. `file = ?file=`;
2. `await openDeskOfficeWordHostBridge.prepareDocxPath(file)` (our shim -> RPC);
3. `await import("./main-DCstLnUv.js")` with 8 static deps;
4. `await waitForOpenDeskOfficeDocumentReady()` (MutationObserver on `.app` /
   `.app-shell`, no IPC);
5. `notifyEditorVisible()` / `notifyDocumentReady()` (our no-ops).

All 8 deps were fetched and checked: `main-DCstLnUv.js`, `headless-export-*`,
`math-*`, `fonts-*`, two CSS files, `preload-helper-*` — 200 with the right MIME.

## Editor watchdog + read-only fallback (this round)

The frame pane now polls for `.app` / `.app-shell` inside the iframe. If the
editor has not mounted after 12 s it shows "重试 / 只读打开": retry reloads the
frame; read-only sets `tab.officeDisabled` and re-renders the tab with the
built-in preview renderer. A broken bridge therefore degrades to a readable file
instead of a blank pane. The watchdog timer is cleared by `releaseOfficeTab`.

## Save target follows the visible editor (this round)

Bug found by reading the tab-switch path: `window.__filemeowOffice` was only
assigned when a view was *created*, and `hideEntry` only cleared it for webview
hosts (`null === undefined` never matched the iframe case). Consequences with two
Office tabs, or an Office tab plus a text tab: `saveActive()` acted on the last
created editor, so Ctrl+S on a text tab would write the Office document instead.

Fix: `showEntry()` republishes the global (webview, frame, kind, pageUrl,
execute) for the view being shown; `hideEntry` / `releaseOfficeTab` clear it by
identity; `saveActive()` only consults it when the active tab is an Office tab.

Also verified: `__fpSave` really exists in all three compact chromes
(`word.js:2438`, `sheets.js:373`, `slides.js:1240`) and works by blurring the
editor and clicking the engine save button, which calls `saveDocx` -> our RPC.

External changes were already safe: `main.js` refuses to auto-reload a dirty
tab and offers a manual 重载 action.

## Caching + CSP-independent hint (this round)

- Hashed bundles under `/office/renderer/assets/` now reply
  `Cache-Control: public, max-age=31536000, immutable`; pages reply `no-cache`.
  Every Office tab builds a fresh iframe, so without this each one re-downloaded
  ~40 MB from the loopback server. Verified with HEAD requests.
- `WriteHeaders` no longer forces `no-store` when the response already sets
  `Cache-Control` (it was emitting two conflicting headers).
- `public/js/host-hints.js` is a normal same-origin script loaded by
  `index.html`: it sets `__filemeowOfficeRoot` / `__filemeowHost` only when
  `chrome.webview` exists. The Office routing decision therefore no longer
  depends on the injected script being exempt from the page CSP
  (`script-src 'self'`). No-op in Electron.
- CSP check: `frame-src 'self'` allows the editor iframe and
  `connect-src 'self'` allows the `/api/office/rpc` fetches.

## Automated shim contract test (this round)

`scripts/office-bridge/test-shim.mjs <baseUrl> <docx>` runs the real generated
shim inside a Node VM with a minimal window/location/fetch environment and
drives the same calls the bootstrap and the editor make. It needs a running
FileMeowServer.exe; 14 checks, all passing:

- shim defines wordDesktop, openDeskOfficeWordHostBridge, __filemeowOfficeRoot;
- getTheme = dark, getLanguage = zh (enum-valid), listFontFamilies = 296 names,
  listDocsTabs is an array, confirmDocumentReplace = true;
- prepareDocxPath -> consumePendingOpenDocx returns the document, its dataUrl
  yields byte-identical content, and the handoff is one-shot (404 on 2nd fetch);
- saveDocx(path, ArrayBuffer) writes the file; a second consume returns null.

It caught a real bug: encode() used value instanceof ArrayBuffer, which fails
for buffers created in another realm, so the save channel received an empty
object (invalid base64). The shim now also accepts [object ArrayBuffer] and
[object SharedArrayBuffer].

## Excel / PowerPoint feasibility (measured)

Each app ships its own preload and exposes different globals; the Word shim
does not cover them. Measured from the vendored sources:

| app | preload | channels | host methods its renderer calls |
| --- | --- | --- | --- |
| slides (ppt) | 30 KB | 222 | 157 (`slidesApi.*`) |
| sheets (xlsx) | 166 KB | 27 literal (built dynamically, undercounted) | 58 (`desktopApi.*`) |

Work needed per app: (1) extend the generator to emit every
`exposeInMainWorld(name, ident)` object, (2) host handlers for its open/save
channels (payload shapes differ from docs), (3) re-enable the route in
`pickRenderer` and drop the `kind !== word` guard. That is a separate
multi-round piece; the Word bridge should be verified in a real window first so
the same patterns are not copied across three apps blindly.

Verification steps for the UI live in `webview2/VERIFY.md`.

## Generic preload shims for slides/sheets (this round)

`scripts/office-bridge/gen-app-shim.mjs <preload.ts> <out.js> [ipc-channels.ts]`
generates a shim for *any* GenOffice preload: it reads every
`contextBridge.exposeInMainWorld(name, ident)` pair and re-exposes each object
on the RPC/SSE bridge. Two parser details mattered:

- the sheets API uses method shorthand (`onThemeChanged(handler) { ... }`), not
  arrow properties, and its channels come from `IPC_CHANNELS.<key>` — the
  generator now resolves both (53 methods, was 9);
- object bodies are brace-matched instead of sliced at the next line-leading
  `}`, which used to truncate on nested objects.

Generated: `slides-shim.js` (210 methods across `slidesApi`, `aiNamingApi`,
`desktop`, `projectApi`) and `sheets-shim.js` (53 methods: `desktopApi`,
`aiNamingApi`). The host now injects every `bridge/*.js`, sorted.

Build bug fixed: `Copy-Item $bridge $out\bridge -Recurse` had been nesting the
folder inside an existing destination, so only the word shim shipped. The copy
now clears the destination first.

Contract test extended: all three shims load in the VM harness, expose their
globals, and answer the shared `getTheme` channel. The remaining gap for Excel/
PPT is host-side: their open/save channels (`slides:*`, `workbook:*`) have no
dispatcher cases yet.

## Why Excel/PPT cannot use this bridge (finding, this round)

The three apps split the document model differently, and that decides what a
host port can do:

| app | who owns the document | what the renderer asks the host for |
| --- | --- | --- |
| docs (Word) | **renderer** | file bytes in (`loadDocx` -> handoff URL), bytes out (`docs:save`) |
| slides (PPT) | **main process sessions** (`sessions.get(wcId)`, `openAndBuild()`, `writeDeckFile()`) | a *built deck program*, not bytes |
| sheets (Excel) | **main process sessions + sidecar** (`saveWorkbook(event, input)`, journaled cell edits) | session ids and edit journals |

Evidence: `slides-main.ts:1782` `slides:open-path` -> `openAndBuild()`;
`slides-main.ts:4934` `slides:save` writes from `session.opened`;
`sheets-main.ts` `workbook:save` calls `saveWorkbook(event, input)` with a
`sessionId` and `editsTransferId`. Porting those means reimplementing a PPTX
parser/program builder and an XLSX session engine plus writer in the host —
out of scope for a bridge.

The generated `slides-shim.js` / `sheets-shim.js` were therefore removed from
`webview2/bridge/` (they would expose APIs whose host side can never answer).
`gen-app-shim.mjs` stays as the analysis tool that produced this measurement.

Resulting scope: **Word editing in the WebView2 build; Excel and PowerPoint
stay on the built-in read-only previews.**

## In-app bridge self-test (this round)

`GET /api/office/selftest` runs seven checks with the host's own APIs: sample
docx present, file read, handoff URL minted, handoff bytes identical, handoff
one-shot, write access (%LOCALAPPDATA%\FileMeowWebView2 first, TEMP fallback),
font list. The editor fallback card now has a 自检 button that fetches this and
renders the report inline, so a user can paste a precise result instead of
describing a blank pane.

Also fixed there: the card's 重试 handler referenced `frame` outside its scope,
so retry threw a ReferenceError instead of reloading the iframe.

In this sandbox the test reports 6/7: write access fails because child
processes cannot write %LOCALAPPDATA% / %TEMP% here. The app itself writes
port.txt under %LOCALAPPDATA%\FileMeowWebView2 on a normal machine, so that
check is expected to pass for the user.

## UI API contract test — four real bugs found (this round)

`scripts/test-ui-api.mjs <baseUrl> [dir]` exercises the endpoints the UI uses
(bootstrap/config/list/file/raw+Range/save/rename/duplicate/search/grep/
watch+SSE/delete/new-file) — 18 checks, all green after these fixes:

1. `List()` only accepted `object[]`, but JavaScriptSerializer returns
   ArrayList. `/api/watch` therefore registered the literal string
   "System.Collections.ArrayList" as a path and **file watching never worked**.
2. `/api/rename` resolved a relative target against the server cwd (the app
   root), so renaming "a.md" moved the file into the install directory.
3. Our own saves are temp-file + rename, so the watcher emitted `removed` and
   the UI would have shown 文件已被外部删除 after every save. Recent writes are
   now remembered for 4 s and filtered out of the watcher.
4. The .cs sources had no BOM, so csc read them as ANSI and every Chinese
   server message was mojibake (目标名称已存在 was garbage). Added a UTF-8 BOM.

Also added `FILEMEOW_WV2_DATA` to relocate the settings dir (~/.qoder-file-meow
by default, shared with the Electron build) so tests run hermetically.

## Host API tests: 23 checks, one more bug (this round)

`scripts/test-ui-api.mjs` grew from 18 to 23 checks (stale-save conflict,
forced save, UTF-16 detection, binary flag). All green after fixing:

**UTF-16 text files opened as "binary".** The binary heuristic returns true on
the first NUL byte, and every UTF-16 file is full of them. The BOM check now
runs first (FF FE / FE FF / EF BB BF), so UTF-16 documents open as text with
the right encoding.

Full check list: bootstrap (version/cwd/config), config GET/POST, list + dir
flag, file content/encoding, raw bytes, Range 206, save (mtime/size/content),
stale baseMtime -> 409 + force override, UTF-16 detection, binary flag, rename
(relative target), duplicate, search by name, grep by content, watch
registration, SSE change from an external write, delete, new-file.

## Host API tests: 34 checks (this round)

Added the remaining edge/error coverage; all green:

- grep `regex=1` and `case=1` (2 hits vs 1 hit for the same query);
- hidden files filtered by default and revealed with `hidden=1`;
- a 13 MB text file is truncated at the 12 MB cap (`truncated: true`);
- deleting a watched file externally emits `removed` over SSE;
- error paths: missing file 404 with `{"error":...}`, missing directory 404,
  raw on a missing file 404, renaming onto an existing name 409;
- non-permanent delete (recycle bin) really removes the file.

One behaviour fix: `/api/list` on a missing directory returned 400 ("不是目录");
it now returns 404 like Electron's ENOENT mapping, and only answers 400 when the
path really is a file.

## One-command verification (this round)

`powershell -ExecutionPolicy Bypass -File scripts\run-tests.ps1` starts the host
from `webview2\dist\FileMeow` (falling back to `webview2\build`), waits for
`/api/bootstrap`, runs the three suites and prints a summary:

| suite | checks |
| --- | --- |
| `test-static-assets.mjs` | 15 (every script/link index.html loads, editor page, entry chunk, endpoints) |
| `test-ui-api.mjs` | 34 (files, save/conflict, search/grep, watch/SSE, errors) |
| `office-bridge/test-shim.mjs` | 21 (wordDesktop contract + handoff + saves) |

70 checks total; the runner exits non-zero on any failure and cleans up the
server process in a `finally` block.

The static suite is the one that would have caught the bridge-folder nesting bug
from two rounds ago: it verifies the *packaged* app, not the source tree.

## Module graph + cache policy checks (this round)

`test-static-assets.mjs` grew from 15 to 18 checks:

- **module graph**: starting from main.js/api.js/preview.js/sidebar.js/
  render/office.js/render/compact/word.js it follows every relative import
  (`from "../x.js"`, `import("./y.js")`) and requires each to answer 200 — a
  missing file after packaging would otherwise surface as an import failure that
  kills the whole UI. 28 modules resolved.
- **cache policy**: hashed office assets must answer
  `public, max-age=31536000, immutable`, while the editor page stays `no-cache`.

Suite totals: 18 static + 34 UI API + 21 office bridge = **73 checks**, all green
via `scripts\run-tests.ps1`.

## Final native integration (in-tab WebView2)

The production FileMeow 2.1.1 shell now lives in `native/` and embeds WebView2 per Office
tab instead of launching this folder's standalone window. The same C# `HttpServer`
from `src/Server.cs` runs in-process for its loopback endpoints and Word RPC bridge.

- **Word**: the tab navigates directly to `/office/renderer/word.html`, receives the
  injected `bridge/word-desktop-shim.js` and `public/js/render/compact/word.js`, and
  edits/saves through the existing RPC bridge. `OfficeWebDocumentView` polls
  `window.__fpDocHash()`, wraps `__fpSave` to notice in-page saves, and synchronises the
  native tab dot, save button and close confirmation with the real document signature.
- **Excel / PowerPoint — full editing now implemented**: the tab loads the original
  `/office/renderer/sheets.html` / `slides.html` and the compiled Electron preloads are
  executed against a browser-side `ipcRenderer` facade. A loopback-only Node sidecar
  (`native/office-host`) runs the genuine GenOffice main-process host bundles under a
  small Electron facade, so workbook sessions, XLSX journal saves, PPTX edit ops,
  media, undo/redo and saving work without launching Electron or Chromium. The native
  app owns dirty state, read-back, theme and lifecycle; details are in `native/README.md`.
  `/office-embed.html` remains as a read-only rich-preview fallback if `office-host` is
  not present in a partial development build.
- Switching a tab between WebView and the native parser is available for all supported
  Office labels; if WebView2 Runtime is missing, the native read-only view is automatic.
- The HTTP theme state is no longer hard-coded dark: `SetOfficeTheme()` drives both
  `app:get-theme` and the `app:theme-changed` SSE event used by the Word editor.

The native verification harness (`FileMeow.exe --office-test`) covers the real files
through a live WebView2 window (32 checks): an actual Univer cell edit saved back into
XLSX, editing slide text, adding a slide and embedded media in the slides editor, saving a 4-slide PPTX,
Word edit + save round-trip, in-page save button, tab switching, native fallback and
light theme. See `native/README.md` for build and test commands.
