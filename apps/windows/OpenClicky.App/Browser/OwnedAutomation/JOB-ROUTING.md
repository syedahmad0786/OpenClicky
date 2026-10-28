# Parent job route integration

The parent app exposes Settings > Integrations > Browser > Choose job route through the existing chrome.setup action. The native picker persists an explicit owned workspace ID; null remains external Chrome. Create an owned workspace in the normal browser window first, and leave that window open before sending. Isolated --unified-mvp remains manual and AgentControl is not promoted by construction.

QueuedStart captures ReadBrowserRoute() at queue construction. Record-copy steering preserves the route. CaptureBrowserRoute(run, queued?.BrowserRoute) attaches that frozen route after JobRun construction, or snapshots the immediate SEND route. The immutable weak-key snapshot is read by CreateBrowserSessionAsync, never the active workspace/tab at execution. A missing/closed owned window fails setup rather than falling back to Chrome.

OwnedJobSession.CreateAsync is the tested transport-selection/lifetime implementation used by the parent factory. The factory retains ChromeBridgeSession, PausableBrowserBridge, BrowserApprovalBroker, access snapshot and BrowserStopRegistry. Owned approvals wait for pause but do not take a physical desktop lease. External Chrome keeps its existing approval hook and registration behavior.

The existing job finalizer calls OwnedJobSession.EndAsync, which awaits session.EndAsync then disposes the owned adapter in finally, retrying failed transport cleanup. Connector cleanup also executes when setup or browser cleanup fails. Window disposal revokes native job hosts before store disposal; pending UI dispatch fails rather than hanging on a destroyed window. No UI-thread synchronous wait is added.

Headless tests link the actual OwnedJobSession source, testing external/disconnected selection, explicit owned selection, approval denial, frozen workspace, canceled setup, unavailable host, stop registration release, pause bypass on end and cleanup retry. Native UI rendering and parent runtime end-to-end execution have not been exercised by this work. The earlier native host receipt remains a separate acceptance layer.

Verification: focused headless suite 114 passed, 0 failed/skipped, exit 0. App Release build exit 0, zero warnings/errors. An earlier compile attempt failed for a missing namespace import, corrected before the successful build. No frontend build: this worktree has no node_modules. No native runtime or parent job e2e was run.

Queue/steering source-boundary regression assertions also pass. These assert the real queue record initializer, with-copy steering and run attachment, alongside executed fake-host factory tests; no live parent queue journey is claimed.

## Shutdown lifetime follow-up

The parent shutdown now blocks new owned session setups, cancels the existing application/job tokens, and awaits a 15-second bounded active-owned-session drain **before** disposing native windows or the canonical store. ActiveSet is lifetime bookkeeping only: it does not admit, schedule or execute jobs. Setup is enrolled before it begins, so shutdown cannot miss an adapter created while it is taking its snapshot.

Job finalizers and shutdown share the same in-flight EndAsync task. That task runs ChromeBridgeSession.EndAsync then owned adapter disposal. Failed cleanup remains tracked and can be retried; completed cleanup removes its entry. Setup cleanup failures explicitly marked unknown remain blocking. A timeout is not termination: exit is refused, a toast explains the pending cleanup, the window/store remain alive, and late cleanup is observed. Retrying Exit may finish after cleanup succeeds. Once shutdown starts, new owned sessions stay blocked, including after a timeout.

UI-posted host initialization is no longer abandoned by WaitAsync(token). Its callback must finish before setup is considered drained; stuck initialization therefore refuses shutdown at the bounded drain instead of permitting premature native disposal. Cancellation immediately after host creation but before adapter construction creates no tabs or stop lease: the native host is only weakly listed by its window, tabs require approved OpenAsync, and registration occurs later in the session constructor path.

Follow-up verification: 120 focused headless tests passed, exit 0. App Release build passed with zero warnings/errors, exit 0. Added executing fixtures for concurrent finalizer/drain cleanup, timeout retention and admission closure, setup already in flight, cleanup retry, canceled setup, and unknown setup cleanup; source assertions cover parent disposal ordering and non-abandonment of native initialization. Full logs are job-route-shutdown-tests.log and job-route-shutdown-build.log. No native WebView/window execution, provider requests or hardware actions were performed. Native UI shutdown behavior still requires the parent's separately bounded acceptance.
