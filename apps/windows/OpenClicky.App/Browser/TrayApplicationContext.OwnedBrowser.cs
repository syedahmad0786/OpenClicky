using System.Runtime.CompilerServices;
using OpenClicky.Core.Browser;
namespace OpenClicky.App;
internal sealed partial class TrayApplicationContext
{
    private readonly OwnedJobSession.ActiveSet _ownedBrowserSessions = new();
    private readonly ConditionalWeakTable<JobRun, BrowserJobRoute> _browserRoutes = new();
    private static BrowserJobRoute ReadBrowserRoute() => new(BrowserConnectionStore.Load(BrowserConnectionStore.DefaultPath).OwnedWorkspaceId);
    private void CaptureBrowserRoute(JobRun run, BrowserJobRoute? frozen = null) => _browserRoutes.Add(run, frozen ?? ReadBrowserRoute());
    private Task<IOwnedBrowserAutomationHost> CreateOwnedJobHostAsync(string workspace, CancellationToken token)
    {
        var done = new TaskCompletionSource<IOwnedBrowserAutomationHost>(TaskCreationOptions.RunContinuationsAsynchronously);
        _uiContext.Post(async _ => {
            try {
                token.ThrowIfCancellationRequested();
                if (_lifetime.IsCancellationRequested || _unifiedExitPending || _unifiedWorkspace is null) throw new InvalidOperationException("Owned browser runtime unavailable.");
                done.TrySetResult(await _unifiedWorkspace.CreateJobBrowserHostAsync(workspace, token));
            } catch (Exception ex) { done.TrySetException(ex); }
        }, null);
        // Do not abandon native initialization on token cancellation: shutdown must observe
        // completion of the UI callback before releasing its window/store. The drain is bounded.
        return done.Task;
    }
    private void ShowBrowserRouteSetup()
    {
        if (_unifiedExitPending || _unifiedWorkspace is null) throw new InvalidOperationException("Owned browser runtime unavailable.");
        using var dialog = new Form { Text = "Browser for new jobs", Width = 570, Height = 245, StartPosition = FormStartPosition.CenterScreen };
        var choices = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
        var workspaces = _unifiedWorkspace.BrowserStore.List();
        choices.Items.Add("External Chrome extension (default)");
        foreach (var workspace in workspaces) choices.Items.Add("OpenClicky browser: " + workspace.Name);
        var current = BrowserConnectionStore.Load(BrowserConnectionStore.DefaultPath).OwnedWorkspaceId;
        choices.SelectedIndex = Math.Max(0, workspaces.ToList().FindIndex(w => w.Id == current) + 1);
        var info = new Label { Dock = DockStyle.Fill, Padding = new Padding(12), Text = "Applies to newly sent jobs only. Queued jobs keep their selection. Owned jobs open fresh tabs, never adopt your tabs. Existing approvals and provider privacy rules apply. Open the owned browser before sending. Isolated unified MVP remains manual." };
        var save = new Button { Text = "Use selected route", Dock = DockStyle.Bottom, Height = 36 };
        save.Click += (_, _) => { SaveBrowserConnection(c => c with { OwnedWorkspaceId = choices.SelectedIndex == 0 ? null : workspaces[choices.SelectedIndex - 1].Id }); dialog.DialogResult = DialogResult.OK; };
        dialog.Controls.Add(info); dialog.Controls.Add(choices); dialog.Controls.Add(save); dialog.ShowDialog();
    }
}
