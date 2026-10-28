namespace OpenClicky.App;
internal sealed partial class TrayApplicationContext
{
    private UnifiedWorkspaceServices? _unifiedWorkspace;
    private UnifiedTrayStatus? _unifiedStatus;
    private bool _unifiedExitPending, _unifiedExitConfirmed;
    private void InitializeUnifiedWorkspace()
    {
        _unifiedWorkspace = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenClicky", "UnifiedWorkspace"),
            Path.Combine(AppContext.BaseDirectory, "companion-workspace"), _whisperRuntime);
        _unifiedStatus = new(_tray.ContextMenuStrip!, _unifiedWorkspace,
            () => ShowTourNavigation(_unifiedWorkspace.ShowBrowser, _unifiedWorkspace.ShowMeetings),
            text => { _tray.BalloonTipTitle = "OpenClicky"; _tray.BalloonTipText = text; _tray.ShowBalloonTip(5000); });
    }
    private async Task ConfirmUnifiedExitAsync()
    {
        if (_unifiedExitPending) return; _unifiedExitPending = true;
        try
        {
            if (_unifiedWorkspace != null && !await _unifiedWorkspace.ConfirmShutdownAsync()) { Log("Exit refused: capture termination unknown."); return; }
            _tourNavigation?.Dispose(); _unifiedStatus?.Dispose(); _unifiedWorkspace?.Dispose();
            _lifetime.Cancel(); CancelAllRuns(); CancelDictation(); _talk.Dispose();
            // Native inference can finish on a worker; never block the UI synchronization context.
            await Task.Run(() => _whisperRuntime.Dispose());
            if (_workspaceRuntime is not null) await _workspaceRuntime.DisposeAsync();
            if (_agUi is not null) await _agUi.DisposeAsync();
            if (_browserBridge is not null) await _browserBridge.DisposeAsync();
            _unifiedExitConfirmed = true; ExitThread();
        }
        catch (Exception e) { Log("Exit refused: unified shutdown " + e.GetType().Name); }
        finally { _unifiedExitPending = false; }
    }
}

