# Meeting records review-fix verification

Implemented nonvisual revision-safe meeting foundation. Parent integration/release remains separate.

## API handoff
See 2026-10-28-meeting-records.md for exact signatures, constructor additions, constants and migration behavior. Critical caller change: retain returned snapshot from Create/Save/Update; pass its Revision to DeleteSource. Save is no longer an unrestricted upsert. IDs deleted/purged cannot be reused. Imported completed data uses MeetingOrigin.Imported without recording consent.

## Real test evidence
Ignored `.codex-build/meeting-evidence/` in this worktree retains complete process output and separately captured actual exits:
- review-red.log/.exit: 4 failures, 13 passes, exit 1. Behavioral failures demonstrate delete/purge resurrection, absent aggregate limits and malformed quote entities before implementation.
- review-unicode-red.log/.exit: 1 failure, 22 passes, exit 1. Unicode surrogate-pair regression exposed per-char HTML encoding corruption.
- review-green.log/.exit: 23 passes, zero failures/skips, exit 0. Command: dotnet test tests/OpenClicky.Core.Tests -c Release --filter FullyQualifiedName~Meetings.
- review-full-core.log/.exit: 2371 passed, 1 failed, exit 1. Unrelated CompanionWorkflowTests.EarlyReturnTurnDropsHighlight intermittent fixture failure; not changed or suppressed.
- review-full-core-rerun.log/.exit: 2372 passed, zero failures/skips, exit 0. Command for both full runs: dotnet test tests/OpenClicky.Core.Tests -c Release.
- No compiler warnings/errors in final focused/full logs. Full solution build was not run: scope was focused/full Core, no UI/integration changes.

New fixtures exercise two concurrently racing SQLite writers with one winner, immutable input revisions, stale source deletion and stale update rejection, durable delete/purge tombstones after reopening, persisted consent/lifecycle enforcement, imported completed records, aggregate/serialized budgets with unchanged prior persisted data, bounded search materialization and Unicode/quoted/control-link export fidelity. Existing real SQLite update-abort trigger test now supplies the actual persisted revision. All data is disposable synthetic local fixtures.

## Limitations / review notes
TDD red covered four original behavioral defects plus the Unicode follow-up; concurrency/lifecycle/serialized/search cases were added after implementation as regression verification, not claimed red-first. Application-owned transactions serialize SQLite writers and optimistic revisions reject stale snapshots. Conflicts throw InvalidOperationException; no custom conflict DTO. Source deletion increments revision even when source ID is absent. Search budget returns a prefix without a continuation token, and bounds managed materialization rather than SQL scan CPU. Limits do not cap total database or permanent tombstone growth. Expired data remains searchable until explicit purge. Historical oversized or invalid lifecycle snapshots fail closed on read; parent must decide any explicit repair/import path. No capture execution, provider calls, UI, account access, encryption or secure physical erasure is established. Markdown is escaped presentation, not byte-verbatim text: JSON is the fidelity export; CR is removed and LF becomes br.

All commands are finished; no background workers or pending writes. Only owned source/tests/plan/report committed. Pre-existing untracked review-fixes instruction file deliberately not staged.
