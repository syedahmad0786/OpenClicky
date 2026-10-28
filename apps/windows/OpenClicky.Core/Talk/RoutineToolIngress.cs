using System.Text.Json;
namespace OpenClicky.Core.Work;

/// <summary>Silent talk tool payloads. Dispatch only reads or proposes; it has no persistence or execution capability.</summary>
public static class RoutineToolIngress
{
    private sealed record Request(string Tool, string? Id, RoutineChange? Change, RoutineTiming? Timing);
    public static bool IsValid(string json)
    {
        try { Read(json); return true; }
        catch (ArgumentException) { return false; }
    }
    private static Request Read(string json)
    {
        try
        {
            if (json.Length > 1024) throw new ArgumentException("Routine tool payload is too long.");
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 4 });
            var root = doc.RootElement;
            Fields(root, "tool", "id", "timing");
            var tool = root.GetProperty("tool").GetString();
            var id = root.TryGetProperty("id", out var idValue) ? idValue.GetString() : null;
            RoutineChange? change = tool switch
            {
                "routine_status" => null,
                "routine_update" => RoutineChange.Update,
                "routine_pause" => RoutineChange.Pause,
                "routine_resume" => RoutineChange.Resume,
                "routine_delete" => RoutineChange.Delete,
                _ => throw new ArgumentException("Unknown routine tool.")
            };
            if (id is not null) RoutineChanges.ValidateId(id);
            if (change is not null && id is null) throw new ArgumentException("A routine ID is required.");
            RoutineTiming? timing = null;
            if (root.TryGetProperty("timing", out var t) && t.ValueKind != JsonValueKind.Null)
            {
                Fields(t, "cadence", "minuteOfDay", "weekdayMask", "intervalMinutes");
                var cadence = t.GetProperty("cadence").GetString() switch
                {
                    "daily" => RoutineCadence.Daily, "weekly" => RoutineCadence.Weekly, "interval" => RoutineCadence.Interval,
                    _ => throw new ArgumentException("Invalid cadence.")
                };
                timing = new(cadence, t.GetProperty("minuteOfDay").GetInt32(), t.GetProperty("weekdayMask").GetInt32(), t.GetProperty("intervalMinutes").GetInt32());
            }
            if (change != RoutineChange.Update && timing is not null) throw new ArgumentException("Timing is only valid for update.");
            if (change == RoutineChange.Update)
                RoutineChanges.Preview(new(id!, "", RoutineCadence.Daily, 540, 127, 0, false, DateTimeOffset.UnixEpoch), change.Value, DateTimeOffset.UnixEpoch, TimeZoneInfo.Utc, timing);
            return new(tool!, id, change, timing);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        { throw new ArgumentException("Invalid routine tool payload.", ex); }
    }
    private static void Fields(JsonElement value, params string[] allowed)
    {
        if (value.ValueKind != JsonValueKind.Object) throw new ArgumentException("Expected an object.");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in value.EnumerateObject())
            if (!allowed.Contains(field.Name, StringComparer.Ordinal) || !seen.Add(field.Name)) throw new ArgumentException("Unknown or duplicate routine field.");
    }
    public static string Dispatch(string json, Func<string?, IReadOnlyList<Routine>> status,
        Action<string, RoutineChange, RoutineTiming?> propose, DateTimeOffset now, TimeZoneInfo zone)
    {
        var request = Read(json); // validate all input before calling the host
        var routines = status(request.Id);
        if (request.Id is not null && !routines.Any(r => r.Id == request.Id)) throw new KeyNotFoundException("That routine no longer exists.");
        if (request.Change is { } change)
        {
            var before = routines.First(r => r.Id == request.Id);
            RoutineChanges.Preview(before, change, now, zone, request.Timing);
            propose(request.Id!, change, request.Timing);
            return JsonSerializer.Serialize(new { status = "awaiting_confirmation", id = request.Id, tool = request.Tool });
        }
        return JsonSerializer.Serialize(new { status = "ok", truncated = routines.Count > 20,
            routines = routines.Take(20).Select(r => new { id = r.Id, cadence = r.Cadence.ToString(), minuteOfDay = r.MinuteOfDay,
                weekdayMask = r.WeekdayMask, intervalMinutes = r.IntervalMinutes, paused = r.IsPaused, nextRunAt = r.NextRunAt }) });
    }
}
