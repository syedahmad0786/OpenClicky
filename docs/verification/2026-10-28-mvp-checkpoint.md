# Integrated OpenClicky MVP checkpoint

Observed 2026-10-28T05:54:09.515Z. Binary/source revision: f1b0c94b71603664efc516f0f75328e0c3e8b4e8. This is an MVP checkpoint, not acceptance of all 99 requested feature IDs or release certification.

## Run on this PC

Double-click D:\OpenClicky\.artifacts\unified-20261028\MVP\START-MVP.cmd. It starts the built executable with --unified-mvp. If already running, use the OpenClicky isolated local MVP tray menu. The package is a local developer build, not a signed installer. .NET 8 and WebView2 were available for the successful native checks on this PC.

The isolated mode opens the owned browser and recordings/meetings windows. It does not start the normal account-connected host, hooks, routines or provider jobs. Its profile is %LOCALAPPDATA%\OpenClicky-Unified-MVP. No original checkout was replaced.

## Verified

- Release solution build: exit 0, zero warnings/errors.
- Core: 2,587 passed. Input: 52. Recorder: 24, including explicitly allowlisted synthetic encoding. Meeting audio: 22. Frontend: 387. Total: 3,072, zero failures/skips in those runs.
- Frontend build: exit 0. It has existing large-chunk and Node deprecation warnings. Frontend and fixture source did not change between its passing revision 94ee03a and binary revision f1b0c94.
- Final native owned-browser journey: exit 0. Real hidden WebView2 plus intercepted fixture, existing approval/session stack, DOM fill/click readback, stale/cross-job rejection and profile cleanup. This is not a live provider-job test.
- Final meeting workspace and separate-STA construction checks: exit 0. Fake capture boundaries, real local files/SQLite, bridge checks.
- Staged executable composition smoke: exit 0. No source enumeration during construction/state reads, explicit refresh only, confirmed idle shutdown.
- Staged executable synthetic speech pipeline: exit 0. Microsoft David Desktop wrote file-only audio; existing verified local small.en Whisper model produced a transcript. Canonical consent/start/stop/finalization/playback WAV/transcription/store/reopen/export passed. One segment, one verbatim source-linked note, one explicit-cue action candidate. Fake source disposed, shutdown confirmed, no new ffmpeg remained.

## Connected implementation

- Shared recorder, WASAPI adapter, media mixer/muxer, Whisper runtime and canonical meeting store; no duplicate capture engine or scheduler. Source refresh is connected to the native button.
- Owned browser route picker feeds the existing job session factory. Queue/SEND freezes route/workspace, steering preserves it, existing approvals/pause/access/stop registry remain in use. Shutdown blocks new setups and drains owned lifetimes before window/store disposal; timeout/unknown cleanup refuses exit. External Chrome remains the default.
- Opt-in dictation history/vocabulary, guarded multiline native Edit insertion, connector editing/capability metadata, proactive 1/3/5 cadence, routine voice proposals and resumable onboarding are integrated. Their native/account acceptance remains scoped.
- AG-UI and MCP are reused. EveryApp was assessed as a cloud gateway, not adopted as another desktop/orchestration stack. Literal every.app.dev and everyvy identity remain unresolved; awp.dev was a software studio, not an identified protocol. See requested-protocols report.

## Remaining gates and exclusions

- [blocked] Visible native toolbar and meeting-page acceptance: desktop activity interrupted both safe launch attempts. No visible MVP was launched by those attempts. A safe-idle follow-up is being arranged; do not treat initial construction/native content checks as rendered toolbar acceptance.
- [blocked] Real microphone/screen/system-audio and account/provider acceptance require a separate explicit test scope and consent. No such recording/account test was performed by these final checks.
- Standalone isolated MVP is manual; provider-backed owned-browser routing is implemented in the normal host, not enabled in this isolated mode. Downloads and permissions UI remain unavailable.
- Multiline insertion is certified only for native Win32 Edit controls; other destinations retain editable drafts. Native insertion acceptance is still pending.
- E-S5 finished-session resume remains unsupported by the current provider API; E-S8 is the learned how-to list/edit UI, still deferred. Neither is complete.
- Notes are verbatim, segment-linked extracts with narrow explicit Action cues. There is no separate Decision kind, inferred owner/deadline, sentence timing or general semantic summary claim.
- ffmpeg is not bundled; local GPL encoder distribution/licensing is a separate decision.

## Recording incident remains disclosed

An earlier test inadvertently attempted a real recording launch. The historical 36-byte partial only establishes an MP4 header, not proof of zero earlier capture. Its record is docs/verification/2026-10-28-recording-test-incident.md. Passing subsequent synthetic tests does not erase that incident.

## Evidence

Full receipts and logs: D:\OpenClicky\.artifacts\unified-20261028. Important files: mvp-final-native-build-result.json, mvp-final-native-tests-result.json, mvp-frontend-reconciled-tests-result.json, mvp-final-native-smokes-result.json, mvp-final-speech-result.json, mvp-final-stage-result.json. Synthetic transcript/notes and initial/follow-up evidence are also in speech-verification.

OpenClicky.App.dll SHA256: 72ABF9C830CB3BBDCC9BCABD1EB641BF1C98D67ECDD5C6286A151E5ECCF988EB.

## Final native verification at 16:41 PKT

- Product source remains `103138428a66f69a26fb2de494d0a749eb7d16ec`; App DLL SHA256 `D6FA3CA7693687FF842CF6AA3B62CAD501317C1F07D903AEC3BE6C1FD331E192`. Documentation reconciliation does not rebuild or replace the frozen package.
- Final aggregate: 3,081 formal tests (Core2,596 + Input52 + Recording24 + MeetingAudio22 + frontend387), Release builds, all three hidden native fixtures, staged composition and exact staged file-only synthetic speech passed.
- Explicit visible production-context lifetime fixture passed: both windows, minimize/close preserve tray, zero source enumeration calls, canonical idle quit confirmed, exit0, owned GUID profile cleaned. This is not a long-duration or real-capture acceptance.
- Visible toolbar pixels actually inspected: DPI144, native chrome180px, all three rows visible, footer bottom707 within viewport bottom719. Exact matching already-running isolated MVP PID16972 was checked read-only and its browser reopened from its idle-status tray menu. Zero physical input; two expected own context-key events. No recording controls, source refresh, normal host or account/provider settings touched. Existing process left running; its lifetime not adopted or terminated.
- Current receipts: `D:\OpenClicky\.artifacts\unified-20261028\mvp-native-final-verification.json`, `mvp-fixed-visible-toolbar-result.json`, `mvp-fixed-lifetime-result.json`, `mvp-verified-speech-result.json` and `mvp-handoff.json`. Screenshot is saved in the parent session temporary directory and inspected before acceptance.
- Independent source-file review remains unavailable, no conclusion. Real hardware/providers/accounts, production profiles, physical cross-monitor transitions and all99-feature acceptance remain unverified; E-S5 is provider-limited and E-S8 deferred. Native Win32 Edit insertion scope and the historical recording-launch incident remain unchanged.
- See `2026-10-28-native-followup-fix.md` for failed optional hidden-image evidence and scope details. All native readiness monitors are deleted. No product code changed after the frozen verified build.
