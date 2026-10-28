# Group E MVP implementation, 2026-10-28

Base: 97e4f9d61bdf4e3bbe946017dfa6914c8ddb0771. Owned Work source and focused tests only. No shared frontend, global TrayApplicationContext, TalkOrchestrator, CompanionPrompts, provider or solution edits.

## E-S9: implemented backend and existing confirmation-path integration; tool ingress/native acceptance pending

- `RoutineChanges.Preview`: pure bounded validation of action, GUID-N ID and timing. Update retains paused state; resume clears the failure pause and computes a strictly future occurrence. Local time zone is explicitly shown on confirmation; no per-routine zone schema is invented.
- `WorkStore.ApplyRoutineChange(expected, change, now, zone, timing)`: one atomic SQLite conditional update/delete compares every persisted field of the confirmation snapshot. Changes from another WorkStore instance, scheduler updates and deletion invalidate stale confirmations. No migrations or user DB rewrites. Delete retains job/files. Existing scheduler/SaveRoutine remain intact.
- `TrayApplicationContext.RoutineChanges.cs`: bounded, expiring pending proposals; one per routine; existing visible Notch confirmation card and existing RoutineRequests ID/action routing. Cancel/close removes proposal. Confirm is single-use; expiry/time-zone change rejects. No StartJob, runtime, account, desktop or paid call.
- Owned existing Work partial routes existing `RoutineConfirmAction` and `DiscardRoutineRequest` into mutation proposals. Existing confirmation mechanism is reused, not replaced; no blanket approval flag.

### Exact parent call points (not wired here because global tool/Talk ownership excluded)

In the existing tool/voice dispatcher, marshal to UI thread:

- Status: `RoutineStatus(string? id = null)` returns current Routine records. Null lists all. A specified GUID-N must exist. Existing job lookups provide display title. This is read-only and needs no confirmation.
- Mutation: `OfferRoutineChange(string id, RoutineChange change, RoutineTiming? timing = null)` only displays a visible proposal. `change` is Update/Pause/Resume/Delete. Update requires `new RoutineTiming(cadence, minuteOfDay, weekdayMask, intervalMinutes)`; other actions reject timing. Catch validation/not-found errors in the parent tool response. Return **awaiting user confirmation**, never “changed”.
- Do not expose `ApplyRoutineChange` or `ConfirmRoutineChange` directly as model tools. Only the existing native card action may commit.
- Do not add StartJob/run_now to resume. Do not change admission, desktop lease or access snapshot. Existing creation and run-now paths remain separate.
- `RoutineConfirmAction` and `DiscardRoutineRequest` are already wired in this patch; no additional card dispatcher edit is needed.
- Native acceptance pending: tool ingress to visible proposal, confirm/cancel/close/replay, expired/stale card, settings refresh, timer behavior. No real jobs were run.

## E-S5: blocked by unsupported existing provider surface

Inspected OpenWorkServerService.RunAsync: it unconditionally calls `_client.CreateSessionAsync`; active session IDs are private and cleared when the run exits. There is no supported finished-session resume argument. JobRun attaches the current server for live steering only. Existing follow-up starts a new run with prior result/note/WORK context. No false session-resume implementation and no provider edits made. Parent/provider owner must first expose an explicit supported resume API and test lifecycle/authorization/access-snapshot handling before Work can use it.

## E-S8: deferred, UI outside ownership

HowToStore already supports `All`, `Add`, `Save`, bounded cleaning and corruption preservation, but no user edit API or existing list/edit UI. Shared frontend was excluded. No fake UI completion or unsafe direct JSON editor added. Existing learned-note behavior unchanged.

## Verification and limitations

Temporary SQLite databases only, deleted after each test. No real user DB, jobs, accounts, browser/input, provider invocation or paid calls. No new runtime coordinator; no fake runtime needed for these strictly local store operations. Core tests do not prove native approval origin or frontend integration.

Logs (actual dotnet exit code appended as EXIT, wrapper process may return 0):
- `01-red.log`: exit 1, expected missing API/type compilation failures before implementation.
- `02-focused.log`: exit 0, 43 passed, initial mutation and existing routine scheduler/request tests.
- `03-app-build.log`: exit 0, Release App build, zero warnings/errors.
- `04-final-focused.log`: final focused tests after adding proposal/no-write and DST fall-back coverage.
- `05-final-build.log`: final Release App build after close-card handling fix.

No full suite, native execution or deployment performed. All spawned commands must have exited before final handoff; no background worker writes remain after commit.

Final verified results: 04-final-focused.log EXIT=0, 45 passed / 0 failed / 0 skipped. 05-final-build.log EXIT=0, zero warnings and errors. All command sessions exited; quiescent at handoff.
