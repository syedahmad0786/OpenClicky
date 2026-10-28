using OpenClicky.Core;
using OpenClicky.Core.Browser;
using OpenClicky.Providers;
namespace OpenClicky.App;
internal sealed class OwnedJobSession : IAsyncDisposable
{
    internal ChromeBridgeSession? Session { get; }
    private readonly OwnedBrowserAutomationBridge? owned;
    private readonly object endGate = new();
    private Task? ending;
    private readonly TaskCompletionSource ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task Ended => ended.Task;
    private OwnedJobSession(ChromeBridgeSession? session, OwnedBrowserAutomationBridge? adapter) { Session = session; owned = adapter; }
    internal static async Task<OwnedJobSession> CreateAsync(BrowserJobRoute route, IBrowserBridge? external,
        Func<CancellationToken, Task<IOwnedBrowserAutomationHost>> host, Func<IBrowserBridge, ChromeBridgeSession> session,
        BrowserTaskIdentity identity, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!route.IsOwned) return new(external is null ? null : session(external), null);
        var native = await host(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var adapter = new OwnedBrowserAutomationBridge(native, identity.Task, identity.Owner, route.WorkspaceId!);
        try { return new(session(adapter), adapter); }
        catch (Exception setupFailure)
        {
            try { await adapter.DisposeAsync().ConfigureAwait(false); }
            catch (Exception cleanupFailure) { throw new CleanupUnknownException(setupFailure, cleanupFailure); }
            throw;
        }
    }
    // Every caller shares the same in-flight end. A failed cleanup may be explicitly retried.
    internal Task EndAsync(bool tidy)
    {
        lock (endGate)
        {
            if (ending is null || ending.IsFaulted || ending.IsCanceled) ending = EndCoreAsync(tidy);
            return ending;
        }
    }
    private async Task EndCoreAsync(bool tidy)
    {
        try { if (Session is not null) await Session.EndAsync(tidy, CancellationToken.None).ConfigureAwait(false); }
        finally { if (owned is not null) await owned.DisposeAsync().ConfigureAwait(false); }
        ended.TrySetResult();
    }
    public ValueTask DisposeAsync() => new(EndAsync(false));
    internal sealed class CleanupUnknownException(Exception setup, Exception cleanup) : AggregateException("Owned browser setup cleanup is unconfirmed.", setup, cleanup);

    /// <summary>Lifetime bookkeeping only, not job admission or a scheduler. Enrolls setup before it starts.</summary>
    internal sealed class ActiveSet
    {
        private readonly object gate = new();
        private readonly HashSet<Task<OwnedJobSession>> active = new();
        private bool closing;
        internal int Count { get { lock (gate) return active.Count; } }
        internal async Task<OwnedJobSession> TrackAsync(Func<Task<OwnedJobSession>> create)
        {
            var ready = new TaskCompletionSource<OwnedJobSession>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (gate)
            {
                if (closing) throw new InvalidOperationException("Owned browser shutdown is pending.");
                active.Add(ready.Task);
            }
            try
            {
                var session = await create().ConfigureAwait(false);
                ready.TrySetResult(session);
                _ = RemoveWhenEndedAsync(ready.Task, session);
                return session;
            }
            catch (Exception e)
            {
                // Failed setup normally cleaned itself before returning. Unknown cleanup must block disposal.
                if (e is not CleanupUnknownException) { lock (gate) active.Remove(ready.Task); }
                ready.TrySetException(e);
                _ = ready.Task.Exception; // observe even when no drain had captured this task
                throw;
            }
        }
        private async Task RemoveWhenEndedAsync(Task<OwnedJobSession> key, OwnedJobSession session)
        {
            await session.Ended.ConfigureAwait(false);
            lock (gate) active.Remove(key);
        }
        internal void BlockNewSessions() { lock (gate) closing = true; }
        internal async Task<bool> DrainAsync(TimeSpan timeout)
        {
            Task<OwnedJobSession>[] pending;
            lock (gate) { closing = true; pending = active.ToArray(); }
            var drain = Task.WhenAll(pending.Select(EndOneAsync));
            try { await drain.WaitAsync(timeout).ConfigureAwait(false); return true; }
            catch { _ = ObserveAsync(drain); return false; }
        }
        private static async Task EndOneAsync(Task<OwnedJobSession> pending)
        {
            OwnedJobSession session;
            try { session = await pending.ConfigureAwait(false); }
            catch (CleanupUnknownException) { throw; }
            catch { return; } // safe setup failure, already cleaned and removed
            await session.EndAsync(false).ConfigureAwait(false);
        }
        private static async Task ObserveAsync(Task task) { try { await task.ConfigureAwait(false); } catch { } }
    }
}
