# Unified browser and meeting UI direction

Date: 28 October 2026
Status: Accepted task-scoped GPT6Astra direction. This is not Opus direction.
Scope: Implementation direction only. No code, capture, UI launch, deployment or native acceptance is established by this document.

## Direction and evidence

Apply the explicitly authorized GPT6Astra model override for this task only. The premium-design-direction and ui-ux-pro-max skills were read, along with the measured visual-reference JSON, worktree UI boundary document, actual React shell/theme/settings, native browser bridge, WinForms surfaces and existing work admission code.

The earlier UI boundary document exists in the worktree, not at the supplied original-root path. Its earlier Opus blocker is superseded for this task only.

Freshly supplied reference measurements: ahmadbukhari.com cream #ECE8DF, ink #121210, Schibsted Grotesk; aixcelsolutions.com near-white #F3F4F2, ink #0B0B0C, Geist. These are references, not an instruction to replace OpenClicky's existing themes.

## Canonical reuse and ownership correction

The parent confirmed that existing `apps/windows/OpenClicky.Core/OwnedBrowser/OwnedBrowserPolicy.cs`, `apps/windows/OpenClicky.Core/OwnedBrowser/OwnedBrowserStore.cs` and `apps/windows/OpenClicky.Core/Meetings/MeetingStore.cs` are canonical. Reuse them. Do not add a second browser policy, `OwnedBrowserProfileStore`, duplicate meeting storage, or `IMeetingStore` merely to satisfy the proposed file split. Add an abstraction only if an actual integration need justifies it, not as a parallel implementation. The existing recording, transcription, notes and job-coordination implementations remain authoritative; composition connects them rather than replacing them.

## Architecture

Keep three distinct trust surfaces:

1. Existing transparent, non-activating `ShellSurfaceWindow`: notch, chat, extras and recording indicator.
2. Normal resizable WinForms browser window: trusted React browser chrome above separate native WebView2 content controls. Never embed arbitrary browsing content inside the privileged React shell.
3. Normal resizable WinForms meeting workspace: trusted React library, consent, transcript, notes and retained-media playback.

The existing `VisualWorkspacePanel` supplies useful security patterns, but its current message allowlist is not a generic browser/meeting bridge. Introduce narrow contracts rather than expanding it indiscriminately.

### Browser isolation

- Use per-workspace WebView2 user-data directories, distinct from all trusted-shell profiles. Use stable opaque workspace IDs; never derive paths directly from display names. Reuse canonical OwnedBrowserStore for persistence.
- Untrusted content: `AreHostObjectsAllowed=false`, web messaging disabled, no shell bootstrap token or privileged injected bridge.
- Trusted browser chrome: pinned local origin, bounded validated messages and session-bound authorization.
- Native code owns tabs, profiles, permissions, downloads, popups, navigation and disposal. Page-created windows remain untrusted tabs or are blocked.
- Reuse canonical OwnedBrowserPolicy. Deny external protocols/file navigation by default; explicitly handle approved user actions. Never silently bypass certificate warnings.
- Existing browser extension connection remains separate and accurately labeled. “OpenClicky browser” must not imply Chrome-extension connectivity.
- All agent actions continue through existing `JobAdmission`, `JobRun`, `DesktopLease`, browser gate and stop ownership. No competing job queue.

## Browser layout and interaction

- Standard Windows title bar and taskbar presence. Initial size approximately 1200 by 800 logical pixels, clamped to working area.
- Top: workspace selector and tabs. Next: Back, Forward, Reload/Stop, address field, permissions/downloads.
- Native web content occupies the remaining rectangle. Do not overlay React menus across native content boundaries; reserve native layout space or use deliberate native popup handling.
- Display active workspace persistently. Changing workspace must not carry cookies or grant another workspace access.
- Familiar shortcuts: Ctrl+L, Ctrl+T, Ctrl+W, Ctrl+Tab, Alt+Left/Right. Native host routes commands without hijacking ordinary page input.
- Loading/error/permission states use real host state. Disabled actions include a visible explanation.

## One recording lifecycle

Meeting recording, screen video and audio-only capture are presets of one recording session, not separate engines.

Use a shared RecordingSessionId, source manifest, consent receipt, artifact references and host-owned lifecycle:

`idle -> awaiting-consent -> starting -> recording -> stopping -> stopped`

Processing has an independent state: `not-requested / queued / transcribing / extracting / complete / failed`. Processing failure must never imply capture stopped.

- Show selected window/display, microphone and system-audio scopes before Start.
- State plainly when system audio captures the whole device rather than just the selected meeting.
- Consent binds exact source IDs and processing/retention settings. Source changes require renewed approval.
- An unchecked acknowledgement explains participant notification/permission responsibility; the app must not claim legal consent was independently verified.
- Validate capability and source availability before any recorder process launch.
- Do not expose Pause, per-application audio, live transcript or other capabilities unless actually supported.
- Start is pending until the backend confirms capture. Stop stays pending until process/source teardown is confirmed.
- On ambiguous failure show: “Recording status unknown. Capture may still be running.” Keep Stop/recovery available and prohibit another Start.
- Closing the meeting window does not silently stop capture. Explain that recording continues; notch and tray retain Stop.
- Closing the application requests stop and verifies teardown. Never equate hiding a window, canceling transcription, or receiving a UI acknowledgement with capture termination.

Persistent recording status belongs in the notch and a native tray fallback, surviving React/WebView2 failure. Stop must bypass transcription queues and remain idempotent.

## Meeting workspace

Use one Recordings & meetings library containing local sessions and visibly separate imported Circleback items, backed by the canonical MeetingStore.

- Desktop: approximately 280px library rail; flexible detail pane.
- Header: title, source/provenance, date, capture state, processing location and persistent Stop when active.
- Before capture: source selection and consent.
- After capture: Transcript / Notes tabs, with media player only when playable retained media exists.
- Narrow windows: library/detail navigation with Back, not squeezed parallel panes.
- Transcript rows show source windows, such as “Audio segment 00:30-01:00.” Do not suggest word-level timestamps or identified speakers without supporting data.
- Notes are labeled “Extractive notes”. Every excerpt links to its transcript segment. Empty results say no supported notes were found.
- Do not invent decisions, owners, due dates or action items. Editable user additions are labeled separately.
- Existing Notes should reference/promote the same stored note objects or stable links, not create a second meeting-notes database.

### Circleback

Use a dedicated connection card with disconnected/connected/read-failed states, account identity when confirmed, last successful read and explicit read/import action. Connection requires separate consent. Local recording remains usable without it. Imported content never implies OpenClicky captured the meeting or has playable media. Keep the connector explicitly connected and read-only; do not add write-back or automatic source-account actions.

## Tokens, accessibility and privacy

- Preserve `theme.css`: Segoe UI, dark/light/system behavior, custom accent, 4/8 spacing, existing radii and 120/160/240ms timing. Current brand palettes are references, not a forced restyle.
- Reuse `Group`, `Row`, `Badge`, `PillButton`, `IconButton`, `SearchField` and `LiveRegion`.
- Recording danger styling is semantic, independent of user-selected accent.
- New primary capture controls: 44px targets; dense browser controls may preserve accessible desktop density with adequate spacing.
- Normal text contrast at least 4.5:1; meaningful controls/focus indicators at least 3:1. Visible keyboard focus, modal focus return and no color-only recording state.
- Honor reduced motion. Announce lifecycle changes, not every elapsed-time tick.
- Clearly distinguish stored locally, processed locally and sent to a cloud provider. No silent cloud fallback.
- Cloud transcription needs explicit provider/data approval. Keep transcripts, URLs and device names out of routine diagnostic logs.
- Explain retention/deletion separately for media, transcript and notes. Never describe local storage as encrypted unless implemented.
- No generated imagery is needed.

## Proposed implementation ownership boundaries

Paths below are relative to the worktree. New names are proposals, not claims that modules already exist. Canonical reuse takes precedence over this suggested split. Do not create duplicate contracts or lifecycle implementations where existing modules already provide them.

### Browser backend worker

Reuse:

- `apps/windows/OpenClicky.Core/OwnedBrowser/OwnedBrowserPolicy.cs`
- `apps/windows/OpenClicky.Core/OwnedBrowser/OwnedBrowserStore.cs`
- Existing owned-browser contracts and browser job/gate adapters wherever available.

Proposed native UI/backend boundaries:

- `apps/windows/OpenClicky.App/Browser/OwnedBrowserWindow.cs`
- `apps/windows/OpenClicky.App/Browser/OwnedBrowserTab.cs`
- `apps/windows/OpenClicky.App/Browser/OwnedBrowserChromeBridge.cs`

If a genuinely missing cross-layer contract is needed, place it alongside the canonical Core/OwnedBrowser implementation rather than creating a parallel Core/Browser policy or persistence hierarchy.

### Browser UI worker

- `apps/companion-workspace/browser.html`
- `apps/companion-workspace/src/browser/main.tsx`
- `apps/companion-workspace/src/browser/BrowserApp.tsx`
- `apps/companion-workspace/src/browser/contracts.ts`
- `apps/companion-workspace/src/browser/bridge.ts`
- `apps/companion-workspace/src/browser/browser.css`
- `apps/companion-workspace/src/browser/components/BrowserTabs.tsx`
- `apps/companion-workspace/src/browser/components/NavigationBar.tsx`
- `apps/companion-workspace/src/browser/components/WorkspacePicker.tsx`
- `apps/companion-workspace/src/browser/components/BrowserStatus.tsx`

### Shared recording/meeting composition worker

Reuse canonical `apps/windows/OpenClicky.Core/Meetings/MeetingStore.cs` and existing recording lifecycle, consent, transcription and notes implementations. Do not introduce an unnecessary IMeetingStore or second store.

Proposed composition boundaries:

- `apps/windows/OpenClicky.App/Meetings/MeetingWorkspaceWindow.cs`
- `apps/windows/OpenClicky.App/Meetings/MeetingWorkspaceBridge.cs`
- `apps/windows/OpenClicky.App/Meetings/MeetingComposition.cs`

Compose the separately delivered recorder/transcriber/store adapters here. Do not implement another capture engine or scheduler. If missing contracts are necessary, extend the canonical recording/meeting contract locations with parent coordination rather than duplicating the domain model.

### Meeting UI worker

- `apps/companion-workspace/meetings.html`
- `apps/companion-workspace/src/meetings/main.tsx`
- `apps/companion-workspace/src/meetings/MeetingsApp.tsx`
- `apps/companion-workspace/src/meetings/contracts.ts`
- `apps/companion-workspace/src/meetings/bridge.ts`
- `apps/companion-workspace/src/meetings/meetings.css`
- `apps/companion-workspace/src/meetings/components/MeetingLibrary.tsx`
- `apps/companion-workspace/src/meetings/components/RecordingConsentPanel.tsx`
- `apps/companion-workspace/src/meetings/components/RecordingStatus.tsx`
- `apps/companion-workspace/src/meetings/components/TranscriptPanel.tsx`
- `apps/companion-workspace/src/meetings/components/ExtractiveNotesPanel.tsx`
- `apps/companion-workspace/src/meetings/components/RetainedMediaPlayer.tsx`
- `apps/companion-workspace/src/meetings/components/CirclebackImportPanel.tsx`

### Parent exclusively owns integration

New proposed composition partials:

- `apps/windows/OpenClicky.App/Browser/TrayApplicationContext.OwnedBrowser.cs`
- `apps/windows/OpenClicky.App/Meetings/TrayApplicationContext.Meetings.cs`

Existing shared wiring:

- `apps/windows/OpenClicky.App/TrayApplicationContext.cs`
- `apps/windows/OpenClicky.App/Shell/TrayApplicationContext.Shell.cs`
- `apps/windows/OpenClicky.App/Work/TrayApplicationContext.Work.cs`
- `apps/windows/OpenClicky.Core/Shell/ShellContract.cs`
- `apps/windows/OpenClicky.Core/Shell/ShellController.cs`
- `apps/windows/OpenClicky.Core/Shell/ShellStateBuilder.cs`
- `apps/companion-workspace/src/shell/contract.ts`
- `apps/companion-workspace/src/shell/ShellApp.tsx`
- Existing notch components and settings registrations.
- Shared project/build entries and Vite multi-entry configuration.
- Native persistent recording/tray fallback and existing job-coordinator adapters.

## Implementation sequence and acceptance

1. Freeze matching C#/TypeScript contracts and canonical service ownership before parallel implementation.
2. Implement browser host isolation and meeting composition against existing domain services; keep worker file ownership separate.
3. Build the two React workspaces from existing shell primitives and tokens; parent wires launch entry points, persistent status and shared build entries.
4. Require synthetic lifecycle tests, bridge-isolation tests and keyboard/theme tests first. Verify source consent exactness, duplicate-start rejection, Stop under faults, stale-state rejection, source loss, unsupported capabilities, retained-media absence, and separate Circleback readiness.
5. Perform native acceptance only within separately authorized safe test scope. Source inspection and synthetic fixtures do not establish native capture, account connectivity or end-user acceptance.

The inspected recording incident document still marks recorder acceptance blocked pending structural test isolation and safety review. UI readiness must not erase that backend gate.
