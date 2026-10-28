using System.Text.Json;
using OpenClicky.App.Meetings;
namespace OpenClicky.App;

internal sealed class UnifiedTrayStatus : IDisposable
{
    private readonly UnifiedWorkspaceServices services;
    private readonly ToolStripMenuItem status = new("Capture: idle");
    private readonly ToolStripMenuItem stop = new("Stop recording");
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 500 };
    internal UnifiedTrayStatus(ContextMenuStrip menu, UnifiedWorkspaceServices services, Action tour, Action<string> report)
    {
        this.services = services;
        menu.Items.Insert(0, new ToolStripMenuItem("OpenClicky browser", null, (_, _) => services.ShowBrowser()));
        menu.Items.Insert(1, new ToolStripMenuItem("Recordings & meetings", null, (_, _) => services.ShowMeetings()));
        menu.Items.Insert(2, new ToolStripMenuItem("Resume tour", null, (_, _) => tour()));
        menu.Items.Insert(3, new ToolStripMenuItem("Refresh recording sources", null, (_, _) => { try { services.RefreshSources(); report(services.CapabilityMessage); } catch (Exception e) { report("Source refresh failed: " + e.GetType().Name); } }));
        status.Enabled = false; menu.Items.Insert(4, status); menu.Items.Insert(5, stop);
        stop.Click += async (_, _) => { try { await services.Meetings.StopAsync(); } catch { report("Capture termination unknown. Retry Stop; do not exit."); } Update(); };
        timer.Tick += (_, _) => Update(); timer.Start();
    }
    private void Update()
    {
        // Read capture state even when the web window is hidden/disposed or its renderer crashes.
        try { var state = JsonSerializer.SerializeToElement(services.Meetings.State()); status.Text = "Capture: " + state.GetProperty("capture").GetProperty("state").GetString(); }
        catch { status.Text = "Capture: unknown"; }
        stop.Enabled = services.Meetings.CanStop;
    }
    public void Dispose() => timer.Dispose();
}

/// <summary>No normal tray construction, credentials, hooks, routines, or providers.</summary>
internal sealed class UnifiedMvpApplicationContext : ApplicationContext
{
    private readonly LocalWhisperRuntime runtime = new();
    private readonly UnifiedWorkspaceServices services;
    private readonly NotifyIcon tray;
    private readonly UnifiedTrayStatus status;
    private TourNavigationWindow? tour;
    private readonly OpenClicky.Core.Onboarding.OnboardingFlow flow = new();
    private readonly OpenClicky.Core.Onboarding.OnboardingProgressStore progress;
    private bool exiting;
    private readonly Action<string>? observeLifetime;
    internal bool ShutdownCompleted { get; private set; }
    internal UnifiedMvpApplicationContext(string? profileRoot = null, string? frontendDirectory = null,
        Action<string>? observeLifetime = null, Func<MeetingSources>? sourceEnumeration = null)
    {
        this.observeLifetime = observeLifetime;
        var root = profileRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenClicky-Unified-MVP");
        services = new(root, frontendDirectory ?? Path.Combine(AppContext.BaseDirectory, "companion-workspace"), runtime, sourceEnumeration);
        progress = new(Path.Combine(root, "tour-progress.json"));
        var menu = new ContextMenuStrip(); menu.Items.Add("Isolated local MVP profile", null, (_, _) => Report(root));
        menu.Items.Add("Quit", null, (_, _) => ExitThread());
        tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "OpenClicky isolated local MVP", ContextMenuStrip = menu, Visible = true };
        status = new(menu, services, ShowTour, Report);
        // Called only by explicitly launched CLI, never the smoke path.
        services.ShowBrowser(); services.ShowMeetings();
        Report("Isolated local MVP. No credentials, hooks, routines or providers activated. " + services.CapabilityMessage);
        TraceLifetime("context-created");
    }
    private void TraceLifetime(string phase) { try { observeLifetime?.Invoke(phase); } catch { } }
    private void Report(string text) { tray.BalloonTipTitle = "OpenClicky isolated local MVP"; tray.BalloonTipText = text; tray.ShowBalloonTip(5000); }
    private void ShowTour()
    {
        if (tour is { IsDisposed: false }) { tour.Show(); tour.Activate(); return; }
        void Save() { if (flow.Active) progress.Save(flow.Step); }
        tour = new(flow, () => progress.Load().HasValue,
            () => { if (progress.Load() is not { } saved || !flow.Resume(saved)) flow.Start(); Save(); },
            () => { flow.Start(); Save(); }, () => { flow.Back(); Save(); }, () => { flow.Next(); Save(); },
            step => { flow.GoTo(step); Save(); }, () => { Save(); flow.End(); }, services.ShowBrowser, services.ShowMeetings);
        tour.Text += " (isolated local MVP)"; tour.Show();
    }
    protected override async void ExitThreadCore()
    {
        if (exiting) return; exiting = true; TraceLifetime("shutdown-requested");
        try
        {
            if (!await services.ConfirmShutdownAsync()) { TraceLifetime("shutdown-refused"); Report("Exit refused: capture termination unknown. Retry Stop."); exiting = false; return; }
            tour?.Dispose(); status.Dispose(); services.Dispose();
            // Match the normal host: inference teardown must not block the UI thread.
            await Task.Run(() => runtime.Dispose());
            tray.Visible = false; tray.Dispose(); base.ExitThreadCore();
            ShutdownCompleted = true; TraceLifetime("shutdown-confirmed");
        }
        catch { exiting = false; TraceLifetime("shutdown-failed"); Report("Exit refused: shutdown not confirmed. Retry Stop."); }
    }
}
