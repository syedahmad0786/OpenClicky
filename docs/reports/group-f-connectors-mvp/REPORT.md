# Group F connector MVP (base 97e4f9d)

## Delivered
- F-S3: revision-guarded EditCustom on existing registry. Preserves key/Added date/native secret store; metadata-only edit preserves credentials. Address/command/argument rebind requires explicit discard, deletes credentials and clears signed-in state. No provider call on Save. Removed/recreated/stale row edits refused. Old sign-in refresh callbacks cannot overwrite a new revision; row-snapshot secret reads refuse concurrent rebind.
- F-S5: bounded single-line description from actual verified tool names; no descriptions, inferred permissions or model call. Invalid/control-character names filtered. Optional ConnectorView capabilityDescription.
- F-S2 partial: existing user-authored display name and optional account/organization label editable; explicitly presented as user labels, never verified provider identity. No avatar or inferred organization flag.
- Native themed editor uses existing AppTheme. No shared frontend, Settings routing, provider code, meeting store, managed catalog or credential store changed.

## Parent wiring required (not native acceptance)
1. Add `connector.edit` to shared settings action allowlist and existing Settings.cs switch that calls ConnectorAction(action,arg).
2. Existing custom connector panel Edit button dispatches settings.action with action `connector.edit`, arg equal to connector key. Native editor binds since+revision itself; secret values never read into controls.
3. Render optional `capabilityDescription` below row; retain optional label as user label. New `revision` is numeric. Catalog rows except bring-your-own Composio are not editable.
4. No Circleback implementation added: existing Providers/Circleback stays canonical; configuration/read consent integration still belongs to composition.

## API
`ConnectorRegistry.EditCustom(expectedRow, displayName, label, endpoint:null, command:null, arguments:null, discardCredentials:false)`.
Null binding fields preserve configuration; explicit changed binding requires discardCredentials=true. Labels null clear. Endpoint policy is existing HTTPS/loopback rule; command/args use ConnectorFields validators. No auth mode/account change UI; reconnect separately. Metadata-only editing is not provider identity confirmation.

## Validation
Focused tests use only temp SQLite and fake secret stores, no endpoint calls. Commands and logs colocated. Initial `--no-restore` attempt produced no tests and is NOT counted. Red compilation failed missing partial declaration exit 1; follow-up failed missing Settings namespace exit 1, then corrected. First 23-test run exit 0. Initial App build failed because the new snapshot-read overload was added during compilation; final build rerun required, not accepted from initial build. No native UI launch or screenshot evidence; no full suite repeated. Parent owns one integrated pass.

## Limits
Shared panel wiring remains parent-owned; native editor is unreachable until route/button wired. Empty replacement argument box preserves arguments; clearing all arguments is available through direct API with empty string but not native editor. Changed connectors are not automatically tested by Save; explicit Test/sign-in remains separate. Normal existing job admission behavior remains unchanged. Cross-process SQLite/credential-store atomicity is not claimed (existing singleton registry assumption); process-crash between credential update and DB commit remains a general native-store/DB transaction limitation.

Final focused run: 23 passed, 0 failed, exit 0. Final App Release build: 0 warnings, 0 errors, exit 0. Exact commands: dotnet test tests/OpenClicky.Core.Tests/OpenClicky.Core.Tests.csproj --filter 'FullyQualifiedName~ConnectorEditTests|FullyQualifiedName~ConnectorRegistryTests|FullyQualifiedName~ConnectorStatusRulesTests'; dotnet build apps/windows/OpenClicky.App/OpenClicky.App.csproj -c Release --no-restore. Logs: connector-green.log, connector-build.log. Worker is quiescent after commit; no background workers or tabs opened.
