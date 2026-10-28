# E-S9 talk/voice routine tool ingress

Implemented against worktree containing d3cdc8c. No additional parent wiring required for the existing talk/voice action path.

## Exact protocol and call points

Existing protocol is silent TalkActionParser action tags, NOT the desktop AgentOrchestrator JSON plan loop. Added `[ROUTINE:{"tool":"routine_status"}]` and exact tool names `routine_status`, `routine_update`, `routine_pause`, `routine_resume`, `routine_delete`.

- Status optionally takes `id`; mutation requires exact GUID-N `id`.
- Update requires `timing` object: `cadence` daily/weekly/interval, integer `minuteOfDay`, `weekdayMask`, `intervalMinutes`. Same RoutineChanges/ RoutineSchedule validation as confirmation backend. Other tools reject non-null timing.
- Unknown/duplicate fields and tools rejected. Payload maximum 1024 characters, JSON depth 4; existing three-actions-per-reply cap preserved. Status output projects only schedule fields and returns at most 20 records with explicit truncated flag. No job prompts/files/outcome strings exposed.
- Actual chain: TalkOrchestrator's existing TalkActionParser.Parse -> existing ActionsRequested event -> WireTalkActions (already called by Shell initialization) -> existing `_uiContext.Post` -> RunTalkActionsAsync -> RoutineToolIngress.Dispatch -> `RoutineStatus(id?)` / `OfferRoutineChange(id, change, timing)`.
- Dispatch validates request before host read, then validates existing record before proposal callback. Missing IDs fail without proposal. Callback returns before status `awaiting_confirmation` is emitted. No Apply/Confirm or run_now entry point is exposed.
- Status/results are displayed through the existing TalkActionNotice host response, not fed back into an iterative model tool-result loop. IDs are never fuzzy matched or invented. This does not claim desktop AgentOrchestrator/MCP routine tools, which would require separate ownership/wiring.
- Read-only status and confirmation-only proposals are handled before ordinary desktop action policy, in every access mode. This mirrors existing routine creation proposals: no mode can bypass the native confirmation gate.
- Existing create routine/job blocks, user steering, card confirmation/discard and scheduler were not modified.

## Evidence

Tests serialize model JSON into the actual ROUTINE tag, parse it with TalkActionParser, dispatch its accepted payload through the production RoutineToolIngress, and assert exact validated callback ID/change plus awaiting_confirmation for update/pause/resume/delete. Fake status/proposal callbacks only. Invalid ID, invalid timing, unknown field/tool, missing stored ID and bounded status are covered. Existing TalkAction/RoutineChanges/RoutineRequests focused regressions included.

- 01-red.log: EXIT=1, expected missing RoutineToolIngress compilation errors before implementation.
- 02-focused.log: EXIT=0, 87 passed, 0 failed, 0 skipped.
- 03-app-build.log: EXIT=0, one Release App build, 0 warnings/errors.

Actual dotnet exit codes appended explicitly; PowerShell wrapper success is not substituted for these codes. No full suite, providers, jobs, microphones, voice sessions, native UI, actual user DB or deployment. Existing database tests use temporary fixtures. Native voice-to-card rendering and confirmation acceptance remain pending; these tests establish serialized parser-to-validated-proposal callback behavior, not native UI acceptance.

## Ownership / handoff

Changed only TalkActions App partial, existing Core TalkActionParser, new Core Talk/RoutineToolIngress helper, CompanionPrompts descriptions, focused tests and this report/log directory. No Work partial/WorkStore/shared settings/Browser/Meetings/Dictation/root App Program/root Tray edits. All commands were blocking and completed; no agents or background workers spawned. Quiescent at handoff.
