using Microsoft.Data.Sqlite;
using OpenClicky.Core;
using OpenClicky.Core.Work;
namespace OpenClicky.Core.Tests;
public sealed class RoutineMutationTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "routine-mutation-" + Guid.NewGuid().ToString("N"));
    private readonly WorkStore store;
    private readonly DateTimeOffset now = new(2026, 10, 28, 8, 0, 0, TimeSpan.Zero);
    public RoutineMutationTests() => store = new(Path.Combine(root, "work.db"), Path.Combine(root, "companions"));
    private Routine Create() => store.AddRoutine(store.CreateJob(WorkStore.DefaultCompanionSlug, "Test", "Test only").Id, RoutineCadence.Interval, 0, 0, 5, now, TimeZoneInfo.Utc);
    [Fact] public void ResumeSchedulesFutureWithoutRunningJob()
    {
        var r = Create();
        store.ApplyRoutineChange(r, RoutineChange.Pause, now, TimeZoneInfo.Utc);
        r = Assert.Single(store.Routines());
        Assert.True(r.IsPaused);
        var resumed = store.ApplyRoutineChange(r, RoutineChange.Resume, now.AddDays(1), TimeZoneInfo.Utc)!;
        Assert.False(resumed.IsPaused);
        Assert.True(resumed.NextRunAt > now.AddDays(1));
        Assert.Equal(WorkJobStates.Ready, store.GetJob(r.JobId).Status);
    }
    [Fact] public void UpdatePreservesPausedStateAndRejectsStaleSnapshotAcrossStores()
    {
        var r = Create();
        store.ApplyRoutineChange(r, RoutineChange.Pause, now, TimeZoneInfo.Utc);
        var other = new WorkStore(Path.Combine(root, "work.db"), Path.Combine(root, "companions"));
        Assert.Throws<InvalidOperationException>(() => other.ApplyRoutineChange(r, RoutineChange.Delete, now, TimeZoneInfo.Utc));
        r = Assert.Single(store.Routines());
        var updated = store.ApplyRoutineChange(r, RoutineChange.Update, now, TimeZoneInfo.Utc, new(RoutineCadence.Daily, 600, 127, 0))!;
        Assert.True(updated.IsPaused);
        Assert.Equal(600, Assert.Single(other.Routines()).MinuteOfDay);
    }
    [Fact] public void InvalidIdentifiersAndBoundsDoNotMutate()
    {
        var r = Create();
        Assert.Throws<ArgumentException>(() => store.ApplyRoutineChange(r with { Id = "../bad" }, RoutineChange.Delete, now, TimeZoneInfo.Utc));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.ApplyRoutineChange(r, RoutineChange.Update, now, TimeZoneInfo.Utc, new(RoutineCadence.Interval, 0, 0, 1)));
        Assert.Equal(r, Assert.Single(store.Routines()));
        store.ApplyRoutineChange(r, RoutineChange.Delete, now, TimeZoneInfo.Utc);
        Assert.Empty(store.Routines());
        Assert.Equal(WorkJobStates.Ready, store.GetJob(r.JobId).Status);
    }
    [Fact] public void DailySpringGapProducesValidFutureTime()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var r = Create();
        var result = store.ApplyRoutineChange(r, RoutineChange.Update, new DateTimeOffset(2026,3,8,6,0,0,TimeSpan.Zero), zone, new(RoutineCadence.Daily, 150, 127, 0))!;
        Assert.False(zone.IsInvalidTime(TimeZoneInfo.ConvertTime(result.NextRunAt, zone).DateTime));
        Assert.Equal(3, TimeZoneInfo.ConvertTime(result.NextRunAt, zone).Hour);
    }
    [Fact] public void ProposalDoesNotWriteAndUnknownActionsFailClosed()
    {
        var r = Create();
        Assert.True(RoutineChanges.Preview(r, RoutineChange.Pause, now, TimeZoneInfo.Utc)!.IsPaused);
        Assert.Equal(r, Assert.Single(store.Routines()));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.ApplyRoutineChange(r, (RoutineChange)999, now, TimeZoneInfo.Utc));
        Assert.Throws<ArgumentNullException>(() => store.ApplyRoutineChange(r, RoutineChange.Resume, now, null!));
        Assert.Throws<ArgumentException>(() => store.ApplyRoutineChange(r, RoutineChange.Delete, now, TimeZoneInfo.Utc, new(RoutineCadence.Daily, 0, 127, 0)));
        Assert.Equal(r, Assert.Single(store.Routines()));
    }
    [Fact] public void AutumnFoldIsStrictlyFutureAndResumeClearsFailurePause()
    {
        var r = Create();
        store.SaveRoutine(r with { IsPaused = true, ConsecutiveFailures = 3 });
        r = Assert.Single(store.Routines());
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var at = new DateTimeOffset(2026,11,1,5,45,0,TimeSpan.Zero);
        var edited = store.ApplyRoutineChange(r, RoutineChange.Update, at, zone, new(RoutineCadence.Daily, 90, 127, 0))!;
        Assert.True(edited.IsPaused);
        Assert.True(edited.NextRunAt > at);
        var resumed = store.ApplyRoutineChange(edited, RoutineChange.Resume, at, zone)!;
        Assert.Equal(0, resumed.ConsecutiveFailures);
        Assert.False(resumed.IsPaused);
        Assert.True(resumed.NextRunAt > at);
    }    public void Dispose() { SqliteConnection.ClearAllPools(); if (Directory.Exists(root)) Directory.Delete(root, true); }
}

