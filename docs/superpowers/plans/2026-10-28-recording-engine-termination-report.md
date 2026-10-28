# Recording termination/disposal fixes

Base: b0d6987. This report supersedes the cleanup/termination claims of the prior review report; its historical safety incident and other acceptance limitations remain unchanged.

## Confirmed defects and fixes
- DisposeAsync previously invoked its async body under _gate. With completed Completion, CancellationTokenRegistration.Dispose ran synchronously under that lock and waited for a cancellation callback waiting for the same lock. Disposal now queues a shared Task.Run body; registration disposal is in finally on that worker, never inline under the caller's gate. The deterministic regression holds the private gate, starts cancellation on a dedicated background thread, observes its blocked state, and calls DisposeAsync while Completion is already complete. Original code times out; fixed code returns and completes. Dedicated background threads keep the failing RED test from hanging its host.
- Failed kill/reap no longer reports successful cancellation and discards the live process wrapper. RecordingStatus.TerminationFailed plus RecordingResult.ProcessExited=false is the immutable failed-termination snapshot. No final media path is returned. The partial is retained while exit is unconfirmed, not deleted under a possibly running encoder.

## Updated public API and integration obligation
Existing request, recorder constructors, methods and five-argument result constructor remain. RecordingResult adds init properties ProcessExited and PendingTermination. RecordingStatus appends TerminationFailed.
PendingRecordingTermination exposes Id, static Active (snapshot of retained owners), Completion (verified-exit/cleanup outcome), and RetryAsync() returning TerminationAttempt(ProcessExited, Diagnostic). The static registry retains the sole wrapper even if the caller drops the session/result. Session DisposeAsync does not discard this owner. The owner watches the original exit task, deletes the partial and disposes exactly once after verified exit and completion of any outstanding kill, then removes itself from Active.
RetryAsync shares concurrent calls and makes one bounded attempt. Repeated requests reuse a still-running kill rather than stack blocked kill threads. A failed retry returns false plus explicit host/operator escalation text. No new recording is ever launched. Consumers MUST inspect Completion's result status/ProcessExited, not interpret successful awaiting of CancelAsync/DisposeAsync as proof of stopped capture. A later owner success does not rewrite the original recording result. The host must surface Active and failed attempts for intervention; no App integration was changed here.

## Exact evidence
Directory: tests/OpenClicky.Recording.Tests/evidence/termination.
- red.log / red.exit: actual behavioral RED, 2 failures, exit 1. Deadlock timeout and expected TerminationFailed versus actual Cancelled.
- green-fakes.log / green-fakes.exit: intermediate failed implementation run, 16 passed / 2 failed, exit 1. Preserved rather than overwritten. Cleanup text replacement had not applied; corrected from actual source.
- green-fakes-2.log / green-fakes-2.exit: 21 safe fake/argument-guard cases passed, exit 0.
- final.log / final.exit: all 23 cases passed, exit 0, including the original 18 cases and five new regression cases. Full detailed log includes both guarded synthetic lavfi testsrc/sine encode/probe/decode receipts. The independent complete-argument allowlist is unchanged. Both synthetic outputs were deleted by their fixtures.
- source-receipt.log: SHA256 hashes of tested library/test source and encoder process inventory after testing.
- Fake additions: deterministic completed-dispose/cancellation race; failed kill ownership; retry failure then success; late-exit cleanup; concurrent disposal and retry; hung kill boundedness and nonduplication; exactly-once wrapper disposal and active-owner removal. Existing fault test was corrected to assert retained wrapper and partial until exit rather than treating failed kill as cleanup success.

## Explicit limitations
Windows kill may fail or hang. This is in-process supervision, not an OS job object or independent watchdog: application crash/exit loses supervision. A permanently hung kill retains its wrapper and owner, even if the exit task later succeeds, to avoid disposing a wrapper still in use. A missing/faulted exit observer cannot establish exit and retains ownership with escalation required; no fallback process polling is claimed. Retry waits bound process operations, not synchronous filesystem or Dispose implementations. No guarantee of hard realtime deadlines, strict disk quotas, or guaranteed OS termination. Failed cleanup may require manual offline partial removal. No automatic recovery/publish/restart.

No hardware/device enumeration or capture in this work. No UI/App/root/solution changes, dependencies, deployment, full-solution build or native acceptance. OS denial/hung kill are fake-injected, not real fault integration checks. Historical hardware-launch incident in the original report is not erased. The generated plan file was not followed, changed or committed. Parent owns independent review/integration.

Worker stops after the scoped commit: no background command or queued write remains.

Additional repeat: final-trimmed.log/exit also records 23/23 pass, exit 0. Its attempted whitespace trim failed due to the shell virtual drive path; actual trailing-newline cleanup was applied afterward (whitespace only). Source receipt hashes are after that cleanup.
