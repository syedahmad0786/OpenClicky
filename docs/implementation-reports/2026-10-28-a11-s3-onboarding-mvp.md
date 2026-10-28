# A11-S3 onboarding MVP handoff

Base: f1f663e. Scope: existing App/Onboarding, Core/Onboarding and corresponding tests only. Direction: task-authorized GPT6Astra specification at docs/superpowers/specs/2026-10-28-unified-ui-direction.md; existing native AppTheme reused. No Claude calls, new imagery or shared frontend changes.

## Inspected and reused

Ledger A11 already implements the 12-step shell tour: Back, Continue, Skip, explicit demo buttons and Settings > General > Start tour. A11-S3 previously defers clickable progress and cross-launch resume. Canonical OnboardingFlow and OnboardingView remain authoritative. No second onboarding engine, consent model or settings store was created.

## Implemented IDs

- A11-S3 saved-position resume: versioned tour-progress.json under the existing per-user OpenClicky application-data folder. First-run resumes after app restart while FirstRunCompleted is false. Skip keeps the position but retains existing suppression of automatic first-run launch. Explicit Resume remains available through the new navigation panel. Finish clears the checkpoint. Invalid/corrupt/version-mismatched checkpoints are ignored. Save failures surface a toast.
- A11-S3 direct step navigation: native named step buttons drive the SAME flow and PushTour shell state. Navigation is blocked during a running demo. Moving/resuming never marks a step done. No stored busy/demo/consent state is restored.
- A11 existing Back/Next/Skip/restart retained, plus native Resume/Restart navigation view. Restart changes tour position, not configured credentials/privacy/provider/access settings. Existing EndTour still sets only the first-run completion flag via existing SettingsStore logic.
- Capability explanation: owned browser is separate from the Chrome extension; local meetings/library opening is not recording; source/participant/provider approvals remain explicit; no encryption claim. Callback links are disabled with an explanation when not integrated.

## Exact parent integration required

In the parent-owned TrayApplicationContext tray/Settings command on the UI thread, call:

```csharp
ShowTourNavigation(
    openOwnedBrowser: () => /* existing owned-browser window open only */,
    openLocalMeetings: () => /* existing meetings library open only */);
```

This private method lives in App/Onboarding/TrayApplicationContext.Onboarding.cs and is available to other TrayApplicationContext partials. It constructs/shows one native navigator and activates an existing instance. Do not pass recording start, provider login, or consent acceptance callbacks. Null callbacks deliberately keep those links unavailable. Parent chooses exact existing launch method names; this worker did not guess or modify other groups' launchers.

The parent must add a discoverable launch item; until then the native panel and explicit Resume/direct-step controls are not reachable from the current shared frontend. Existing Settings Start tour still restarts from Welcome; shell progress dots remain display-only. Cross-launch automatic first-run resume is already wired in MaybeStartOnboarding without a new shell action/contract.

Parent app-shutdown integration should close/dispose `_tourNavigation` with the other owned windows. Closing only the navigation window does not end the shell tour or discard its saved position. Integrated testing must check parent callbacks only open the intended workspaces and cannot start capture or grant consent.

## Verification

- Tests authored first: focused red run failed compilation on missing Resume/GoTo/OnboardingProgressStore APIs.
- Implemented then focused onboarding test run: 36 passed, 0 failed, exit 0.
- Exactly one `dotnet build OpenClicky.sln -c Release`: succeeded, 0 warnings, 0 errors, exit 0.
- Release focused onboarding tests with --no-build: 36 passed, 0 failed, exit 0.
- New synthetic tests cover inactive resume, busy/invalid navigation rejection, restart, no restored done/busy, checkpoint roundtrip/corrupt/version/enum validation, and byte-for-byte isolation of fixture settings/credentials with privacy/recording/provider consent false.
- Tests use temporary fixture files only. No production settings/credentials read or written during testing. No actual microphone, speaker, capture, desktop input, UI Show execution, browser/account calls or native acceptance performed.
- Native layout/keyboard/callback acceptance and integrated parent launch are not established by Core tests or the solution build. No claim of end-user readiness beyond this scoped implementation.

## Boundaries retained

No sign-in/paywall/referrals/third-party branding; no shared Tray/Settings/frontend/project edits; no ledger edit by this worker. A11-S1/A11-S2 excluded. Existing explicit mic/draw/drive demo implementations were not executed or expanded. Existing consent prompts are not acknowledged by navigation. Settings/credentials remain owned by existing services.

Logs retained in this machine's temporary directory: onboarding-red.log, onboarding-green.log, onboarding-build.log, onboarding-release-tests.log. No running worker/process remains after commit.
