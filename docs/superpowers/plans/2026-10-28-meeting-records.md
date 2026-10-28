# Meeting records revised public contract

Review fixes, 28 October 2026. Supersedes the initial unrestricted upsert API.

## Exact integration changes
Namespace OpenClicky.Core.Meetings. Existing constructor arguments remain in order; MeetingSession appends `long revision = 0, MeetingOrigin origin = MeetingOrigin.Local`. New read-only `long Revision`, `MeetingOrigin Origin`; enum MeetingOrigin { Local, Imported }. `MeetingSession Complete()` transitions Recording to Completed. Existing StartRecording, ExtractNotes and snapshot DeleteSource preserve revision and origin.

`MeetingSession MeetingStore.Create(MeetingSession session)` requires Revision 0 and an ID never used/deleted; returns revision 1.
`MeetingSession MeetingStore.Update(MeetingSession session)` requires matching positive persisted revision; returns revision + 1.
`MeetingSession MeetingStore.Save(MeetingSession session)` dispatches Create at revision 0, otherwise Update. **Caller must retain the returned snapshot**. Inputs are never mutated. Stale or deleted writes throw InvalidOperationException; no retry using revision zero.
`MeetingSession MeetingStore.DeleteSource(string id, string segmentId, long expectedRevision)` reads, checks revision, removes segment plus linked notes, increments revision and commits in one SQLite transaction. Missing segment is a revision-incrementing no-op; missing record/stale revision throws InvalidOperationException. Prefer this over read/modify/save for source deletion.
Existing Get/Search/Delete/PurgeExpired signatures unchanged. Delete reserves even an absent ID; returns whether a row existed. Delete and PurgeExpired transactionally retain ID-only tombstones forever. A fresh genuinely new session needs a new ID. Tombstones contain no title/transcript. Record revisions prevent stale source resurrection after DeleteSource; tombstones prevent stale recreation after record deletion/purge. This is optimistic application consistency, not a defense against direct database tampering.

## Lifecycle
Local Draft has no consent. Local Recording/Completed require caller-attested consent. Persisted transitions allow unchanged state, Draft -> Recording, Recording -> Completed; never backwards or Draft -> Completed. CreatedAt, Origin and established Consent are immutable across updates. Imported records must be Completed with null Consent: imported data never fabricates local recording consent. New imports use `state: MeetingState.Completed, origin: MeetingOrigin.Imported`. Local completed snapshots may be created with explicit consent, but that is attestation, not proof capture ran. Existing rows gain revision 1 via transactional schema migration. Historical invalid lifecycle/over-budget rows fail closed during decode, not silently reclassified.

## Budgets and export
`MeetingSession.MaxAggregateTextCharacters = 256000`: title + consent source description + every segment/note text, counted incrementally before adding items. Existing per-field 16000 text, 500 title, 2000 consent, 100 ID, 10000 item caps remain. Notes count their duplicated text. Control characters except tab/CR/LF rejected. Invalid input throws ArgumentException.
`MeetingStore.MaxSerializedBytes = 2000000`: bounded UTF-8 serialization stream rejects before commit, preserves prior row. `MaxSearchBytes = 4000000`: total encoded payload materialized per Search, in addition to 1..100 result count; returns ID-ordered prefix when byte budget reached. No continuation token yet; callers must not call a partial prefix a complete catalog. SQL search still scans matching title/transcript content; CPU/database size is not capped. Get checks stored byte length before managed text materialization.
`MeetingExport.MaxExportBytes = 4000000`: JSON uses bounded UTF-8 stream; Markdown counts UTF-8 lines before appending. Both return strings only. Markdown escapes original syntax and encodes HTML special characters without processing generated entities; preserves Unicode surrogate pairs, normalizes CR/LF to visible line breaks. JSON retains original source text. Generated IDs/anchors are validated ASCII. No inferred speakers/decisions/owners/due dates.

## Scope
No UI, capture, provider/account, personal data or hardware activity. No secure deletion of WAL/backups/exports, encryption guarantee, automatic retention scheduling, global database/tombstone quota or query-time quota. Parent owns caller wiring, migrations policy for historical rejected records, independent review and release.
