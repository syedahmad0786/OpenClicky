using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using OpenClicky.Core.OwnedBrowser;
namespace OpenClicky.App;

/// <summary>Caller owns the canonical store; dispose window before releasing store.</summary>
internal sealed partial class OwnedBrowserWindow : Form
{
    private readonly OwnedBrowserStore store;
    private readonly OwnedBrowserChromeBridge chrome;
    private readonly Panel content = new() { Dock = DockStyle.Fill };
    private readonly TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, Padding = Padding.Empty };
    private bool chromeSizingQueued;
    private readonly Dictionary<Guid, OwnedBrowserTab> tabs = new();
    private readonly string dist, chromeProfile;
    private readonly Action<CoreWebView2>? fixture;
    private string? activeWorkspace;
    private Guid? activeTab;
    private string status = "OpenClicky browser. Chrome extension is separate.";
    private string? error;
    private bool ending;
    private Task? initialization;
    private readonly SemaphoreSlim commands = new(1, 1);
    internal OwnedBrowserWindow(OwnedBrowserStore store, string distDirectory, string trustedProfileDirectory, Action<CoreWebView2>? contentFixture = null)
    {
        this.store = store; dist = distDirectory; chromeProfile = trustedProfileDirectory; fixture = contentFixture;
        var trusted = Path.GetFullPath(chromeProfile).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        foreach (var w in store.List())
        {
            var untrusted = Path.GetFullPath(store.GetProfileDirectory(w.Id)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (trusted.StartsWith(untrusted, StringComparison.OrdinalIgnoreCase) || untrusted.StartsWith(trusted, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Trusted profile must be separate.");
        }
        chrome = new(DispatchAsync);
        Text = "OpenClicky browser"; ClientSize = new(1200, 800); MinimumSize = new(720, 500); AutoScaleMode = AutoScaleMode.Dpi;
        layout.RowStyles.Add(new(SizeType.Absolute, OwnedBrowserChromeMetrics.DeviceHeight(DeviceDpi))); layout.RowStyles.Add(new(SizeType.Percent, 100));
        chrome.View.Margin = Padding.Empty; content.Margin = Padding.Empty;
        layout.Controls.Add(chrome.View, 0, 0); layout.Controls.Add(content, 0, 1); Controls.Add(layout);
        Shown += async (_, _) => { QueueChromeSizing(); try { await InitializeAsync(); } catch { Text = "Browser initialization failed: check frontend and WebView2 runtime."; } };
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); QueueChromeSizing(); }
    protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); QueueChromeSizing(); }
    protected override void OnHandleDestroyed(EventArgs e) { chromeSizingQueued = false; base.OnHandleDestroyed(e); }
    private void QueueChromeSizing()
    {
        if (ending || IsDisposed || !IsHandleCreated || layout.RowStyles.Count == 0 || chromeSizingQueued) return;
        chromeSizingQueued = true;
        try
        {
            // WinForms can scale absolute rows during a DPI transition. Apply the current
            // absolute target after that pass, not a multiplier of the previous row size.
            BeginInvoke(() =>
            {
                chromeSizingQueued = false;
                if (ending || IsDisposed || !IsHandleCreated) return;
                var height = OwnedBrowserChromeMetrics.DeviceHeight(DeviceDpi);
                if (layout.RowStyles[0].Height != height) { layout.RowStyles[0].Height = height; layout.PerformLayout(); }
            });
        }
        catch (InvalidOperationException) { chromeSizingQueued = false; }
    }
    internal Task InitializeAsync() => initialization ??= InitializeCoreAsync();
    private async Task InitializeCoreAsync()
    {
        await chrome.InitializeAsync(dist, chromeProfile);
        if (ending) return;
        WireShortcuts(chrome.View);
        activeWorkspace = store.List().FirstOrDefault()?.Id;
        Publish();
    }
    internal async Task DispatchAsync(OwnedBrowserCommand command)
    {
        await commands.WaitAsync();
        try
        {
            if (ending) return;
            var p = command.Payload;
            string Value(string name) => p.GetProperty(name).GetString()!;
            switch (command.Command)
            {
                case "ready": break;
                case "createWorkspace": activeWorkspace = store.CreateWorkspace(Guid.NewGuid().ToString("N"), Value("name")).Id; activeTab = null; HideTabs(); break;
                case "selectWorkspace":
                    activeWorkspace = store.List().Single(w => w.Id == OwnedBrowserPolicy.CanonicalWorkspaceId(Value("workspaceId"))).Id;
                    activeTab = null; HideTabs(); break;
                case "newTab":
                    var workspace = Workspace();
                    var url = p.TryGetProperty("url", out var u) ? u.GetString() : null;
                    var created = store.OpenTab(workspace.Id, string.IsNullOrEmpty(url) ? "about:blank" : url);
                    await ActivateAsync(created); break;
                case "selectTab": await ActivateAsync(RequireTab(Guid.Parse(Value("tabId")))); break;
                case "closeTab":
                    var close = RequireTab(Guid.Parse(Value("tabId")));
                    store.CloseTab(Workspace().Id, close.Id);
                    if (tabs.Remove(close.Id, out var removed)) removed.Dispose();
                    if (activeTab == close.Id) { activeTab = null; HideTabs(); }
                    break;
                case "navigate": RequireActive().View.CoreWebView2.Navigate(OwnedBrowserPolicy.AdmitNavigation(Value("url"))); break;
                case "back": var back = RequireActive().View.CoreWebView2; if (back.CanGoBack) back.GoBack(); break;
                case "forward": var forward = RequireActive().View.CoreWebView2; if (forward.CanGoForward) forward.GoForward(); break;
                case "reload": RequireActive().View.CoreWebView2.Reload(); break;
                case "stop": RequireActive().View.CoreWebView2.Stop(); break;
                default: throw new ArgumentException("Unsupported command.");
            }
            Publish();
        }
        finally { commands.Release(); }
    }
    private OwnedWorkspace Workspace() => store.List().Single(w => w.Id == activeWorkspace);
    private OwnedTab RequireTab(Guid id) => Workspace().Tabs.Single(t => t.Id == id);
    private OwnedBrowserTab RequireActive() { var id = activeTab ?? throw new InvalidOperationException(); RequireTab(id); return tabs[id]; }
    private void HideTabs() { foreach (var tab in tabs.Values) tab.View.Visible = false; }
    private async Task ActivateAsync(OwnedTab metadata)
    {
        var workspace = Workspace(); RequireTab(metadata.Id); HideTabs();
        if (!tabs.TryGetValue(metadata.Id, out var tab))
        {
            tab = new(workspace.Id, metadata, Changed); tabs.Add(metadata.Id, tab); content.Controls.Add(tab.View);
            try { var profile = store.GetProfileDirectory(workspace.Id); if (Path.GetFullPath(chromeProfile).StartsWith(Path.GetFullPath(profile), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Profiles must be separate."); await tab.InitializeAsync(profile, fixture); if (!ending) WireShortcuts(tab.View); }
            catch { tabs.Remove(metadata.Id); tab.Dispose(); throw; }
        }
        if (ending) return;
        activeTab = metadata.Id; tab.View.Visible = true; tab.View.BringToFront(); tab.View.Focus();
    }
    private void Changed(OwnedBrowserTab tab, string? failure)
    {
        if (ending) return;
        try { store.Navigate(tab.WorkspaceId, tab.Id, tab.Url); }
        catch { error = "Tab metadata could not be saved."; Publish(); return; }
        if (tab.WorkspaceId == activeWorkspace) { error = failure; status = failure ?? (tab.Loading ? "Loading page…" : "OpenClicky browser. Chrome extension is separate."); }
        Publish();
    }
    internal OwnedBrowserState Snapshot()
    {
        var workspaces = store.List();
        var current = workspaces.SingleOrDefault(w => w.Id == activeWorkspace);
        return new(workspaces.Select(w => new OwnedBrowserWorkspaceState(w.Id, w.Name)).ToArray(), activeWorkspace,
            current?.Tabs.Select(t => tabs.TryGetValue(t.Id, out var live) ? live.Snapshot() : new OwnedBrowserTabState(t.Id.ToString("D"), "Saved tab", t.Url, false, false, false)).ToArray() ?? [],
            activeTab?.ToString("D"), status, error, new());
    }
    private void Publish() { if (!ending) chrome.State(Snapshot()); }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.L)) { _ = FocusAddressAsync(); return true; }
        string? command = keyData switch { Keys.Control | Keys.T => "newTab", Keys.Control | Keys.W => "closeTab", Keys.Alt | Keys.Left => "back", Keys.Alt | Keys.Right => "forward", _ => null };
        if (keyData == (Keys.Control | Keys.Tab))
        {
            var items = store.List().SingleOrDefault(w => w.Id == activeWorkspace)?.Tabs;
            if (items is { Count: > 0 }) { var index = items.ToList().FindIndex(t => t.Id == activeTab); _ = ShortcutAsync("selectTab", new { tabId = items[(index + 1) % items.Count].Id }); }
            return true;
        }
        if (command != null) { _ = ShortcutAsync(command, command == "closeTab" ? new { tabId = activeTab } : (object)new { }); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    private void WireShortcuts(Microsoft.Web.WebView2.WinForms.WebView2 view)
    {
        view.KeyDown += (_, e) => {
            if (ending) return;
            var key = e.KeyData;
            if (key is (Keys.Control | Keys.L) or (Keys.Control | Keys.T) or (Keys.Control | Keys.W) or (Keys.Control | Keys.Tab) or (Keys.Alt | Keys.Left) or (Keys.Alt | Keys.Right)) {
                e.Handled = true; e.SuppressKeyPress = true;
                BeginInvoke(() => { if (!ending) { var message = new Message(); ProcessCmdKey(ref message, key); } });
            }
        };
    }
    private async Task FocusAddressAsync() { try { chrome.View.Focus(); await chrome.FocusAddressAsync(); } catch { } }
    private async Task ShortcutAsync(string command, object payload)
    { try { await DispatchAsync(new("native", command, JsonSerializer.SerializeToElement(payload))); } catch { error = "Browser shortcut unavailable in the current state."; Publish(); } }
    protected override void Dispose(bool disposing)
    {
        if (disposing && !ending) { ending = true; RevokeAutomationHosts(); chrome.Dispose(); foreach (var tab in tabs.Values) tab.Dispose(); tabs.Clear(); }
        base.Dispose(disposing);
    }
}
