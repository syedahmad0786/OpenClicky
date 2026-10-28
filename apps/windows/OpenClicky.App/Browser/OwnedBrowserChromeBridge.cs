using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using OpenClicky.Core.OwnedBrowser;
namespace OpenClicky.App;

internal sealed class OwnedBrowserChromeBridge : IDisposable
{
    internal readonly WebView2 View = new() { Dock = DockStyle.Fill };
    private readonly string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly Func<OwnedBrowserCommand, Task> dispatch;
    private readonly SemaphoreSlim ordering = new(1, 1);
    private bool disposed, zoomResetQueued;
    internal OwnedBrowserChromeBridge(Func<OwnedBrowserCommand, Task> dispatch) => this.dispatch = dispatch;
    internal async Task InitializeAsync(string dist, string profile)
    {
        if (!File.Exists(Path.Combine(dist, "browser.html"))) throw new InvalidOperationException("Browser frontend is not built.");
        var env = await CoreWebView2Environment.CreateAsync(null, profile);
        if (disposed) return;
        await View.EnsureCoreWebView2Async(env);
        if (disposed) return;
        var core = View.CoreWebView2;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDefaultScriptDialogsEnabled = false;
        // This is application chrome with a fixed logical-height contract, not a web page.
        // Untrusted content WebViews retain their independent zoom behavior.
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsPinchZoomEnabled = false;
        View.ZoomFactorChanged += ResetTrustedZoom;
        View.ZoomFactor = 1;
        core.SetVirtualHostNameToFolderMapping(OwnedBrowserWindowContracts.Host, Path.GetFullPath(dist), CoreWebView2HostResourceAccessKind.DenyCors);
        core.NavigationStarting += (_, e) => e.Cancel = e.Uri != OwnedBrowserWindowContracts.Entry;
        core.FrameNavigationStarting += (_, e) => e.Cancel = true;
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.DownloadStarting += (_, e) => { e.Cancel = true; e.Handled = true; };
        core.PermissionRequested += (_, e) => { e.State = CoreWebView2PermissionState.Deny; e.SavesInProfile = false; };
        core.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) => {
            if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != OwnedBrowserWindowContracts.Host || !uri.IsDefaultPort || uri.UserInfo.Length != 0)
                e.Response = env.CreateWebResourceResponse(new MemoryStream(), 403, "Blocked", "Content-Type: text/plain");
        };
        await core.AddScriptToExecuteOnDocumentCreatedAsync("window.__OPENCLICKY_WINDOW__ = " + JsonSerializer.Serialize(new { version = 1, kind = "browser", nonce }) + ";");
        if (disposed) return;
        core.WebMessageReceived += Receive;
        core.Navigate(OwnedBrowserWindowContracts.Entry);
    }
    private async void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        OwnedBrowserCommand command;
        try { command = OwnedBrowserWindowContracts.Parse(e.Source, e.WebMessageAsJson, nonce); }
        catch { Error(null, "invalid-command", "Invalid browser command."); return; }
        await ordering.WaitAsync();
        try { if (!disposed) await dispatch(command); }
        catch { Error(command.RequestId, "command-failed", "Browser action could not be completed."); }
        finally { ordering.Release(); }
    }
    internal void State(OwnedBrowserState state) => Post(new { version = 1, kind = "state", state });
    internal void Error(string? requestId, string code, string message) => Post(new { version = 1, kind = "error", requestId, code, message });
    private void Post(object value) { if (!disposed && View.CoreWebView2?.Source == OwnedBrowserWindowContracts.Entry) View.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(value, OwnedBrowserWindowContracts.JsonOptions)); }
    internal Task FocusAddressAsync() => !disposed && View.CoreWebView2 != null ? View.CoreWebView2.ExecuteScriptAsync("document.querySelector('input[type=url],input[aria-label=\"Address\"],input')?.focus(); document.querySelector('input[type=url],input[aria-label=\"Address\"],input')?.select();") : Task.CompletedTask;
    private void ResetTrustedZoom(object? sender, EventArgs e)
    {
        if (disposed || View.IsDisposed || !View.IsHandleCreated || zoomResetQueued) return;
        zoomResetQueued = true;
        try
        {
            // Normalize user/navigation notifications after their renderer callback.
            // Direct host assignments do not raise this event and must remain at one.
            View.BeginInvoke(() =>
            {
                zoomResetQueued = false;
                if (!disposed && !View.IsDisposed && Math.Abs(View.ZoomFactor - 1) > .0001) View.ZoomFactor = 1;
            });
        }
        catch (InvalidOperationException) { zoomResetQueued = false; }
    }
    public void Dispose() { if (disposed) return; disposed = true; View.ZoomFactorChanged -= ResetTrustedZoom; if (View.CoreWebView2 != null) View.CoreWebView2.WebMessageReceived -= Receive; View.Dispose(); }
}
