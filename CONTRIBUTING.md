# Contributing to FileMeow

Thanks for taking a look! FileMeow is a small, dependency-light Electron app with
a vanilla-JS frontend. Contributions are welcome.

## Development setup

```powershell
git clone https://github.com/liutianzan25-byte/FileMeow.git
cd FileMeow
npm install
npm run desktop
```

For Word / Excel / PowerPoint editing, download `FileMeow-office-runtime.zip`
from the latest Release and extract it at the repository root. The Office
runtime is a prebuilt third-party Apache-2.0 component and is intentionally not
committed to the repository.

## Before opening a pull request

- Keep the frontend framework-free: `public/` is loaded directly as ES modules.
- Run the UI test harness if your change touches the shell, renderers or tabs:

  ```powershell
  $env:PEEK_STEPS = "scripts/ui-steps-full.json"
  $env:PEEK_PORT = "4821"
  .\node_modules\electron\dist\electron.exe scripts\ui-test.cjs
  ```

- Include a screenshot for visible UI changes.
- Keep commits focused and describe the user-facing effect.

## License

By contributing you agree that your contribution is licensed under the
Apache License 2.0, the same license as the project.
