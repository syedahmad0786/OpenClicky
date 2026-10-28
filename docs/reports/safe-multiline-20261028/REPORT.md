# Safe multiline dictation implementation

## Delivered
- Cleanup-generated lists, paragraphs and email line breaks survive fitting unless the field is positively identified as single-line.
- Explicit ISafeMultilineDictationField capability is implemented by the actual App/Dictation UiaDictationField adapter. Context.SingleLine=false is not certification.
- Native path: captured Win32 Edit HWND, matching process/focus/runtime identity, ES_MULTILINE, enabled non-password control and writable UIA ValuePattern. Nonempty values additionally require exact UIA TextPattern document/selection agreement. Unknown providers, rich editors and terminal processes are not certified.
- The pre-cleanup value and selection are revalidated twice before a bound ValuePattern.SetValue. Whole resulting value and destination are read back. No Enter, TypeText, clipboard paste, focus restoration or keyboard fallback is available in this path. Direct legacy DictationTarget.InsertAsync rejects CR/LF as defense in depth.
- Existing context reading and UIA/readback machinery reused. Existing private ClipboardPaste was inspected: its caller can fall back to per-character input, so it is not suitable for this capability.
- Rejected/unverified formatted text remains in the delivery/fallback and editable home dictation transcript, including clipboard failure. Existing archive/settings behavior is not changed.

## Verification, exact logs
All logs are in this report directory; each ends with its process exit code.
- 01-red.log: focused TDD compile-red, exit 1 (missing API).
- 02-focused.log: first focused green, 25 passed, exit 0.
- 03-focused.log: expanded flow/value-write receipts, 28 passed, exit 0.
- 04-policy.log: terminal process exclusions, 4 passed, exit 0.
- 05-build.log: single `dotnet build OpenClicky.sln -c Release --verbosity minimal`, exit 0, zero warnings/errors.
- 06-policy-final.log: final production terminal predicate extraction wired to tested helper, 4 passed, exit 0. This small equivalent refactor occurred after the solution build; its Agent dependency was recompiled by this focused test. No second solution build.

Fake receipts cover exact formatted email/list delivery, zero legacy input for formatted text, zero value writes on uncertified/stale/focus-changed destinations (including change on the second read), selected-value replacement, and failed readback retaining an unverified outcome. Tests do not execute UIA, SendInput, clipboard writes, devices, apps, providers or models. Terminal classifier tests exercise pure process-name rejection; they are not native terminal acceptance tests.

## Remaining native acceptance and limitations
- Not exercised against a real native control. Before claiming user acceptance: test empty and nonempty native multiline Edit controls, selection replacement, focus/value change during cleanup, protected/terminal/unknown controls and clipboard-unavailable editable recovery.
- Win32 Edit only is deliberate. Modern Notepad/RichEdit/browser editors may remain draft-only; their native provider semantics have not been certified. No claim of universal Wispr parity.
- UIA calls and the final focus-check/write pair are not atomic OS transactions. A bound-element value write prevents redirected keystrokes, but adversarial/custom UIA providers are outside this certification. Title deny lists and process-name exclusions are not security boundaries.
- Context capture for certification is synchronous UIA; an unresponsive provider can delay that call. Existing timed context reader remains for noncertified fields.
- The existing single-line path remains legacy insertion, and existing fallback callback may copy text at runtime. Neither was exercised against the desktop.
- Session model could not be changed through the available interface; no GPT6Astra routing claim.

## Scope and baseline
Initial HEAD aa5ace9. The literal D167bb4f did not resolve; 167bb4f exists but is not an ancestor of initial HEAD. Its archive/session vocabulary integration was already present in the inspected source and was left unchanged. No cherry-pick or history rewrite was attempted.
Only Core/Dictation, Agent dictation insertion/context, App/Dictation adapter/delivery fallback, matching tests and this report were edited. No root Tray, Program, LocalWhisperRuntime, CompanionPrompts, shared settings, Meetings or Browser edits. No child agents or review loops. All commands finished; no background task left running. Ready for the user's MVP-first integrated review, not native acceptance/deployment.
