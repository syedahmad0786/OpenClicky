# M media finalization delivery

## Implemented
- Confirmed capture stop schedules one shared finalization task; manual Transcribe uses the same path.
- One/two selected local WAV tracks -> mono 16k PCM playback.wav -> final.mp4 containing original video + mixed AAC. Existing RecordedAudioTranscriber receives playback.wav, not the first source or MP4; existing ExtractNotes/store path unchanged.
- Screen-only: retained video, no STT. Audio-only: mixed audio. Failed selected capture tracks refuse automatic partial processing. Source capture timing JSON plus file manifest explicitly label approximate alignment, no diarization/sample-perfect claims.
- Mux errors retain original video/audio and mixed audio, expose separate artifact players, report error. Existing retain=false privacy deletion remains authoritative even on failures.
- File-only protocol and explicit WAV/MOV demuxers, independent option allowlist rejects hardware/lavfi demuxers; root/reparse/UNC/ADS guard. 2 inputs, 20-minute output, 40 MB WAV/1.1 GB MP4, 2-minute process timeout, bounded error draining, kill-tree cleanup on cancellation/fault. No new capture engine or bundled encoder.
- Media route authorizes stored ID, fixed artifact names, owned non-reparse paths; WAV/MP4 MIME; single and suffix ranges, 416 for unsatisfiable/multiple ranges. Separate retained-source players only, no visual redesign.
- Optional constructor parameter Action? refreshSources=null; only bridge refreshSources calls RefreshSources(). Cached catalog contract unchanged, constructor does not enumerate.

## Verification
- Isolated new console smoke links only finalizer/range helpers, no capture factory, UI, account, provider or device code.
- media-verification/media-checks.log: exit 0. Fake-runner mix fault, mux fault, cancellation; file ownership and 7 hardware/synthetic input rejection cases; byte range tests.
- Real ffmpeg generated 2-second blue H.264 video and separate 440/880Hz WAV fixtures; production finalizer ran mix+mux. ffprobe exit 0 reports video and AAC streams. DFT checks establish BOTH tones in canonical playback.wav. Audio-only and screen-only pass. Fixtures at media-verification/fixtures; no microphone/screen devices opened.
- media-verification/app-build.log: app Release build exit 0, zero warnings/errors. Final error persistence and incomplete-track guard edits followed this build, so final exact source requires parent's integration compilation. Source refresh callback was added during build; do not infer exact inclusion from assembly result.
- No live Whisper model or full capture->notes runtime test: canonical wiring is source-reviewed, synthetic acceptance is media-layer only. No native player UI shown; range helper is executable-tested, WebView serving is compile-tested only.
- Existing Recording process boundary is internal to a different assembly; helper mirrors its ProcessStartInfo ArgumentList/kill-tree/drain strategy instead of modifying shared recording APIs.

## Parent dispatch
Run powershell -File scripts/check-meeting-media.ps1 (standalone; no SmokeProgram change). Final integration must rebuild host and workspace; this task did one app build. Installed ffmpeg path is the user-provided WinGet 8.1 bin, no fallback/bundling/download. No Program/Tray/settings/Browser/solution edits.

## Scope / caveats
File-start alignment is approximate and does not compensate independent capture start latency. Filesystem ownership assumes app-owned directories are not concurrently writable by an adversary. Cancellation cleanup is bounded but OS kill failure cannot be guaranteed recoverable. Mux errors block automatic STT until retry, rather than treating a partially finalized artifact as complete. Focused tests were added before first execution, not a recorded red/green TDD cycle.
