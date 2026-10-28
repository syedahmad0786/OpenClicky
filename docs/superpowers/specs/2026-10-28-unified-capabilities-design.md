# OpenClicky unified-capabilities implementation

Date: 28 October 2026. User's latest build instruction supersedes the 26 October design-only boundary. The prior six-view blueprint remains architectural input, not implementation proof.

## Product and architecture
Extend the existing HeyClicky-parity companion, not a replacement dashboard. Preserve all current extras. Keep the existing job coordinator, immutable access snapshots, physical-desktop lease, native browser extension and protected credentials. Add a first-party Chromium/WebView2 workspace and local recording/transcript/notes capabilities as separate modules. Treat Circleback as an optional authenticated meeting source, not the local recorder or authority over unrelated contact facts.

## Parallel components
1. Meeting records: durable local sessions, timestamped transcript segments, source-linked extractive notes and actions, explicit retention and exports. No model calls, no implicit memory promotion or cloud sync.
2. Recording engine: user-declared capture sources and explicit consent, bounded local screen/audio recording, stop/cancel/recovery, existing verified local Whisper for transcription after integration. Use a separately selected ffmpeg executable, never auto-download or silently upload. Any new permissive dependency must be pinned and noticed.
3. Owned browser foundation: first-party isolated WebView2 user-data directories, explicit workspace identity, navigation validation, untrusted-content boundary and lifecycle. Retain external browser bridge. The owned surface must never expose shell host objects, filesystem or secrets to web pages.
4. Circleback read adapter: fixed HTTPS API origin, protected supplied credential, bounded responses, same-origin pagination, cancellation, rate-limit/auth failure mapping, no mutation endpoints or media upload. Account activation remains separately gated.
5. Integration: expose only working capabilities in existing companion, review all A1 through G-S7 statuses, run the complete existing tests plus new component and journey checks.

## Acceptance boundaries
- No production accounts, personal microphone/screen capture, cloud model calls, emails or purchases in automated tests. Use disposable fixtures and synthetic audiovisual media.
- No new UI/motion before actual allowed Claude Opus 5.5 direction. UI/UX Pro Max supplies accessibility/review guidance but does not substitute for that model.
- Native desktop tests wait for no competing desktop control or physical user activity. Another external Claude task is active in the original checkout; do not terminate or overwrite it.
- Confirm-each stays default. Do not widen permissions, harvest subscription tokens, reuse browser cookies or bypass sign-in/MFA.
- Source availability, successful isolated tests, actual local app behavior, signed-in provider acceptance and release are separate states. No 100-percent-working claim without complete evidence.
- Proprietary art/prompts/code, telemetry/referrals/billing and unsafe blind input are not copied just to make a ledger green. Each excluded row remains explicitly reconciled.
- Parent owns integration branch, solution/project reference changes, shell wiring, final review, merges and release. Workers own isolated branches and only their assigned paths.

## Decisions
Choose WebView2 rather than a fresh Chromium fork: current app already ships its official runtime binding and keeps evergreen runtime updates. Choose local transcript/notes first and optional cloud pull: recording never implies upload. Choose small capability modules rather than another agent coordinator.

## Baseline
HEAD efc737e: fresh Release build zero warnings/errors; Core 2351/2351; Input 48/48. 101 source ledger IDs, 99 through G-S7. 56 main feature IDs have implementation, not universal native acceptance. 59 native checks remain historical pending. Own browser and meetings were absent. Exact baseline metadata is recorded alongside this spec.
