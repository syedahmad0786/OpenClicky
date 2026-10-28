# Recorded local audio transcription report

## Delivery
Base c769b53. No Core/Meetings, recorder project, LocalWhisperRuntime, app composition or project-file changes. One smoke dispatch line only. No browser tabs opened, UI/capture/playback, model download, cloud or paid calls.

## Internal API (OpenClicky.App.Meetings)
- `RecordedAudioWindow(TimeSpan Start, TimeSpan End, string Text, bool IsSilence)` is an immutable source-window record, with no speaker field.
- `RecordedTranscriptionLimits(long MaxFileBytes = 536870912, int MaxDurationSeconds = 7200, int WindowSeconds = 30)` accepts only positive limits no larger than those hard maxima; windows are 1..30 seconds.
- `RecordedAudioTranscriber(Func<float[], CancellationToken, Task<string>> transcribe, RecordedTranscriptionLimits? limits = null)` injects inference for fixtures.
- `RecordedAudioTranscriber(LocalWhisperRuntime runtime, WhisperModelInfo model, WhisperDecodeOptions options, RecordedTranscriptionLimits? limits = null)` borrows the exact caller-owned runtime. Neither construction nor disposal starts capture, loads a model, or creates a coordinator. The adapter is not disposable and never disposes the runtime.
- `Task<IReadOnlyList<RecordedAudioWindow>> TranscribeAsync(string absoluteLocalPath, CancellationToken token = default)` returns only a completed read-only result; errors/cancellation propagate without partial result publication.

## Bounds and semantics
Only absolute fixed-local-drive `.wav` and `.mp4` paths, rejecting UNC/device paths, alternate data streams and reparse-point ancestors. Held read-only source handle prevents ordinary concurrent writers/deletion. A complete decode preflight precedes every model call. WAV additionally validates RIFF/chunk file bounds to catch truncation that NAudio otherwise tolerates. WAV uses AudioFileReader/WaveFileReader and MP4 uses Media Foundation; streaming WDL resampling and bounded channel averaging provide 16kHz mono float samples. Max input channels 8, rates 8k..192k. Max window array 480000 floats (1.92MB), decoder scratch buffers are bounded managed arrays. Total duration limits imply at most 7200 windows. Max returned model text is 16384 characters/window and 2097152 characters total. No production transcript/path/sample logging.

Ranges are uniform source-relative decoded sample-window ranges, NOT word timings, alignment, diarization or speaker identities. Silence windows retain their ranges with empty text and IsSilence=true; threshold is absolute peak <=0.00001. There is no speaker inference. WDL's finite filter tail produces 39990 samples for the 2.5-second 48kHz fixture rather than 40000: the returned final range ends at 2.499375s. Ranges describe the actual decoded windows, not a claim of sample-perfect original-media timing. No padding, invented transcript or overlap stitching is added.

Cancellation is checked before file access, during RIFF/preflight/decode reads, between windows and immediately after inference; the identical token is passed to inference. Native synchronous codec/file reads cannot be interrupted mid-call; cancellation takes effect on return. This is a trusted-caller local decoder, not an adversarial codec sandbox or a hard native allocation/wall-clock quota. Decoder internals are OS/NAudio-owned. Callers own background scheduling and runtime lifetime. WAV must be ordinary RIFF (not RF64), and MP4 support depends on installed Windows Media Foundation codecs. Constructors do not initiate work. Two-pass preflight intentionally doubles decode I/O to prevent model calls on invalid input.

## Verification
- Initial RED: missing new namespace/API, exit 1. Intermediate compile correction retained separately; not represented as behavioral proof.
- Behavioral RED: truncated WAV was incorrectly accepted; fixture failed before RIFF validation. Full failing log retained below.
- GREEN smoke with file-only WAV/MP4 fixtures, silence, path/type/file/duration/window/text limits, pre/mid cancellation, immutable fixed ranges, no invalid-input model calls, and two adapters sharing one serialized fake runtime: exit 0.
- Real local check: existing English model passed SHA256 verification. System.Speech synthesized the known sentence only to a WAV file. Actual existing LocalWhisperRuntime recognized: `The quick brown fox jumps over the lazy dog.` No speaker output, recording, download or network call.
- `dotnet build OpenClicky.sln -c Release`: exit 0, zero warnings/errors.
- Full Core tests: exit 0, 2351 passed, zero failed/skipped.
- Full Input tests: exit 0, 48 passed, zero failed/skipped.
- No application composition/integration, real recording, UI or release acceptance is claimed.

## Full logs and actual exits
Raw copies also reside at `D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028-logs`.

### chunk-red.log (exit -532462766)

```text
Unhandled exception. System.InvalidOperationException: bounded resampling/chunking calls=3 lengths=16000,16000,7990
   at RecordedTranscriptionCheck.Require(Boolean value, String label) in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\RecordedTranscriptionCheck.cs:line 115
   at RecordedTranscriptionCheck.RunAsync() in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\RecordedTranscriptionCheck.cs:line 27
   at Program.<Main>$(String[] args) in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\Program.cs:line 17
   at Program.<Main>(String[] args)
```

### core-tests.log (exit 0)

```text
  Determining projects to restore...
  All projects are up-to-date for restore.
  OpenClicky.Core -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Core\bin\Release\net8.0\OpenClicky.Core.dll
  OpenClicky.Providers -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Providers\bin\Release\net8.0\OpenClicky.Providers.dll
  OpenClicky.Core.Tests -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\tests\OpenClicky.Core.Tests\bin\Release\net8.0\OpenClicky.Core.Tests.dll
Test run for D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\tests\OpenClicky.Core.Tests\bin\Release\net8.0\OpenClicky.Core.Tests.dll (.NETCoreApp,Version=v8.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:  2351, Skipped:     0, Total:  2351, Duration: 10 s - OpenClicky.Core.Tests.dll (net8.0)
```

### final-smoke.log (exit 0)

```text
PASS stereo 48kHz -> mono 16kHz bounded windows, partial tail and fixed source ranges
PASS silence, cancellation, path/type/corrupt/file/duration/window/text limits and zero model calls on rejected input
PASS two adapters borrow one runtime, one load and serialized inference
PASS actual verified local Whisper on file-only synthetic sentence; fixed source ranges, not word timings: The quick brown fox jumps over the lazy dog.
```

### green.log (exit 1)

```text
D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App\Meetings\RecordedAudioTranscriber.cs(129,35): error CS1503: Argument 2: cannot convert from 'int' to 'System.StringComparison' [D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App\OpenClicky.App.csproj]

The build failed. Fix the build errors and run again.
```

### green2.log (exit -532462766)

```text
Unhandled exception. System.InvalidOperationException: bounded resampling/chunking
   at RecordedTranscriptionCheck.Require(Boolean value, String label) in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\RecordedTranscriptionCheck.cs:line 87
   at RecordedTranscriptionCheck.RunAsync() in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\RecordedTranscriptionCheck.cs:line 27
   at Program.<Main>$(String[] args) in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\Program.cs:line 17
   at Program.<Main>(String[] args)
```

### input-tests.log (exit 0)

```text
  Determining projects to restore...
  All projects are up-to-date for restore.
  OpenClicky.Core -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Core\bin\Release\net8.0\OpenClicky.Core.dll
  OpenClicky.Input -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Input\bin\Release\net8.0-windows\OpenClicky.Input.dll
  OpenClicky.Agent -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Agent\bin\Release\net8.0-windows\OpenClicky.Agent.dll
  OpenClicky.Input.Tests -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\tests\OpenClicky.Input.Tests\bin\Release\net8.0-windows\OpenClicky.Input.Tests.dll
Test run for D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\tests\OpenClicky.Input.Tests\bin\Release\net8.0-windows\OpenClicky.Input.Tests.dll (.NETCoreApp,Version=v8.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    48, Skipped:     0, Total:    48, Duration: 318 ms - OpenClicky.Input.Tests.dll (net8.0)
```

### mp4-smoke.log (exit 0)

```text
PASS stereo 48kHz -> mono 16kHz bounded windows, partial tail and fixed source ranges
PASS silence, cancellation, path/type/corrupt/file/duration/window/text limits and zero model calls on rejected input
PASS actual file-only synthetic AAC/MP4 via Media Foundation decoder and 16k mono pipeline
PASS two adapters borrow one runtime, one load and serialized inference
PASS actual verified local Whisper on file-only synthetic sentence; fixed source ranges, not word timings: The quick brown fox jumps over the lazy dog.
```

### red.log (exit 1)

```text
D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\RecordedTranscriptionCheck.cs(4,22): error CS0234: The type or namespace name 'Meetings' does not exist in the namespace 'OpenClicky.App' (are you missing an assembly reference?) [D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\OpenClicky.App.SecretStore.Smoke.csproj]

The build failed. Fix the build errors and run again.
```

### solution-build.log (exit 0)

```text
  Determining projects to restore...
  Restored D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Sandbox\OpenClicky.Sandbox.csproj (in 2.56 sec).
  Restored D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Overlay.Smoke\OpenClicky.Overlay.Smoke.csproj (in 2.59 sec).
  Restored D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Agent.Smoke\OpenClicky.Agent.Smoke.csproj (in 2.59 sec).
  Restored D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Capture.Smoke\OpenClicky.Capture.Smoke.csproj (in 2.59 sec).
  Restored D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\tests\OpenClicky.Core.Tests\OpenClicky.Core.Tests.csproj (in 2.63 sec).
  Restored D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\tests\OpenClicky.Input.Tests\OpenClicky.Input.Tests.csproj (in 2.63 sec).
  Restored D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Surface.Smoke\OpenClicky.Surface.Smoke.csproj (in 2.64 sec).
  8 of 15 projects are up-to-date for restore.
  OpenClicky.Core -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Core\bin\Release\net8.0\OpenClicky.Core.dll
  OpenClicky.Capture -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Capture\bin\Release\net8.0-windows10.0.19041.0\OpenClicky.Capture.dll
  OpenClicky.Input -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Input\bin\Release\net8.0-windows\OpenClicky.Input.dll
  OpenClicky.Overlay -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Overlay\bin\Release\net8.0-windows\OpenClicky.Overlay.dll
  OpenClicky.Providers -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Providers\bin\Release\net8.0\OpenClicky.Providers.dll
  OpenClicky.Agent -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Agent\bin\Release\net8.0-windows\OpenClicky.Agent.dll
  OpenClicky.Sandbox -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Sandbox\bin\Release\net8.0-windows\OpenClicky.Sandbox.dll
  OpenClicky.Capture.Smoke -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Capture.Smoke\bin\Release\net8.0-windows10.0.19041.0\OpenClicky.Capture.Smoke.dll
  OpenClicky.Agent.Smoke -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Agent.Smoke\bin\Release\net8.0-windows\OpenClicky.Agent.Smoke.dll
  OpenClicky.Input.Tests -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\tests\OpenClicky.Input.Tests\bin\Release\net8.0-windows\OpenClicky.Input.Tests.dll
  OpenClicky.Overlay.Smoke -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Overlay.Smoke\bin\Release\net8.0-windows\OpenClicky.Overlay.Smoke.dll
  OpenClicky.Core.Tests -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\tests\OpenClicky.Core.Tests\bin\Release\net8.0\OpenClicky.Core.Tests.dll
  OpenClicky.App -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App\bin\x64\Release\net8.0-windows10.0.19041.0\OpenClicky.App.dll
  OpenClicky.Surface.Smoke -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.Surface.Smoke\bin\Release\net8.0-windows10.0.19041.0\OpenClicky.Surface.Smoke.dll
  OpenClicky.App.SecretStore.Smoke -> D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\bin\Release\net8.0-windows10.0.19041.0\OpenClicky.App.SecretStore.Smoke.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:13.42
```

### tail-red.log (exit -532462766)

```text
Unhandled exception. System.InvalidOperationException: bounded resampling/chunking
   at RecordedTranscriptionCheck.Require(Boolean value, String label) in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\RecordedTranscriptionCheck.cs:line 115
   at RecordedTranscriptionCheck.RunAsync() in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\RecordedTranscriptionCheck.cs:line 27
   at Program.<Main>$(String[] args) in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\Program.cs:line 17
   at Program.<Main>(String[] args)
```

### tail-red2.log (exit -532462766)

```text
PASS stereo 48kHz -> mono 16kHz bounded windows, partial tail and fixed source ranges
Unhandled exception. System.InvalidOperationException: Expected rejection: InvalidDataException
   at RecordedTranscriptionCheck.Reject[T](Func`1 action) in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\RecordedTranscriptionCheck.cs:line 114
   at RecordedTranscriptionCheck.RunAsync() in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\RecordedTranscriptionCheck.cs:line 44
   at Program.<Main>$(String[] args) in D:\OpenClicky\.codex-build\aside-recorded-transcription-20261028\apps\windows\OpenClicky.App.SecretStore.Smoke\Program.cs:line 17
   at Program.<Main>(String[] args)
```

## Quiescence
All spawned smoke/build/test command sessions were observed exited. No browser tabs, background servers or capture tasks were started. No deferred writes or worker tasks remain.
