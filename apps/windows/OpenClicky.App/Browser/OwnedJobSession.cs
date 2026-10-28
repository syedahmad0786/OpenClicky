using OpenClicky.Core;
using OpenClicky.Core.Browser;
using OpenClicky.Providers;
namespace OpenClicky.App;
internal sealed class OwnedJobSession : IAsyncDisposable
{
    internal ChromeBridgeSession? Session { get; }
    private readonly OwnedBrowserAutomationBridge? owned;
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
        catch { await adapter.DisposeAsync().ConfigureAwait(false); throw; }
    }
    internal async Task EndAsync(bool tidy)
    {
        try { if (Session is not null) await Session.EndAsync(tidy, CancellationToken.None).ConfigureAwait(false); }
        finally { await DisposeAsync().ConfigureAwait(false); }
    }
    public async ValueTask DisposeAsync() { if (owned is not null) await owned.DisposeAsync().ConfigureAwait(false); }
}
