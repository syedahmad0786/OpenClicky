# Group P proactive MVP handoff

Base: 97e4f9d61bdf4e3bbe946017dfa6914c8ddb0771. Read actual P source and P-S2/P-S9 ledger before edits. Existing ledger said skip; onboarding actually exists, so host integration uses its actual Active state.

## Implemented
- ProactiveSettings.SuggestionCadence: integer 1 default, 3 or 5. Invalid values conservatively behave as 1. No feature enabled or setting migrated.
- Existing SuggestionSchedule/ProactiveCoordinator admission only, no new timer, scheduler or poller. Local slots: daily 09:00; three 09/13/17; five 09/11/13/15/17. Existing 09:00-inclusive to 20:00-exclusive admission window retained.
- Latest eligible slot only on late wake; completed-minute high-water persisted with Day prevents duplicate completed slots across restart, offset changes or backwards wall-clock movement. Legacy Day with no minute consumes the day; no-provider continues skipping the entire day at every cadence. Existing backoff retained. Completion uses the start slot/cadence rather than incorrectly consuming the later completion slot.
- Explicit optional ProactiveInputs.OnboardingActive/SignInActive flags default false, public coordinator SuppressionReason returns Onboarding / Signing in / existing quiet reason. Suppression precedes pruning/saves/calendar/provider reads and removes displayed cards without consuming a slot.
- Existing host timer uses injectable TimeProvider field; host reads _onboarding.Active, _accountBusy and _connectorSigningIn. Suppressed host skips local work/connector refresh and foreground title inspection. Existing QuietDetector untouched; undocumented/unsupported DND remains unknown.
- No UI/theme work or Claude usage; no notifications, actual provider calls, routines, user database writes or app execution. Tests use in-memory sources and temporary fixtures.

## Parent-owned global/panel callpoints REQUIRED
These files were intentionally not changed under ownership restrictions. The cadence API works, but the existing settings panel cannot select it until these changes land:
1. Core/Settings/SettingsPatch.cs: add case proactive.suggestionCadence, accept JSON integer exactly 1, 3, 5, reject otherwise; set Proactive(s).SuggestionCadence. Current proactive.calendarConnector case is around line 184.
2. Core/Shell/ShellContract.cs: SettingsProactive record around line 153: add an init property `public int SuggestionCadence { get; init; } = 1;` (avoids breaking old positional constructors).
3. Core/Settings/ShellSettingsBuilder.cs: BOTH SettingsProactive construction sites around lines 110 and 216 need initializer copying normalized 1/3/5 cadence. These are separate full/redacted views.
4. apps/companion-workspace/src/shell/contract.ts proactive strict object around line 218: add suggestionCadence schema (1/3/5, compatible default 1 for older fixtures).
5. apps/companion-workspace/src/shell/settings/ProactivePage.tsx: existing themed select, value p.suggestionCadence, numeric patch('proactive.suggestionCadence', Number(e.target.value)); options Once / Three times / Five times daily. Replace fixed Once a day disclosure with selected cadence and list local slots; existing suggestions enable toggle remains separate and off by default. Parent-approved UI override governs this shared UI work.
6. Classic SettingsForm sign-in uses private _signInBusy, not accessible from this owned partial. Shell account OAuth and connector OAuth ARE covered. If classic settings can coexist with active notch, parent needs a read-only sign-in state/event bridge; do not infer sign-in from absent credentials. _accountBusy conservatively also suppresses shell account refresh/sign-out.
7. Ledger P-S2/P-S9 status updates belong to parent; do not call native/panel accepted before global wiring and native verification.

## Validation and exact receipts
Logs directory: D:\OpenClicky\.codex-build\aside-p-proactive-mvp-20261028-logs
- Tests were written first. Initial `dotnet test tests/OpenClicky.Core.Tests/OpenClicky.Core.Tests.csproj --filter FullyQualifiedName~ProactiveCadenceTests --no-restore` returned 0 with an empty red.log (fresh worktree/no restored test target); NOT valid red-test proof. No claim of verified failing TDD baseline.
- `dotnet test tests/OpenClicky.Core.Tests/OpenClicky.Core.Tests.csproj --filter 'FullyQualifiedName~Proactive|FullyQualifiedName~SuggestionSchedule' --logger 'console;verbosity=normal'`: exit 0, 47/47 passed. focused.log.
- Same focused test command with --no-restore after boundary regressions: exit 0, 51/51 passed, 1.4720s. focused-final.log.
- `dotnet build OpenClicky.sln -c Release`: exit 0, 0 warnings, 0 errors, 15.37s. build-release.log. One solution build only; no full suite/review-agent cycle.
- Deterministic tests cover all cadences, invalid cadence fallback, restart serialization, late wake, rewind, legacy state, 09/20 boundaries, explicit America/New_York spring/fall DST via injected TimeProvider, quiet-hour deferral, no-provider day skip, completion crossing a slot, onboarding/sign-in suppression before reads.

## Boundaries
No claim of exactly-once external calls across a process crash while a provider request is in flight: existing coordinator only persists completed state. No new external admission lease was added. Existing in-flight tasks are not forcibly canceled by transient onboarding/quiet suppression; no new tasks start while suppressed. Calendar still refreshes during ordinary quiet as before (but not onboarding/sign-in). Native acceptance and user-selected cadence via panel are parent integration work.

Worker is quiescent after this report/commit; no remaining background command or shared-file writer.
