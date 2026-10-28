# G4 trusted browser chrome frontend

Base: `97e4f9d`. Task-scoped GPT6Astra direction from the accepted unified UI direction, not an Opus run. Read common bridge and G contracts first, then direction, UI/UX Pro Max and premium direction skills. Applied relevant keyboard-focus search guidance and existing desktop theme, not mobile target rules.

## Delivered
- Separate `apps/companion-workspace/browser.html` and `src/browser/main.tsx`; parent still owns Vite entry registration and native launch/integration.
- Exact browser state/command TypeScript contracts with runtime inbound validation, 16-workspace/32-visible-tab shape bounds, exact version/nonce/requestId command envelopes and 64KiB outbound bound.
- Local bootstrap shape `{version:1,kind:'browser'|'meetings',nonce:string}`; no conflicting global Window augmentation. Missing/wrong-kind/wrong-version/empty-nonce host fails closed. No browser window-message fallback, nonce logging, persistence or credentials.
- `ready` is the only mount command and is sent once per transport; native owns all metadata and state changes. Listener cleanup is tested.
- 120px chrome: 44px workspace/tabs, 44px navigation/address, 32px status. Horizontally overflowable tabs. Content remainder is clearly labeled native occupied space, never iframe/web content.
- Workspace creation is explicit, inline, bounded and restores focus; workspace selection, tab selection/close/new, back/forward/reload/stop and address navigation. Ctrl+L/T/W/Tab, Shift+Ctrl+Tab and Alt+Left/Right handlers apply only when chrome receives those keys. Native page-to-chrome routing remains parent/backend integration responsibility.
- Native status, errors and loading only; no connectivity claims. Downloads, permission and agent controls are disabled with explanations because v1 defines no UI commands for them, even if a future host advertises capability. External protocols are described as denied; Chrome extension is separate.
- Source titles/URLs/errors rendered as React text. Separate URL field. Shared theme and IconButton reused; semantic status/alert instead of global singleton LiveRegion to avoid cross-root coupling. No settings/profile/theme store duplication.
- Shared system/light/dark/custom-accent token support and reduced-motion rules. No external font/image/network dependency. No optional query preview mode; explicit fixture props + fake transport only.

## Evidence and exact exits
Commands executed inside `apps/companion-workspace`, except initial contract reads. Full unabridged logs are in `g-browser-logs/` beside this report.

1. `npm ci --ignore-scripts`: exit **1**, `npm-ci.log`. Repository has pnpm-lock.yaml, no npm package lock. No package or lock changes made.
2. `pnpm install --frozen-lockfile --ignore-scripts`: exit **0**, `install.log`. Fresh worktree-local dependencies, no global install/auth.
3. `pnpm exec vitest run src/browser/BrowserApp.test.tsx`: RED exit **1**, `red.log`, missing BrowserApp before implementation. Contract/bridge scaffolding existed; this is a missing-component RED, not an assertion-level behavioral RED.
4. Same focused command: GREEN exit **0**, `green.log`, 10 tests. Expanded interaction suite subsequently passed 13 tests.
5. `pnpm exec tsc -b`: exit **0**, `tsc.log`.
6. `pnpm test`: exit **3**, `full-tests.log`, nested pnpm command failed with Windows path error before tests.
7. Equivalent direct `pnpm exec tsx server/build.ts`: exit **0**, `server-build.log`.
8. `pnpm exec vitest run`: exit **0**, `full-tests-direct.log`, 31 files / 366 tests passed.
9. Added static layout tests: `pnpm exec vitest run src/browser`: exit **1**, `layout-red.log` (13 interaction tests passed; test-only source URL loading failed). Replaced node file reads with Vite raw imports.
10. Final full suite and tsc results recorded below after process completion.

## Review and boundaries
Self-reviewed trust boundaries, exact mount effects, source-as-text, state-derived loading/history, narrow ownership, theme reuse and explicit fixture-only tests. Independent reviewer and native/browser visual acceptance remain parent gates; no independent review is claimed here.
No native Show, capture, accounts, SendInput, browser launch, provider calls or deployment. No screenshot: no native/visual launch was performed. CSS/static tests are not pixel/contrast acceptance. Native select-popup placement and host-routed keyboard behavior need integration verification at 720x500 and 1200x800; no custom React overlay crosses into content.
No Vite/App.tsx/shared-theme/package/lock/native edits. TypeScript build-generated tracked tsbuildinfo is restored before commit. Parent must add the browser entry and test trusted-origin confinement/native inset, bootstrap injection, error delivery, theme injection and real content separation. Backend capabilities and canonical admission remain authoritative.

### Final regression rerun notes
- `pnpm exec vitest run` after adding raw-import layout checks: exit **1**, `full-final.log`, 367 passed / 2 failed. Vitest stubs CSS imports to empty strings, including the raw import in this setup; no app behavior failed. Changed only the CSS source test to deterministic cwd-relative `readFileSync`, matching repository test style. Preserved the failure log.
- TypeScript for that revision: exit **0**, `tsc-final-verified.log`.
- Logs are test evidence, not browser/native visual proof. No live controls were exercised.
- Accepted final `pnpm exec vitest run`: exit **0**, `full-accepted.log`, **32 files / 369 tests passed**, including **16 browser tests**.
- Accepted final `pnpm exec tsc -b`: exit **0**, `tsc-accepted.log`.
- `git diff --check`: exit **0**. Generated tsbuildinfo restored. All test/build processes have exited; worker is quiescent after commit.
- Staged diff check reported trailing blank lines in source files and raw logs. Removed trailing blank lines from source; raw log bytes are intentionally preserved. Earlier unstaged `git diff --check` did not inspect untracked additions. This whitespace warning is not a test failure.
