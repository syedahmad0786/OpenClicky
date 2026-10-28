# G browser host implementation

Base: 97e4f9d. Direction: accepted task-scoped GPT6Astra spec; no Claude or paid model calls.

## Delivered
- New native OwnedBrowserWindow, OwnedBrowserTab and OwnedBrowserChromeBridge, canonical Core bridge DTO/strict validator, 15 focused bridge cases and existing canonical policy/store coverage.
- Separate trusted chrome WebView2 above content at 120 logical pixels, 1200x800 initial client size, 720x500 minimum. No frontend/root project/Tray/Program changes.
- Exact browser.html source, per-window random nonce, version, 64 KiB UTF-8 size, request-ID, command and exact payload-shape gates. Duplicate and extra fields rejected. Native serialized commands; sanitized errors. Trusted resource requests restricted to virtual origin; all frames denied.
- Per-workspace canonical profiles. Content messaging and host objects OFF; no content bootstrap/token. Navigation and frame admission reuse canonical policy. Permissions, downloads, popups, external schemes, certificate errors and HTTP-auth prompts denied with state reasons. No coordinator/CDP implementation; all capabilities false.
- Canonical persistence of workspace/tab metadata and admitted current URL. Runtime title/loading/history/errors reflect WebView2 events. Lazy saved-tab activation; no persisted mutation on initial mount. Native keyboard handling for Ctrl+L/T/W/Tab and Alt+Left/Right; ordinary keys left alone.
- OwnedBrowserWindowCheck.Run() is supplied for parent dispatch. It creates a hidden handle only, isolated temporary store/profile, intercepts all content requests before navigation with in-memory HTTPS fixtures, verifies messages/host objects disabled and bootstrap absent. No Show/SendInput or existing accounts/profiles. NOT EXECUTED here.

## Integration API/dependencies
Namespace OpenClicky.App, internal classes (smoke friend assembly already exists). Parent constructs OwnedBrowserWindow(canonicalStore, builtDistDirectory, trustedProfileDirectory), then shows it through approved launch wiring. Parent owns canonical store lifetime; dispose window BEFORE disposing store. Trusted profile must be a dedicated application-owned directory separate from content profiles. No profile import/delete UI.
Frontend must supply browser.html at built dist, matching frozen bridge and browser state. Parent owns Vite entry and Tray launch/Program smoke dispatch. Missing browser.html fails initialization clearly. Ctrl+L currently focuses the first URL/Address/fallback input; frontend should expose input[type=url] or aria-label=Address.

## Verification and exact logs
All paths relative to this report directory: g-browser-host-logs/.
- dotnet test tests/OpenClicky.Core.Tests/OpenClicky.Core.Tests.csproj --filter FullyQualifiedName~OwnedBrowserWindowContractsTests -c Release: exit 1 (RED missing new types), red.log.
- dotnet test tests/OpenClicky.Core.Tests/OpenClicky.Core.Tests.csproj --filter FullyQualifiedName~OwnedBrowser -c Release: exit 0, 53 passed, green.log; repeated final-tests.log exit 0, 53 passed.
- dotnet build apps/windows/OpenClicky.App/OpenClicky.App.csproj -c Release: exit 0, zero warnings/errors, build.log.
- Smoke project Release build first exit 1 (incorrect WinForms controller API), smoke-build.log. Fixed to WinForms KeyDown.
- Smoke project Release build second exit 1 (missing System.IO using), smoke-build-second.log. Fixed.
- dotnet build apps/windows/OpenClicky.App.SecretStore.Smoke/OpenClicky.App.SecretStore.Smoke.csproj -c Release: exit 0, zero warnings/errors, smoke-build-final.log. Includes final app build.

## Acceptance limits / follow-up
- Native fixture not run; no UI shown, network navigation or accounts touched. Compiled fixture is NOT native acceptance. Parent must run it after integration and independently review host security and keyboard/focus behavior with actual frontend.
- Fixture directly exercises isolated content tab and pure source rejection, not full browser.html rendering/ready exchange, all denied-event callbacks, multi-workspace native isolation, keyboard delivery or disposal races. These remain integration acceptance work.
- Canonical store persists IDs/names/tab URLs only; active selection and titles are runtime state, not independently persisted in a duplicate store. On reopening, first workspace is selected, saved tabs await explicit selection.
- Geometry isn't yet clamped to monitor working area. Native keyboard handling compiled, not desktop-tested.
- No independent second-review agent was run. No claim of production or end-user readiness.
- No background worker/process launched by this implementation session remains running. All command executions completed. Quiescent after commit; parent owns subsequent writes/integration.
