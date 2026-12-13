# FileMeow on WebView2

A native Windows host for FileMeow: the UI runs in the system **WebView2 runtime**
instead of a bundled Chromium, and the local HTTP service that used to live in
Electron's main process is reimplemented in C#.

```
webview2/
  src/Server.cs        HTTP service (port of server/index.js) + the Office bridge
  src/Program.cs       WinForms window + WebView2 + close confirmation + logging
  src/ServerMain.cs    console entry, used to test the service headlessly
  bridge/*.js          injected shims (window.wordDesktop for the Word editor)
  build.ps1            compiles both with the Framework csc.exe (no SDK needed)
  package.ps1          assembles dist\FileMeow (UI + office assets + host)
  sdk/                 Microsoft.Web.WebView2 1.0.4370.26 (NuGet, extracted)
  OFFICE-BRIDGE.md     how the GenOffice host contract was ported, with evidence
  VERIFY.md            5-minute manual checklist for the parts a machine cannot check
```

## Build, package, run

```powershell
powershell -ExecutionPolicy Bypass -File webview2\build.ps1
powershell -ExecutionPolicy Bypass -File webview2\package.ps1
powershell -ExecutionPolicy Bypass -File scripts\archive-dist.ps1   # optional single zip
webview2\dist\FileMeow\启动FileMeow.cmd
```

`FileMeow.exe` is ~60 KB; the whole package is **774 files / 55.7 MB**, of which
`office/` (the GenOffice renderer + fonts) is 47.6 MB. The optional archiver
produces a **21.8 MB zip** (`webview2\dist\FileMeow-webview2-<version>.zip`) that
can be copied to another machine as-is. No Chromium is shipped — the system
WebView2 runtime provides it.

## What works

| Area | Status |
| --- | --- |
| File Meow UI (tree, tabs, editors, previews, search, grep, watch) | ✅ ported to C#, 34 API checks |
| Word editing (`.docx`) | ✅ through the bridge in `bridge/word-desktop-shim.js` |
| Excel / PowerPoint | ⚠️ read-only previews — see below |
| Single instance + "open with" | ✅ mutex + port file + `/api/internal-open` |
| Close confirmation with unsaved edits | ✅ window close and per-tab close |
| Theme switching into the editor | ✅ `/api/office/theme` → SSE `app:theme-changed` |
| In-app bridge self-test | ✅ `/api/office/selftest` (also a button in the fallback card) |

### Why Excel/PPT stay read-only

The three GenOffice apps split the document model differently:

| app | who owns the document | what the renderer needs from the host |
| --- | --- | --- |
| docs (Word) | **the renderer** | file bytes in, bytes out |
| slides (PPT) | the Electron **main process** (`openAndBuild`, `writeDeckFile`) | a built deck program |
| sheets (Excel) | the Electron **main process** + sidecar (`saveWorkbook`, journaled edits) | session ids + edit journals |

Only Word's contract is a byte channel, which is what a WebView2 host can provide.
Reimplementing the other two means writing a PPTX program builder and an XLSX
session engine into the host — out of scope for a bridge. See
[OFFICE-BRIDGE.md](OFFICE-BRIDGE.md) for the code references.

## Verification

```powershell
powershell -ExecutionPolicy Bypass -File scripts\run-tests.ps1
```

Starts the packaged host and runs five suites: two offline audits plus **73 runtime checks**:

| suite | checks |
| --- | --- |
| `scripts/audit-dom-ids.mjs` | every id the UI JS looks up exists in the HTML, is created at runtime, or is explicitly allowlisted |
| `scripts/office-bridge/audit-channels.mjs` | every channel the C# dispatcher handles exists in the real GenOffice preload (skipped when `node_modules` is absent) |
| `scripts/test-static-assets.mjs` | 18 (index assets, module graph, MIME, cache policy, editor page) |
| `scripts/test-ui-api.mjs` | 34 (list/read/save/conflict/search/grep/watch/SSE/delete/errors) |
| `scripts/office-bridge/test-shim.mjs` | 21 (wordDesktop contract, handoff, saves) |

Plus `scripts/office-bridge/audit-channels.mjs`, which diffs every channel the
dispatcher handles against the real preload.

## Logs

`%LOCALAPPDATA%\FileMeowWebView2\host.log` — startup URL, injected shims,
navigation result, frame creation, page errors (from the top document and the
editor iframe), renderer process failures.

## Testing the Office bridge without building the host

The bridge is plain web tech (`fetch` + SSE), so any Chromium can exercise it:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\serve.ps1 -Open
```

Prints the UI URL and `/devtest?file=<docx>` — a page that loads the Word editor
in a frame with the same `word-desktop-shim.js` the WebView2 host injects and
reports whether it mounted. If the editor mounts there but not in FileMeow.exe,
the problem is injection/CSP/window related, not the bridge.

## Known limits

- Window uses the native frame (not FileMeow's frameless titlebar); tab
  tear-off, native menus, update check and print bridges are not ported.
- Office printing is hidden in this build; AI/Zotero/knowledge-base channels are
  stubbed.
- The UI has not been verified in a real WebView2 window from this environment
  (GUI processes are killed here); see [VERIFY.md](VERIFY.md).
