using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using OpenClicky.Core.OwnedBrowser;
namespace OpenClicky.App;

internal sealed class OwnedBrowserTab : IDisposable
{
    internal readonly WebView2 View = new() { Dock = DockStyle.Fill };
    internal Guid Id { get; }
    internal string WorkspaceId { get; }
    internal string Url { get; private set; }
    internal string Title { get; private set; } = "New tab";
    internal bool Loading { get; private set; }
    private bool disposed;
    private readonly Action<OwnedBrowserTab, string?> changed;
    internal OwnedBrowserTab(string workspaceId, OwnedTab tab, Action<OwnedBrowserTab, string?> changed)
    { WorkspaceId = workspaceId; Id = tab.Id; Url = tab.Url; this.changed = changed; }
    internal async Task InitializeAsync(string profile, Action<CoreWebView2>? fixture = null)
    {
        var environment = await CoreWebView2Environment.CreateAsync(null, profile);
        if (disposed) return;
        await View.EnsureCoreWebView2Async(environment);
        if (disposed) return;
        var core = View.CoreWebView2;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsWebMessageEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultScriptDialogsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.NavigationStarting += (_, e) => { try { OwnedBrowserPolicy.AdmitNavigation(e.Uri); Loading = true; changed(this, null); } catch (ArgumentException) { e.Cancel = true; changed(this, "Navigation blocked: only HTTP, HTTPS and about:blank are supported."); } };
        core.FrameNavigationStarting += (_, e) => { try { OwnedBrowserPolicy.AdmitNavigation(e.Uri); } catch (ArgumentException) { e.Cancel = true; changed(this, "Frame navigation blocked."); } };
        core.SourceChanged += (_, _) => { if (disposed) return; try { Url = OwnedBrowserPolicy.AdmitNavigation(core.Source); changed(this, null); } catch (ArgumentException) { changed(this, "Navigation blocked."); } };
        core.DocumentTitleChanged += (_, _) => { Title = core.DocumentTitle; changed(this, null); };
        core.HistoryChanged += (_, _) => changed(this, null);
        core.NavigationCompleted += (_, e) => { Loading = false; changed(this, e.IsSuccess ? null : "Page failed to load: " + e.WebErrorStatus); };
        core.PermissionRequested += (_, e) => { e.State = CoreWebView2PermissionState.Deny; e.SavesInProfile = false; changed(this, "Permission denied: browser permissions are not supported."); };
        core.DownloadStarting += (_, e) => { e.Cancel = true; e.Handled = true; changed(this, "Download blocked: downloads are not supported."); };
        core.NewWindowRequested += (_, e) => { e.Handled = true; changed(this, "Popup blocked: open a tab explicitly."); };
        core.LaunchingExternalUriScheme += (_, e) => { e.Cancel = true; changed(this, "External protocol blocked."); };
        core.ServerCertificateErrorDetected += (_, e) => { e.Action = CoreWebView2ServerCertificateErrorAction.Cancel; changed(this, "Certificate error: navigation blocked."); };
        core.BasicAuthenticationRequested += (_, e) => { e.Cancel = true; changed(this, "HTTP authentication prompts are not supported."); };
        core.ProcessFailed += (_, _) => { Loading = false; changed(this, "Browser process failed. Close and reopen this tab."); };
        fixture?.Invoke(core); // Fixture installs deny-all interception BEFORE first content navigation.
        core.Navigate(Url);
    }
    internal OwnedBrowserTabState Snapshot() => new(Id.ToString("D"), Title, Url, Loading, View.CoreWebView2?.CanGoBack ?? false, View.CoreWebView2?.CanGoForward ?? false);
    public void Dispose() { if (disposed) return; disposed = true; View.Dispose(); }
}
