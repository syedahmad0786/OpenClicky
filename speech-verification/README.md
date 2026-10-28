# Synthetic connected local speech acceptance

Base: 60124cd078814a1e735d9b52ee77493cc86fdccf. Branch: aside/local-speech-check-20261028.

## Command

```powershell
pwsh -NoProfile -File scripts/check-synthetic-meeting-pipeline.ps1
```

The runner builds with the existing local NuGet cache as its sole source and NuGetAudit=false. No downloads or provider requests. Build exit 0, zero warnings/errors; smoke process exit 0. Exact logs and exit files are retained. The app dispatches --synthetic-meeting-pipeline-smoke before UI initialization, singleton events or tray construction. Outer watchdog is 360 seconds with process-tree termination; composition waits and cleanup also have bounds.

## Initial observation 2026-10-28 (before cue follow-up)

Existing ggml-small.en.bin was selected with the same ordering as UnifiedWorkspaceServices. Default LocalWhisperRuntime verified its SHA-256 before actual inference. Microsoft David Desktop generated a 16 kHz mono 16-bit WAV with SetOutputToWaveFile BEFORE Speak; no playback. Synthetic samples entered a fake IAudioSourceFactory, not a hardware endpoint. No screen, microphone, loopback, UI, input, account or remote provider was used. No model, runtime or profile settings were changed.

Canonical path: UnifiedWorkspaceServices -> MeetingComposition explicit source refresh / consent / StartAsync -> CaptureGroup -> StopAsync -> MeetingMediaFinalizer real file-only ffmpeg -> playback.wav -> RecordedAudioTranscriber -> borrowed LocalWhisperRuntime -> MeetingSession.ExtractNotes -> MeetingStore SQLite -> newly constructed store readback -> canonical Markdown export. No alternate pipeline or transcriber substitution.

Acceptance: capture stopped, processing complete, saved local Completed record with consent and revision 3, one nonempty fixed-window segment, one same-session verbatim source-linked note, retained canonical playback, exactly one fake source stopped once and disposed, shared runtime warm and not disposed by service, confirmed shutdown, no new ffmpeg process remaining relative to pre-run process IDs. There is no real capture owner because the only factory is fixture-only and video callback throws. Process-name baseline is conservative (unrelated newly started ffmpeg would fail), not process-tree ancestry instrumentation.

## Exact coverage

17.615 seconds; segment-0, 00:00:00 through 00:00:17.6149999. Exact transcript:

> This is a synthetic meeting for a local software test. No real people are present. Decision, we will use blue folders for the imaginary library. Action, Alex will label the blue folders on Friday. This concludes the synthetic meeting.

One extract-0 note points to segment-0 and contains the entire exact transcript. **Zero action-classified notes.** The existing extractor only flags a segment beginning with literal ACTION:. This sample includes action content later in the same fixed window, and recognition used commas rather than colons. This proves connected persistence and source linkage, not semantic decision/action/owner/date extraction, diarization, accurate word timing or live-device behavior. No production media defect was observed in the initial test. The follow-up below changes only Core note classification, not media/composition.

JSON/Markdown/logs are committed. Synthetic WAV, SQLite and media files remain only under this isolated worktree (speech-verification/run and build output) and are intentionally untracked. They are not user recordings.

## Explicit-cue follow-up

Core MeetingSession now recognizes sentence-start Action:/Action,/Action item: (also Action item,) after start-of-text, period, exclamation, question mark or newline. It flags the existing whole-segment verbatim note as an action candidate, without rewriting quotes, creating sentence timestamps, inferring owners/deadlines or adding schema kinds. Decision cues stay in the generic verbatim extract because MeetingNote has only IsAction; there is no decision kind. Ordinary prose and prefixed No action:/Not an action: are not cues. Literal empty/none/no action/not needed/cancelled payloads are excluded. This is a bounded lexical rule, not general negation or semantic reasoning.

Legacy persisted false fallback notes remain readable even when current extraction would flag them; legacy prefix-based true notes are also accepted on read. Explicit re-extraction uses the new rule. New forged positive notes without current or legacy cues are rejected. Source/session/verbatim validation is unchanged. Existing old records are not automatically migrated.

Run focused regression tests with `pwsh -NoProfile -File scripts/check-synthetic-meeting-cues.ps1`; the separate explicit speech runner also asserts exactly one action candidate after real inference. Initial transcript/notes are retained in initial-run; follow-up is in run.

Follow-up execution: 41 focused Meetings tests passed (0 failed/skipped), test exit 0. App build exit 0 (zero warnings/errors). Real synthetic speech smoke exit 0: same exact recognized transcript and 17.615-second fixed-window source, one stored verbatim source-linked note, now exactly **one action candidate**. Decision text remains within that same quoted segment, not a separate classified decision. Stopped/disposed/encoder/shutdown assertions passed again.
