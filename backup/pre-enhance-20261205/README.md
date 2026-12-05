# Pre-enhancement backup (2026-12-05)

Rollback point for the 2026-12-05 bug-fix / enhancement round.

## What is here

`office/preload/*.cjs` and `office/renderer/*.html` are the small FileMeow
override files that live inside the otherwise third-party Office runtime
(`office/`, ignored by git). They are copied here because `office/` is not
tracked, so a plain `git checkout .` cannot restore them.

Everything else that this round touches (`public/`, `electron/`, `server/`,
`scripts/`) is tracked by git and is covered by:

- tag `pre-enhance-20261205` (the commit that introduced this folder)

## How to roll back

```powershell
# source files
git checkout pre-enhance-20261205 -- public electron server scripts
# (or discard everything tracked: git checkout -- .)

# Office runtime overrides
Copy-Item backup\pre-enhance-20261205\office\preload\*.cjs office\preload\ -Force
Copy-Item backup\pre-enhance-20261205\office\renderer\*.html office\renderer\ -Force
```

After a rollback, rebuild/install the app (`npm run dist` / `npm run installer`)
or run `npm run desktop` from source.
