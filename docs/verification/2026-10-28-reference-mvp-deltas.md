# Reference MVP behavior deltas | 2026-10-28

Bounded read-only lane while builders run. Seven deltas, not a replacement catalog or architecture. Prioritize 1, 3, 5. Existing owners retain ownership. Proposed acceptance contracts below are not claims of shipped parity. No target execution, account access, traffic inspection, installs or proprietary code/assets copied.

## Identity and evidence boundary

- **HeyClicky**: reused `D:/OpenClicky/.artifacts/unified-20261028/heyclicky-identity-rea.json`: assembly 1.1.1.0, .NET 9 CIL + ReadyToRun, SHA-256 `1ed48ccf9a368a64343ba48651b336c3483a45019983b76a1b82ede6ecb488b4`, REA `ev_37e7d61ddec1d3a1fb4a86e2fea485a9909d5e5b89d60e2e1f5e6cc9ca55f275`. Identity does not prove behavior. Focused prior static findings come from `D:/OpenClicky/docs/research/heyclicky-1.1.1/voice-inventory.md`, sections 1-2, with its metadata/ldstr/constant limitations. No doctor/setup repeated or new REA analysis needed.
- **Wispr Flow**: official https://wisprflow.ai/features and https://wisprflow.ai/demo inspected. Observed published feature/demo text, NOT live microphone recognition or independently tested accuracy/latency.
- **Strawberry**: official docs identify **Strawberry Browser**, a browser with AI companions, tabs and background agent work. This is the matching browser reference, not an assumed OpenAI codename. Sources: https://docs.strawberrybrowser.com/introduction/what-is-strawberry.md ; https://docs.strawberrybrowser.com/ai/chat.md ; https://docs.strawberrybrowser.com/ai/agent-runs.md . These establish documented behavior, not installed/runtime verification or definitive confirmation of the user's intended vendor.
- OpenClicky source was read directly in this worktree. Builders may change it subsequently. Group IDs use `2026-10-28-feature-ownership.json`; older ledger Missing labels are not current implementation truth. All source paths below are relative to `apps/windows/` unless noted.

## 1. Preserve safe multiline dictation formatting

**Groups:** D2, D3, D-S1. **Priority:** immediate concrete mismatch.

**Reference observed:** Wispr demo presents spoken groceries as a numbered list and dictated email as paragraphs; features document formatting/backtracking.

**Source observed:** `OpenClicky.Core/Dictation/DictationFlow.cs::DeliverAsync` passes `(context?.SingleLine ?? false) || !spoken.Contains('\n')` to `DictationTextFit.Fit`. Cleanup-generated line breaks therefore fold whenever the raw transcript has no newline, even in a multiline field. This is an intentional safety guard.

**Proposed delta / reuse:** Extend existing `DictationFlow`, `DictationTextFit`, `TalkClientDictationCleaner`, `UiaDictationField` and `ClipboardPaste` with explicit safe-multiline delivery capability. Preserve list/paragraph breaks only with verified paste into a known multiline target; otherwise fold or offer clipboard output. Never remove the guard globally or send Enter to a chat/terminal field.

**Acceptance:** Spoken list/email retains expected breaks in a fixture editor; single-line/search/terminal fields never submit or execute. Clipboard restoration/readback remain intact. This is inferred implementation work, not a performed test.

## 2. Make spoken corrections an explicit cleanup regression contract

**Groups:** D2. **Priority:** test-first addition.

**Reference observed:** Wispr demo corrects a meeting time from 6pm to 7pm; features explicitly name Backtrack/filler removal.

**Source observed:** `DictationCleanup.SystemPrompt` already removes false starts/fillers and preserves meaning. `Accept` rejects empty, excessive or low-overlap output. No explicit backtracking rule in the inspected prompt; absence of behavior across all models/tests is NOT established.

**Proposed delta / reuse:** Add deterministic cleaner fixtures and an explicit correction-preservation rule only if needed in existing `DictationCleanup`. Reuse `TalkClientDictationCleaner`, provider route, acceptance guard, timeout and raw fallback. No new STT service.

**Acceptance:** Final corrected time survives; no invented recipient/subject; original language preserved; cleanup failure yields raw text. Mocked tests do not prove live-model accuracy.

## 3. Show truthful insertion versus clipboard outcomes

**Groups:** D3, D-S1, A5. **Priority:** immediate integration acceptance.

**Reference observed:** Saved HeyClicky voice inventory section 2 describes target capture before recording, refusal on lost focus/password/held modifiers, and Inserted/PastedBlind/Clipboard distinctions. Static evidence, not a new live observation.

**Source observed:** `OpenClicky.App/Dictation/UiaDictationField.cs` already acquires `DesktopLease` and requires current focus. `FieldInsertOutcome` separates `Verified` and `InputSent`; `DictationFlow` returns Inserted only on verified insertion, otherwise Clipboard.

**Proposed delta / reuse:** Wire existing `DictationCards`/notch status to inserted, attempted-unverified plus copied, or not-inserted plus copied. Keep `DesktopLease`, `DictationTarget` and current clipboard path. Verify existing UI first; do not rebuild insertion.

**Acceptance:** Focus change, occupied lease and unsupported-target fixtures never show attempted input as verified. No automatic repeated blind paste (duplicate risk). Recoverable text and password-field protections remain.

## 4. Keep correction learning bounded and reversible

**Groups:** D4, A5. **Priority:** integration check, not a second learner.

**Reference observed:** Wispr features document learning corrected spellings/manual entries; saved HeyClicky inventory describes learned-word notification and removal.

**Source observed:** `OpenClicky.Core/Dictation/DictationCorrectionDetector.cs` already learns only one similar changed word in the exact inserted span, stable over two observations; it rejects multiword/no-space-script edits and stops when the span is lost.

**Proposed delta / reuse:** Verify detector-to-settings integration shows the learned term and one-action removal using `SettingsService`, dictionary settings and `DictationCards`. Skip changes if already complete. No whole-document collection or separate personalization service. UI wiring was not exhaustively inspected.

**Acceptance:** One correction yields one removable term; sentence rewrites or neighboring-field changes yield none; removal persists and affects subsequent cleanup context.

## 5. Bind page context to the message that used it

**Groups:** G1, G2, A3. **Priority:** immediate browser/chat seam.

**Reference observed:** Strawberry chat docs attach visible-page context on send, both visible pages in split view, focused selection, and page chips after sending. `@` references open tabs/chats.

**Source observed:** `OpenClicky.Core/OwnedBrowser/OwnedBrowserWindowContracts.cs` exposes workspace/tab IDs, titles, URLs and active IDs, but its inspected command whitelist has no chat-context attachment. `OwnedBrowserChromeBridge` serializes validated commands. `apps/companion-workspace/src/shell/notch/ChatTab.tsx` submits only text in the inspected path.

**Proposed delta / reuse:** Add bounded message context: stable workspace/tab ID, URL/title, capture time/navigation identity, optional selected text and inclusion chip. Reuse owned-browser host, existing shell bridge, `BrowserBridgeServer` and `BrowserOps`, not a second driver. Start with explicitly selected active tab; split-view/all-tabs can wait. Respect existing consent/exclusions rather than copying another vendor's automatic capture defaults.

**Acceptance:** Submit on page A then navigate to B: preserve A evidence or mark stale, never relabel B as A. Other workspaces/off-scope tabs stay excluded. Existing browser UI does not establish agent-control capability.

## 6. Separate per-chat follow-up queue from queued-job text steering

**Groups:** A3, E2, E5. **Priority:** after current integration.

**Reference observed:** Strawberry chat docs define per-chat FIFO follow-ups, each with its own attachments/context. Steer stops current response and runs the chosen item next, retaining the rest. Windows Ctrl+Enter stops and sends immediately.

**Source observed:** `OpenClicky.Core/Work/JobSteer.cs::Append` concatenates text into one queued job ask, capped at 8,000 characters. `OpenClicky.App/Work/TrayApplicationContext.Work.cs` already owns `_queuedStarts`, admission/cancellation/leases. Inspected `ChatTab.tsx` submits and clears draft with no visible per-message queue. This does not prove no queue exists elsewhere.

**Proposed delta / reuse:** Immutable queued message envelopes in the existing chat/job owner. Do not treat `JobSteer.Append` as FIFO message semantics or add a scheduler. Reuse `JobAdmission`, `JobRun`, current cancellation and `DesktopLease`. Acknowledge cancellation separately from actual release; only then start the steered item.

**Acceptance:** A/B/C retain their own context; steer C runs C then remaining FIFO without losing B. Other chats untouched. Retry/double click cannot duplicate sends or concurrent input. Stop cannot restart without a queued user request.

## 7. Link verified outputs and label retained interrupted-work results

**Groups:** E3, E4, E6, A6. **Priority:** small result-contract extension.

**Reference observed:** Strawberry agent-run docs describe inspectable work traces, feedback, interrupted banners and Go to links for completed connected-app actions.

**Source observed:** `OpenClicky.Core/Work/JobResult.cs` has summary/files/next/UserStep. `SafeFile` restricts files to existing non-reparse paths inside the job folder. `ForStore` preserves previous good results after stop/failure. Remote result links are not in the inspected record.

**Proposed delta / reuse:** Reuse `JobResult`, `JobProgress`, `JobCards`, `JobDeck` and connector receipts. Add a validated output link only from a real tool receipt, with completed/partial/interrupted provenance. Do not infer successful creation from model prose or present retained previous output as newly produced. User-step links request action, not prove completion.

**Acceptance:** Receipt opens exact produced fixture resource; interruption labels prior/partial output; invented model URLs do not become verified result links; NeedsYou remains until its existing gate is satisfied.

## Stop line

No new browser/STT engine, scheduler, correction service, meeting store or cloud account justified. Snippets/styles, shared dictionaries, mobile sync, browser password/import parity and broader Strawberry features deliberately deferred. Existing full planning pack remains canonical. No visual redesign, model-direction run, runtime test or production acceptance performed.

New web markdown/tool captures are in this child session's temporary directory `C:/Users/ahmad/.aside/u/0/sessions/2026-10-28_ekJFmmlCNUfU9dCG/tmp`. No new REA raw output generated. No browser tabs opened. Only this document written in parent worktree; no commit.
