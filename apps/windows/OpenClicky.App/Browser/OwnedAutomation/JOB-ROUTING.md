# Parent job route integration

The parent app exposes Settings > Integrations > Browser > Choose job route through the existing chrome.setup action. The native picker persists an explicit owned workspace ID; null remains external Chrome. Create an owned workspace in the normal browser window first, and leave that window open before sending. Isolated --unified-mvp remains manual and AgentControl is not promoted by construction.

CaptureBrowserRoute(JobRun) must execute immediately after JobRun construction at SEND, before queue admission. The immutable weak-key snapshot is read by CreateBrowserSessionAsync, never the active workspace/tab at execution. A missing/closed owned window fails setup rather than falling back to Chrome.

OwnedJobSession.CreateAsync is the tested transport-selection/lifetime implementation used by the parent factory. The factory retains ChromeBridgeSession, PausableBrowserBridge, BrowserApprovalBroker, access snapshot and BrowserStopRegistry. Owned approvals wait for pause but do not take a physical desktop lease. External Chrome keeps its existing approval hook and registration behavior.

The existing job finalizer calls OwnedJobSession.EndAsync, which awaits session.EndAsync then disposes the owned adapter in finally, retrying failed transport cleanup. Connector cleanup also executes when setup or browser cleanup fails. Window disposal revokes native job hosts before store disposal; pending UI dispatch fails rather than hanging on a destroyed window. No UI-thread synchronous wait is added.

Headless tests link the actual OwnedJobSession source, testing external/disconnected selection, explicit owned selection, approval denial, frozen workspace, canceled setup, unavailable host, stop registration release, pause bypass on end and cleanup retry. Native UI rendering and parent runtime end-to-end execution have not been exercised by this work. The earlier native host receipt remains a separate acceptance layer.

Verification: focused headless suite 113 passed, 0 failed/skipped, exit 0. App Release build exit 0, zero warnings/errors. An earlier compile attempt failed for a missing namespace import, corrected before the successful build. No frontend build: this worktree has no node_modules. No native runtime or parent job e2e was run.

[blocked] Queue-boundary ownership correction: the approved JobRun hook attaches the selected route for immediate starts, but Queue() returns before JobRun construction. Before release, QueuedStart must carry an immutable BrowserJobRoute initialized with ReadBrowserRoute() at queue creation; CaptureBrowserRoute(run, queued?.BrowserRoute) must consume it. Record with-expression steering must preserve that property. The parent was asked for this two-line ownership extension. Until applied, queued jobs do not meet SEND-time freezing acceptance; do not advertise that requirement as complete.
