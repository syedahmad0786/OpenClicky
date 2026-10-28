# Owned native execution receipt

## Actually executed
- Release smoke build: exit 0, zero warnings/errors.
- `--owned-browser-check`: exit 0; existing hidden native WebView isolation fixture.
- `--owned-browser-e2e-check`: exit 0, repeated successfully. Real hidden OwnedBrowserWindow automation host, OwnedBrowserAutomationBridge, ChromeBridgeSession ConfirmEach access snapshot, native WebView2 and intercepted in-memory HTTPS fixture.
- Verified denied mutation creates no native tab; allowed open, snapshot-discovered refs, fill with actual DOM focus readback, click with resulting DOM text; stale snapshot and cross-job tab/reference rejection; explicit close, session-end tab removal, profile cleanup.
- `--meeting-workspace-check`: exit 0 on normal async dispatch; fake audio only, actual SQLite/WAV processing, transcript/extract/export/source deletion, bridge rejection checks. No hardware capture or providers.
- `--meeting-construction-check`: exit 0 on its separate STA thread. Hidden constructor only, NOT meeting WebView navigation acceptance. No GetResult on a WinForms context.
- Focused Core tests (`OwnedBrowser|ChromeBridgeSession`): 73 passed, zero failed/skipped, exit 0.
- Final repeated native journey: exit 0. Smoke/fixture WebView process inventory: zero remaining.

## Fix and diagnostics
Native fill originally changed the value without focusing the field. OwnedPageScripts now focuses the actual ref target (preventScroll) before fill/click. The new native smoke journey is the executable regression test and checks activeElement after fill and DOM text after click.
Initial fixture cleanup failed because WebView shutdown retained profile lockfile handles. Harness now clears its CoreWebView references, collects abandoned wrappers and retries bounded cleanup during async shutdown. Final two runs passed profile removal. No broad process kills or user profile access.

## Scope and limitations
Only new check dispatch lines in Smoke/Program.cs, new OwnedBrowserEndToEndCheck.cs, and the minimal owned-page-script focus fix changed. Report and full final execution log accompany them. No App Program, Tray, settings, Meetings source, frontend, Vite or solution edits. No new review agents.
Trusted browser chrome frontend is deliberately not initialized by this fixture: this proves native content-host/transport/policy integration, not rendered toolbar acceptance. No frontend build was needed for this scope. Parent owns later safe GUI bootstrap. No Show, native input injection, screenshots, microphones, external CDP ports, accounts, public navigation, provider calls, or auto-confirm in production. Fixture intercepts all content web resource requests before navigation, serves only its exact HTTPS URL and returns 403 otherwise. This is not an OS-level packet-capture assertion about WebView runtime background traffic.

See `2026-10-28-native-owned-execution.log` for actual output and exit codes. Prior diagnostic failures above are not presented as successful acceptance runs.
