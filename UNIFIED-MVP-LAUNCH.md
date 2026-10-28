# Unified native MVP launch handoff

Owned source: Program.cs, root TrayApplicationContext.cs minimal wiring, Unified/**. No GUI launched by this worker.

## Commands (parent after merging media/settings and packaging Vite)

```
$root = 'D:\OpenClicky\.codex-build\aside-native-mvp-launch-20261028'
$bin = "$root\apps\windows\OpenClicky.App\bin\x64\Release\net8.0-windows10.0.19041.0"
# Build frontend with parent's existing Vite workflow, copy dist CONTENTS into $bin\companion-workspace.
# Required browser.html and meetings.html plus assets; no ffmpeg binary copy.
$p = Start-Process "$bin\OpenClicky.App.exe" '--unified-mvp-smoke' -Wait -PassThru
$p.ExitCode; Get-Content "$bin\unified-smoke.log"
# Parent only, after desktop safety:
Start-Process "$bin\OpenClicky.App.exe" '--unified-mvp'
```

CLI exit 0 ordinary confirmed shutdown, 1 startup failure, 2 isolated instance already running. Unknown capture refuses ordinary exit and keeps Stop available. Isolated persistent local profile: %LOCALAPPDATA%\OpenClicky-Unified-MVP. Real normal tray uses %LOCALAPPDATA%\OpenClicky\UnifiedWorkspace. No credentials imported, no hooks/routines/providers started by isolated context. A single borrowed LocalWhisperRuntime; no downloads/cloud fallback. Existing file is size-selected and SHA256 verified by canonical runtime before inference.

Persistent tray capture state and Stop remain even when meetings window hides or renderer fails. Source enumeration only explicit tray refresh, never constructor or state snapshot. Exact endpoint IDs + screen rectangles hashed deterministically. Real WASAPI Create only via consent-checked MeetingComposition.StartAsync.

## Parent merge seams (mandatory)
- Media owner adds final optional `Action? refreshSources = null` to MeetingComposition ctor; add `, RefreshSources` at UnifiedWorkspaceServices `new MeetingComposition(... factory, transcription)` after merging it. This connects native UI Refresh Sources; tray refresh already works.
- Settings owner adds `SetDictationVocabularyReady()`: call after InitializeUnifiedWorkspace in root tray once merged. Dictation factory already passes CurrentDictationPrompt only for dictation.
- Archive stays process-lifetime intentionally: no disposal race with pending append; settings owner confirms no held pooled resources. Do not dispose under pending deliveries.
- Owned browser agent routing is deliberately NOT activated; capability remains false. G README exact route: after window.InitializeAsync, CreateAutomationHost per job, freeze workspace with BrowserTaskIdentity/access at SEND, use OwnedBrowserAutomationBridge in existing PausableBrowserBridge / BrowserApprovalBroker / ChromeBridgeSession + stop registry. Await session.EndAsync then bridge.DisposeAsync in job finalizer before window/store. Work/Talk ownership excluded this patch.

## Evidence and limitations
- One Release solution build succeeded (unified-release-build.log; 0 errors, 1 warning before subsequent exit-gate correction).
- Built binary --unified-mvp-smoke PASS, exit 0: constructor/state never enumerate, explicit refresh once, stable empty-source hash, idle shutdown, borrowed runtime remains alive. No forms/Show/hardware/input/model/provider.
- Final async root-exit correction and English model language correction landed after that build. Parent must compile final merged revision before launch. Earlier build is NOT final merged acceptance.
- Source is composition, not native acceptance: parent owns visual launches, recordings, crash/unknown-stop verification, source menu UX and browser agent acceptance.
- Desktop status native tray only; frontend restyling not performed.
