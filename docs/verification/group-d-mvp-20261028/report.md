# Group D dictation MVP, 2026-10-28

Base: 97e4f9d. Scoped implementation, not native acceptance or a complete user-visible release.

## Inspected baseline

Read feature-ledger D1-D5/D-S1..6 and feature-status JSON D rows. Actual source already implements hold/hands-free, local Whisper, persistent dictionary prompt, cleanup/context, verified insertion and clipboard fallback. No duplicate STT/capture/model runtime was added.

## Implemented / blocked

- **D-S4 implemented core + owned automatic-delivery seam; blocked on parent composition/UI wiring.** New local SQLite text archive defaults off, persists consent in its own store, retains at most 500 entries of 12,000 characters, deletes entries at the exact 14-day boundary. Every operation uses an immediate transaction and persisted monotonic clock watermark. Clear and consent changes rotate generation; old completion handles cannot resurrect cleared text, including across archive instances and disable/re-enable. No raw audio API/schema exists. Secure-delete enabled, nonpooled connections. Text is not encrypted; OS account/disk protections apply. Retention runs on opening and each operation, not while the app is closed; no claim of physical erasure from backups/SSD. Constructor creates an empty metadata DB even when off.
- **D-S6 implemented core + owned per-run snapshot; blocked on one shared factory edit and explicit UI input.** Explicit name/keyterms only, no credentials/history/context scraping. Plain bounded lexical terms, case-insensitive dedup, dictionary precedence, existing 600-char WhisperPrompt path, existing language/model options. A run consumes next-session terms once, snapshots the exact prompt and uses that snapshot for echo rejection. No persistent dictionary mutation. This is lexical filtering, not a general semantic injection security boundary; do not feed raw documents/instructions into this API.
- **D-S2 not implemented as terminal-specific insertion.** Inspection found unsupported terminal controls already fail capture and use clipboard, with an editable draft in the classic panel. Shell flow currently shows a clipboard card, not an editable draft. True terminal detection/strategy and shell editable-draft experience cross owned Agent/shared frontend boundaries. No title-based terminal heuristic or unsafe input shortcut was introduced. Parent should expose the existing draft for unsupported destinations rather than enable blind paste. No auto Enter or shell execution added.
- D1-D5 and D-S1 existing features preserved. D-S3 new STT/cloud capture and D-S5 paywall deliberately not built.

## Exact parent wiring

1. In `apps/windows/OpenClicky.App/TrayApplicationContext.cs`, dictation branch of LocalWhisperSttClient factory near line 99: replace only `WhisperPrompt.FromDictionary(_settings.DictionaryWords ?? [])` with `CurrentDictationPrompt()`. Do not change talk branch/runtime/model selection. This is required BEFORE enabling session-vocabulary input, or decoder and echo guard prompts can differ.
2. Composition root owns one `DictationTranscriptArchive(Path.Combine(appLocalDataDir, "dictation-transcripts.db"))`, calls `AttachDictationArchive(archive)`, and disposes only after pending dictation deliveries finish. Do not reuse any user-history database. Construction is optional until archive UI is available. An unattached service means zero archive behavior.
3. Add default-off archive toggle and render `DictationTranscriptArchive.RetentionExplanation` before enable. Invoke `archive.SetEnabled(true)` only on explicit opt-in; false deletes and revokes outstanding handles. `archive.BeginSession() != null` reflects enabled state (do not cache consent). Clear calls `archive.Clear()`. History calls `archive.Read()`; bind returned final TEXT only to an editable/copy-ready preview. Handle disk/SQLite errors visibly without claiming a save. Run Read on a periodic maintenance timer while enabled if retention must advance during an otherwise idle open app. No transcript logs.
4. Before StartDictation/BeginDictationSession, use `SetNextDictationVocabulary(explicitName, explicitTerms)` for user-entered session vocabulary; name must not come from credentials. Snapshot applies only to this run. Existing LocalWhisperSttClient owns decoder options; no runtime modifications needed. An empty run snapshot must remain empty even if settings later change.
5. Owned automatic DeliverDictationPhraseAsync archives each nonempty finalized delivery, not live partials/audio, using its captured consent token. Cancelled work is skipped; revoked tokens are rejected transactionally. Manual preview/insertion path outside this partial still needs parent wiring if history must cover it; capture token at manual recording start, not at completion. Do not archive clipboard reads, surrounding field text, or provider payloads.
6. For unsupported terminal destination, keep existing capture refusal/focus protections; surface an editable final draft and explicit Copy action in shell. No automatic paste/Enter or terminal commands. Native acceptance remains pending user-approved manual test.

## Verification and exact logs

- `red.log`, `red.exit`: focused tests written before implementation; expected missing-type compile failure, exit 1.
- `green.log`, `green.exit`: focused archive/session vocabulary plus existing DictationFlow/WhisperPrompt tests: **42 passed, 0 failed**, exit 0.
- `build.log`, `build.exit`: `dotnet build OpenClicky.sln -c Release`: **0 warnings, 0 errors**, exit 0.
- Tests use only Guid-named synthetic temp SQLite fixtures and existing fake fields. No user history, microphone, SendInput, model downloads, app startup or provider calls. Package restore is not a model download.
- No UI redesign/visual work; no frontend, global Tray, Settings, projects, LocalWhisperRuntime or TalkOrchestrator changes. No native runtime acceptance claimed.

## Integration cautions

This is a bounded MVP implementation handoff, not an enabled feature. Parent must wire opt-in UI/composition and factory together before presenting D-S4/D-S6 as shipped. Core test evidence does not prove App callbacks or recipient-side insertion. Archive retention is transactional logical deletion, not backup erasure. Current operations are synchronous and bounded; call history/maintenance off the UI thread if rendering latency matters. Disposal must follow delivery quiescence.

## Parent follow-up: cleanup newline formatting
Parent identified that DictationFlow folds cleanup-generated newlines when spoken input lacks them. Not changed: current IDictationField/DictationTarget API does not certify multiline private-paste versus Enter-generating TypeText. Before preserving generated multiline formatting, introduce an explicit safe multiline insertion capability proven at Agent input layer; unsupported/terminal destinations must retain an editable draft without sending input. Context.SingleLine=false alone is not sufficient safety evidence. This remains blocked on shared Agent capability/wiring, not a reason to relax existing protection.

Final App-only --no-restore rebuild after exact empty-prompt snapshot fix: final-app-build.log / final-app-build.exit, exit 0, zero warnings/errors.
