# Contributing to FileMeow

FileMeow is now a native C# WinForms desktop app (`.NET Framework 4.8`) with
Scintilla, PDFium and on-demand WebView2 hosts. The old Electron shell and the
standalone WebView2 experiment have been removed.

## Development setup

```powershell
git clone https://github.com/liutianzan25-byte/FileMeow.git
cd FileMeow
npm install
powershell -ExecutionPolicy Bypass -File native\build.ps1
dist\FileMeow\FileMeow.exe
```

`npm install` only prepares renderer assets and the bundled Office editing
dependencies. The desktop executable itself needs no Node SDK or NuGet restore.
GenOffice runtime files are intentionally not committed; download
`FileMeow-office-runtime.zip` from Releases and extract it at the repository
root when preparing a full Office build. See [native/README.md](native/README.md)
for build inputs, architecture and test commands.

## Before opening a pull request

- Keep native UI work in `native/`; shared renderer assets live in `public/` and
  the prebuilt GenOffice runtime lives in `office/`.
- Run the self-test, UI, alignment and Office suites documented in
  [native/README.md](native/README.md). Use an isolated `FILEMEOW_HOME`.
- Include a screenshot for visible UI changes.
- Keep commits focused and describe the user-facing effect.

## License

By contributing you agree that your contribution is licensed under the
Apache License 2.0, the same license as the project.
