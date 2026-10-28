# Shared settings usable MVP integration

Owned integration only. Existing AppTheme and task-approved GPT6Astra direction used; no second archive, speech runtime, provider calls, microphone, UI Show execution, input injection, or user database tests.

- F: connector.edit allowlist -> settings handler -> canonical ConnectorAction/ShowConnectorEditor. Edit only custom/Composio non-vault rows. Optional capabilityDescription/revision accepted by strict connector schema. Verified tools and user-label provenance shown.
- P: integer 1/3/5 patch validation, SettingsProactive default 1, both builder construction paths normalize invalid values, backward-compatible optional wire field and panel fallback 1, numeric selector and local-time slots. Does not enable Suggestions.
- D: Voice and Shortcuts open one themed native DictationToolsDialog. Explicit open lazily constructs/attaches canonical archive at LocalApplicationData/OpenClicky/dictation-transcripts.db. Default-off consent, history timestamps, editable/copy-ready text, refresh, Clear, disable/revoke, visible storage errors and retention/no-encryption disclosure. No transcript logging. Next-session name/terms invoke existing SetNextDictationVocabulary only by explicit apply. No auto recording or input.

## Cross-owner callpoint (required)
After merging native bootstrap's CurrentDictationPrompt factory switch, call `SetDictationVocabularyReady()` on the context. Until then vocabulary controls deliberately remain disabled with explanation. Parent confirmed it owns this final one-line call. Native bootstrap owns archive lifetime; coordinate process-lifetime retention rather than disposing while a canonical delivery could still append. This branch neither disposes nor starts another service.

## Scope limits
Archive remains unattached until explicit user open after each app launch. Maintenance occurs on archive operations/open, not a new background timer. Existing automatic delivery is canonical; manual legacy preview path is not newly archived. Native dialog runtime/visual acceptance not performed by request. Source routing checks are not native execution proof.

## Commands and receipts
All logs and exact exit files are adjacent. Initial core run: 120 passed, 1 stale metadata-shape assertion failed; updated expected public revision/capability fields only. Corrected focused run: 121 passed, exit 0.
Initial App --no-restore failed missing assets (exit 1); actual restored Release App build succeeded, zero warnings/errors, exit 0.
Initial frontend attempts failed missing vitest/tsc (exit 1 each); frozen-lockfile install restored dependencies. Actual tests/build recorded separately as *-installed.log/.exit. No full suite or solution build run.

Exact verification commands:
- dotnet test tests/OpenClicky.Core.Tests/OpenClicky.Core.Tests.csproj --filter 'FullyQualifiedName~SharedSettingsMvpTests|FullyQualifiedName~SettingsPatchTests|FullyQualifiedName~ShellSettingsBuilderTests|FullyQualifiedName~ShellControllerTests' (corrected run adds --no-restore)
- dotnet build apps/windows/OpenClicky.App/OpenClicky.App.csproj -c Release (initial attempt added --no-restore and failed missing assets)
- From apps/companion-workspace: pnpm install --frozen-lockfile
- pnpm exec vitest run src/shell/settings/proactivePage.test.tsx src/shell/settings/integrations.test.tsx src/shell/settings/voicePages.test.tsx
- pnpm build

Actual installed frontend focused run: 53 passed across 3 files, exit 0. Includes render/action tests for custom Edit, Voice/Shortcuts dictation tools, cadence, and a source-only native routing/one-service check. Installed frontend build first found missing TS action enum members and test-section typing (exit 2); both corrected, final build receipt is frontend-build-final.log/.exit. This is a targeted build correction, not a repeated full suite.

Final frontend receipt: TypeScript and Vite production output completed successfully (20.80s); pnpm build returned 3 because the trailing nested pnpm build:server invocation reported "The system cannot find the path specified." No clean whole-package exit is claimed. Executed the remaining exact server command directly: `pnpm exec tsx server/build.ts`, exit 0 (only Node deprecation warning). All requested build stages therefore completed, with the package-wrapper exit preserved honestly. Generated tracked tsbuildinfo restored, not committed.

Final remaining callpoint: parent adds SetDictationVocabularyReady after native factory merge. No app/native UI launched. No open tabs or active background workers after verification. Worker quiescent after commit.
