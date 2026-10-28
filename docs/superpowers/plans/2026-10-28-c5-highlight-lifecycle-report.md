# C5 highlight lifecycle investigation and verification

## Scope and base
Worktree: D:\OpenClicky\.codex-build\aside-c5-highlight-lifecycle-20261028
Base: c769b53bb084b0109f023f7b5f64bea7d38d3060.
Owned changes: TalkOrchestrator.cs, CompanionWorkflowTests.cs and this report only. No UI, provider implementation, desktop input, real capture, provider calls or settings changes.

## Evidence inspected
Read the Circleback source report at D:\OpenClicky\.codex-build\aside-circleback-read-20261028\docs\superpowers\plans\2026-10-28-circleback-read-sources.md, then the exact circleback-review-final-full-core.log and circleback-review-full-core-rerun.log in the shared session tmp directory. Both show EarlyReturnTurnDropsHighlight failing at the original line 819: Assert.Null received a HighlightGesture; 2407 passed, 1 failed. Their individually passing recheck does not establish test flakiness.

## Actual root cause
RunTurnAsync calls TakeHighlightFor at entry. That method schedules the consuming delegate using Task.Run. Only the normal screen-compositing path awaited the resulting task. An excluded foreground window (1Password in the test) returns before that await. The finally block then publishes Idle and releases the turn gate while consumption can still be queued or running. HoldTalkAsync correctly observes Processing -> Idle, but the pending gesture has not necessarily been cleared. Scheduling changes in a full suite expose this real missing lifecycle join, rather than a false Assert.Null assumption. An outstanding consumer can also outlive the completed turn.

## Deterministic TDD regression
EarlyReturnTurnWaitsForHighlightConsumptionBeforeIdle parks the injected consuming delegate behind an explicit TaskCompletionSource gate. It waits for confirmation that the delegate started, then asserts the held turn has not completed, remains Processing, and still owns a non-null pending gesture. A finally block opens the gate and waits for Idle; the final assertion requires pending to be null. The ten-second waits are failure bounds, not sleeps or ordering delays. Existing EarlyReturnTurnDropsHighlight and its assertions are unchanged.

Before the fix, this exact regression failed at Assert.False(completed.IsCompleted), proving that Idle was announced while consumption was deliberately blocked (1 failed, exit 1).

## Minimal fix
Await the already-started highlight task in RunTurnAsync's finally block before publishing Idle, releasing the turn gate and disposing the turn. This preserves concurrent highlight preparation on normal turns and joins it on early returns. The consumption delegate's existing non-fatal exception handling is unchanged. There is no added delay or weaker assertion. A non-cooperative injected consumer can now delay natural turn completion; this follows the existing synchronous consumer contract and avoids detaching its cleanup. This change does not redesign explicit Cancel() UI-state semantics or concurrent-turn highlight ownership.

## Exact verification
All commands used tests/OpenClicky.Core.Tests/OpenClicky.Core.Tests.csproj and configuration Release.
- Red: dotnet test ... -c Release --filter FullyQualifiedName~EarlyReturnTurnWaitsForHighlightConsumptionBeforeIdle. Exit 1; 0 passed, 1 failed.
- Focused: dotnet test ... -c Release --filter FullyQualifiedName~CompanionWorkflowTests. Exit 0; 114 passed, 0 failed, 0 skipped. This substring also includes UnifiedCompanionWorkflowTests.
- Full Core: dotnet test ... -c Release --no-build. Exit 0; 2352 passed, 0 failed, 0 skipped, 19 seconds.
- Full Core rerun: same command. Exit 0; 2352 passed, 0 failed, 0 skipped, 17 seconds.
The 2352 count is this isolated base plus the new regression, not the Circleback branch's 2408-test inventory. No merged-parent, solution, native UI or provider-account acceptance is claimed.

Complete untruncated logs and separate actual process-exit files are preserved at:
C:\Users\ahmad\.aside\u\0\sessions\2026-10-26_Pm2QhgacjOhFyF8i\artifacts\c5-highlight-lifecycle
Names: c5-highlight-red, c5-highlight-focused, c5-highlight-full-core, c5-highlight-full-core-rerun, each with .log and .exit. Original copies also remain in the session tmp directory.

## Quiescence
The red test command exited 1. The focused/full/full-rerun command exited 0 after all three test processes finished. No C5 test process, background worker or browser tab remains running; no delegated worker was started. The test gate is released in finally. No further writes are planned after the owned-file commit and its status verification.
