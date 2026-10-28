namespace OpenClicky.Core.Work;

public enum RoutineChange { Update, Pause, Resume, Delete }
public sealed record RoutineTiming(RoutineCadence Cadence, int MinuteOfDay, int WeekdayMask, int IntervalMinutes);

/// <summary>Pure proposal validation. Applying it requires the existing visible confirmation path.</summary>
public static class RoutineChanges
{
    public static void ValidateId(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new ArgumentException("Invalid routine identifier.", nameof(id));
    }
    public static Routine? Preview(Routine expected, RoutineChange change, DateTimeOffset now, TimeZoneInfo zone, RoutineTiming? timing = null)
    {
        ValidateId(expected.Id);
        ArgumentNullException.ThrowIfNull(zone);
        if (!Enum.IsDefined(change)) throw new ArgumentOutOfRangeException(nameof(change));
        if (change != RoutineChange.Update && timing is not null) throw new ArgumentException("Timing is only valid for update.");
        var next = expected;
        if (change == RoutineChange.Update)
        {
            ArgumentNullException.ThrowIfNull(timing);
            if (timing.MinuteOfDay is < 0 or >= 1440 || timing.WeekdayMask is < 0 or > 127 || timing.IntervalMinutes is < 0 or > RoutineSchedule.MaxIntervalMinutes)
                throw new ArgumentOutOfRangeException(nameof(timing));
            next = expected with { Cadence = timing.Cadence, MinuteOfDay = timing.MinuteOfDay, WeekdayMask = timing.WeekdayMask, IntervalMinutes = timing.IntervalMinutes };
        }
        RoutineSchedule.Validate(next);
        return change switch
        {
            RoutineChange.Delete => null,
            RoutineChange.Pause => next with { IsPaused = true },
            RoutineChange.Resume => next with { IsPaused = false, ConsecutiveFailures = 0, NextRunAt = RoutineSchedule.NextAfter(next, now, zone) },
            _ => next with { NextRunAt = RoutineSchedule.NextAfter(next, now, zone) }
        };
    }
}
