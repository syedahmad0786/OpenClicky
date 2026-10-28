using OpenClicky.Core;
using OpenClicky.Core.Work;
using OpenClicky.Core.Shell;

namespace OpenClicky.App;

internal sealed partial class TrayApplicationContext
{
    private sealed record PendingRoutineChange(Routine Before, RoutineChange Change, RoutineTiming? Timing, TimeZoneInfo Zone, DateTimeOffset Expires);
    private readonly Dictionary<string, PendingRoutineChange> _routineChanges = new(StringComparer.Ordinal);

    // Parent tool/voice dispatch calls on UI thread. Status is read-only; identifiers are never resolved by fuzzy title.
    private IReadOnlyList<Routine> RoutineStatus(string? id = null)
    {
        if (id is null) return _work.Routines();
        RoutineChanges.ValidateId(id);
        return [_work.Routines().FirstOrDefault(r => r.Id == id) ?? throw new KeyNotFoundException("That routine no longer exists.")];
    }

    // Only proposes a mutation. Uses the existing routine card ID/action dispatch and never runs a job.
    private void OfferRoutineChange(string id, RoutineChange change, RoutineTiming? timing = null)
    {
        if (_shell is null) throw new InvalidOperationException("Open the app to confirm this change.");
        var before = RoutineStatus(id)[0];
        var now = DateTimeOffset.UtcNow;
        var zone = TimeZoneInfo.Local; // same local-zone contract as the existing scheduler
        var after = RoutineChanges.Preview(before, change, now, zone, timing);
        foreach (var key in _routineChanges.Where(p => p.Value.Expires <= now || p.Value.Before.Id == id).Select(p => p.Key).ToArray())
        { _routineChanges.Remove(key); _shell.RemoveCard(RoutineRequests.CardId(key)); }
        if (_routineChanges.Count >= MaxRoutineRequests) throw new InvalidOperationException("Resolve the pending routine confirmations first.");
        var requestId = Guid.NewGuid().ToString("N");
        _routineChanges.Add(requestId, new(before, change, timing, zone, now.AddMinutes(10)));
        var title = _work.GetJob(before.JobId).Title.ReplaceLineEndings(" ");
        var detail = after is null ? "Delete this schedule only; keep the job and files." : $"{RoutineSchedule.Describe(after)} ({zone.Id}); {(after.IsPaused ? "paused" : "enabled")}. Does not run now.";
        _shell.AddCard(new(RoutineRequests.CardId(requestId), NotchCardKind.NeedsYou, $"{change} routine?", $"{title}\n{detail}",
            [new(RoutineRequests.ScheduleAction, "Confirm", CardActionStyle.Primary), new(RoutineRequests.DismissAction, "Cancel", CardActionStyle.Secondary)]));
    }

    private bool ConfirmRoutineChange(string requestId, string actionId)
    {
        if (!_routineChanges.Remove(requestId, out var pending)) return false;
        _shell?.RemoveCard(RoutineRequests.CardId(requestId));
        if (actionId != RoutineRequests.ScheduleAction) return false;
        try
        {
            if (pending.Expires <= DateTimeOffset.UtcNow || pending.Zone.Id != TimeZoneInfo.Local.Id)
                throw new InvalidOperationException("This confirmation expired or the time zone changed. Request it again.");
            _work.ApplyRoutineChange(pending.Before, pending.Change, DateTimeOffset.UtcNow, pending.Zone, pending.Timing);
            _shell?.AddToast("Routine updated. No job was started.");
            UpdateKeepAwake();
            RequestShellPush();
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log("routine_change_error=" + ex.GetType().Name);
            _shell?.AddToast("Routine was not changed. Check its current status and request the change again.");
            return false;
        }
    }
}
