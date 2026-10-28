# Unified-capabilities Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development and test-driven-development. Execute only the assigned task.

**Goal:** Add safe, tested local meeting and browser foundations to OpenClicky, then integrate only after validation and required design direction.

**Architecture:** Existing .NET modular host and job coordinator remain authoritative. New modules separate source records, capture hardware, browser content and cloud providers. A feature is not complete until its actual caller and destination are verified.

**Tech Stack:** .NET 8, C#, existing SQLite, WinForms/WebView2, React 19.2, Whisper.net, optional installed ffmpeg and reviewed pinned MIT audio library.

## Global Constraints
Read ../specs/2026-10-28-unified-capabilities-design.md. No secrets, real account calls, personal capture, automated sign-in, desktop takeover or paid fallback. Preserve existing files and dirty checkout. New UI/motion awaits permitted Opus direction. Worker commits must contain only owned files.

### Task 1: Local meeting records and source-linked exports
Own: new apps/windows/OpenClicky.Core/Meetings/** and tests/OpenClicky.Core.Tests/Meetings/**. No shared SQLite schema helper edits.
- [ ] Write an exact public API subplan in docs/superpowers/plans/2026-10-28-meeting-records.md before production code.
- [ ] Add failing tests for consent required before recording state; invalid/duplicate segment IDs and time ranges; note references restricted to same session; durable reopen and search; bounded input; atomic failure preservation; source deletion and export escaping.
- [ ] Execute focused dotnet test with filter FullyQualifiedName~Meetings; retain failing-test log and exit code.
- [ ] Implement validated immutable records and SQLite-backed store using existing local persistence patterns, timestamped Markdown/JSON export, deterministic extractive notes visibly labeled as such. No invented speakers, decisions, owners or due dates.
- [ ] Run focused and complete Core tests, retain logs, commit owned files, report API signatures and limits.

### Task 2: Nonvisual local recording engine
Own: new apps/windows/OpenClicky.Recording/** and tests/OpenClicky.Recording.Tests/**. Parent owns solution and app references.
- [ ] Read installed ffmpeg capabilities and current mic/capture sources, verify any new dependency license. Write exact API and lifecycle subplan before implementation.
- [ ] Add failing tests for explicit sources/consent, argument injection, unsafe output paths, cancellation, crash, bounded output and no silent device fallback.
- [ ] Implement recorder lifecycle and synthetic-fixture mode, producing local media paths with source metadata, never starting hardware by constructor. Audio capture must be separate from push-to-talk. Do not design or build UI.
- [ ] Use ffmpeg synthetic testsrc/sine to exercise a real encode, then inspect media with ffprobe; no microphone/screen capture in tests. Report installed-tool requirement honestly.
- [ ] Run focused tests, commit owned files and return exact API contract.

### Task 3: Owned Chromium workspace domain
Own: new apps/windows/OpenClicky.Core/OwnedBrowser/** and tests/OpenClicky.Core.Tests/OwnedBrowser/**. No shell/extension/Tray edits.
- [ ] Write exact API and test subplan.
- [ ] Add failing tests for canonical workspace identity, separate profile roots, traversal/reparse-point refusal, safe URL admission, tab ownership, resource caps, state persistence and cross-workspace isolation.
- [ ] Implement profile/navigation/lifecycle policy consumed later by the existing WebView2 host. Page data never becomes privileged host messages. No general CDP TCP server or copied user browser profile.
- [ ] Verify tests and commit. This task is browser foundation, not a completed browser UI.

### Task 4: Circleback read-only API client
Own: new apps/windows/OpenClicky.Providers/Circleback/** and tests/OpenClicky.Core.Tests/Circleback/**.
- [ ] Inspect current official API endpoint shapes; write exact API subplan and source notes.
- [ ] Add failing HttpMessageHandler fixture tests for bearer scope, HTTPS fixed origin, bounded response bodies, pagination same-origin rejection, 401/403/429, cancellation, malformed results and no writes.
- [ ] Implement meetings/transcript/notes/action read DTOs and source provenance, with caller-supplied protected-token accessor. Never log credentials or embed arbitrary server links in Authorization calls.
- [ ] Run focused tests and commit. Real account activation is not a fixture pass.

### Task 5: Parent integration and full verification
Own: solution/project references, existing app composition and shell, docs verification/feature ledger.
- [ ] Review every component diff, fix important findings, then cherry-pick to the isolated integration branch.
- [ ] Obtain required UI direction before implementing browser/meeting surfaces; keep existing style and accessibility patterns.
- [ ] Integrate caller paths without introducing a second coordinator. Do not expose unsupported readiness as Connected or Ready.
- [ ] Run complete Release/Core/Input/React/extension/CDP gates and synthetic recording journey, preserve exact exit codes.
- [ ] Run native fixtures only when desktop is safe; verify pixels and actual saved destinations.
- [ ] Reconcile all 101 ledger IDs individually, with new browser/meeting IDs, test scope and explicit blockers. Merge back only after checking concurrent root changes and coordinating ownership; no force/reset or silent release.
