using OpenClicky.Core.Browser;
namespace OpenClicky.App;
internal sealed partial class UnifiedWorkspaceServices
{
    internal async Task<IOwnedBrowserAutomationHost> CreateJobBrowserHostAsync(string workspace, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (shutdownConfirmed || !BrowserStore.List().Any(w => w.Id == workspace)) throw new InvalidOperationException("Owned browser workspace unavailable.");
        if (browser is null || browser.IsDisposed) throw new InvalidOperationException("Open the OpenClicky browser before sending an owned-browser job.");
        var window = browser;
        await window.InitializeAsync();
        token.ThrowIfCancellationRequested();
        if (shutdownConfirmed || window.IsDisposed || !ReferenceEquals(browser, window)) throw new InvalidOperationException("Owned browser closed during setup.");
        return window.CreateAutomationHost();
    }
}
