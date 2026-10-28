# Bounded native follow-up fix

## Scope and direction

Ahmad approved source edits/builds only in the isolated worktree and staged MVP output on 28 October 2026. The original checkout, credentials, real capture and provider/account calls are excluded. This is a mechanical correction to the already-approved 120 CSS-pixel browser-header contract, not a redesign. Task-scoped technical direction was supplied by GPT-6 Astra. Existing themes, typography, frontend CSS, bridge authorization and untrusted-content zoom behavior are unchanged.

## Reproduced issue and correction

The hidden real-WebView regression reproduced the original issue at effective DPI 144: native chrome was 120 device pixels, but required 180. The fix computes `ceil(120 * DeviceDpi / 96)` as an absolute target, applies it after initial handle creation and after DPI scaling, and coalesces deferred callbacks. Handle recreation/disposal is guarded. The content row remains percentage-based.

Trusted chrome starts at zoom 1, with user zoom and pinch zoom disabled. User/navigation zoom notifications are normalized on its UI thread. Direct host assignments must remain at 1: the SDK explicitly does not emit ZoomFactorChanged for a host property assignment. The original extra native-test expectation that setting 1.25 would trigger that event was invalid and is retained in prior failed logs. The corrected fixture observed host value 1.25 with zero user events, then explicitly restored 1. It does not claim the host API is untrusted or that a user gesture was physically tested.

API source: https://learn.microsoft.com/en-us/microsoft-edge/webview2/reference/win32/icorewebview2controller?view=webview2-1.0.4191.47#add_zoomfactorchanged

## Lifetime observability and bounded test

The explicit isolated CLI now writes a best-effort private lifecycle receipt containing only run ID, PID, timestamps, phase and shutdown-confirmed state. It does not record user content or credentials. Only completed canonical shutdown can set the confirmation flag. Unexpected message-loop return is reported as unconfirmed rather than accepted. Existing fail-closed capture shutdown remains in use. Runtime disposal follows the normal host's asynchronous worker pattern, leaving the UI responsive.

A separate explicit visible smoke flag uses the production isolated context, a fresh GUID-owned profile, and a source enumerator that throws before device enumeration. It is designed to check startup, minimize, close/hide, canonical idle shutdown and cleanup. It must only run after fresh safe-idle checks. Its presence or successful compilation is not evidence that it ran.

## Executed evidence

- Release solution build: exit 0, zero warnings/errors.
- Core: 2,596 passed, including 9 new DPI-metric cases.
- Input: 52 passed. Recording: 24 passed with allowlisted synthetic encoder. Meeting audio: 22 passed.
- Frontend: 387 passed across 35 files; production build exit 0, with existing chunk-size/deprecation warnings.
- Total formal tests: 3,081, zero failures/skips in those suites.
- Hidden trusted-chrome native check: exit 0, actual DPI 144 / native height 180; status fits viewport; CSS/native heights and content boundary agree; trusted zoom settings checked; owned profile cleaned.
- Owned-browser intercepted native journey: exit 0, with focus/fill/click readback, stale/cross-job rejection, teardown and profile cleanup.
- Canonical meeting workspace synthetic fixture: exit 0; no UI/device/account calls.

Full receipts are under `D:\OpenClicky\.artifacts\unified-20261028`, especially `mvp-fixed-*-result.json` and corresponding full logs. The pre-fix native RED and invalid zoom-expectation failures remain preserved separately.

## Pending or limited

- Final visible native toolbar proof PASSED after fresh safe-idle checks. Exact product code revision `103138428a66f69a26fb2de494d0a749eb7d16ec`, staged App DLL SHA256 `D6FA3CA7693687FF842CF6AA3B62CAD501317C1F07D903AEC3BE6C1FD331E192`. The already-running matching `--unified-mvp` process (PID16972) was identified read-only; no second instance was launched and its lifetime was not adopted/terminated. Its tray reported Capture: idle. Only OpenClicky browser was reopened. The live input guard recorded zero physical mouse/key events and exactly two expected own context-key events. The saved PNG was actually opened and inspected: title and all three toolbar rows visible; effective DPI144, native chrome180px, footer bottom707 within viewport bottom719. Receipt: `mvp-fixed-visible-toolbar-result.json`; image is in the parent session temporary directory, not the deliverable artifact folder. No recording controls, source refresh or normal-host settings were touched. The existing process was left running. All readiness monitors were deleted.
- Explicit visible canonical lifetime smoke PASSED, exit0: production application context opened both windows, minimize and close/hide retained the tray loop, zero recording-source enumeration calls, canonical idle shutdown confirmed, message loop exited, owned GUID profile cleaned. Receipt: `mvp-fixed-lifetime-result.json`. This is a bounded synthetic idle-context test, not a long-duration stability or real-capture shutdown acceptance.
- The optional hidden-WebView image capture timed out and was reverted from the test harness before the final frozen-source rebuild. Its failure logs remain preserved; no hidden-image success is claimed. Later real visible cropped-toolbar proof is separate evidence. All four backend formal suites were rerun from committed source (2,694 total), bringing the unchanged-frontend aggregate to3,081, and all three native hidden checks plus staged composition and exact staged synthetic speech passed again. No product code changed during final UI/documentation reconciliation.
- Independent file-based review did not complete: that child could not access source and refused a retry. It returned no correctness conclusion. This must not be represented as a review pass.
- Physical cross-monitor DPI transitions and actual zoom gestures were not exercised; arithmetic/event wiring and current-DPI native geometry are distinct evidence.
- Real devices, provider/accounts, production browser profiles, safe insertion in other editors, and full 99-feature acceptance remain outside this run. E-S5 is provider-limited; E-S8 remains deferred.
- The earlier recording-launch incident remains disclosed in `2026-10-28-recording-test-incident.md`; subsequent no-device tests do not erase it.
