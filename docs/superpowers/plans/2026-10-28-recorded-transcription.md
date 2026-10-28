# Recorded audio transcription implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans. Execute only assigned files.

**Goal:** Transcribe trusted local WAV/MP4 files without capture, playback, download or upload.
**Architecture:** NAudio 2.2.1 AudioFileReader and streaming WDL resampling produce 16kHz mono fixed windows. Inject a transcription delegate for fixtures; the production constructor forwards each window to the caller-owned LocalWhisperRuntime, preserving its inference semaphore and lifetime.
**Tech Stack:** .NET 8 Windows, existing pinned NAudio and Whisper.net.

## Global constraints
Only new App/Meetings files, RecordedTranscriptionCheck.cs and one top-level smoke dispatch line. No Core/Meetings, recording project, runtime, app composition or UI edits. No speaker identities or word timing claims. No transcript logging in production.

### Task 1: File pipeline and fixtures
- [x] Write RecordedTranscriptionCheck.RunAsync() covering non-16k stereo WAV resampling, exact partial source-window timestamps, silence, cancellation, invalid/missing/relative/URL paths, corrupt WAV, file/duration/window limits and zero model calls on rejected sources.
- [x] Add dispatch: `if (args.Contains("--recorded-transcription-check")) return await RecordedTranscriptionCheck.RunAsync();`
- [x] Run `dotnet run --project apps/windows/OpenClicky.App.SecretStore.Smoke -c Release -- --recorded-transcription-check`; preserve red output and actual exit.
- [x] Add internal `RecordedAudioTranscriber(Func<float[], CancellationToken, Task<string>>, RecordedTranscriptionLimits? = null)` and `(LocalWhisperRuntime, WhisperModelInfo, WhisperDecodeOptions, RecordedTranscriptionLimits? = null)` constructors. Add `Task<IReadOnlyList<RecordedAudioWindow>> TranscribeAsync(string absoluteLocalPath, CancellationToken = default)`.
- [x] Enforce immutable validated limits: file <=512MiB, duration <=2h, window 1..30 seconds, <=7200 windows, output <=2MiB characters. Reject UNC/network/reparse paths. Hold read lock; preflight complete decoded stream before inference. Decode a second pass into bounded arrays; reject empty/nonfinite samples. Skip model on silence. Return immutable source-window start/end and text, explicitly not word timings.
- [x] Rerun checks and full Release solution plus Core/Input tests, preserving logs/exits.

### Task 2: Optional real local-model check and handoff
- [x] If an existing English model passes existing integrity verification, synthesize one known sentence with System.Speech.SetOutputToWaveFile, then use the real runtime through the adapter. No speaker output. Otherwise report unavailable without download.
- [x] Record APIs, limits, decoder/cancellation limitations and exact verification scope. Commit only owned files, confirm no background work remains.
