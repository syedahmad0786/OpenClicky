using System.Text.Json;
using OpenClicky.Core.Proactive;
using OpenClicky.Core.Shell;

namespace OpenClicky.Core.Tests;

public class ProactiveCadenceTests
{
    private static DateTimeOffset At(int hour, int minute = 0) => new(2026, 10, 28, hour, minute, 0, TimeSpan.FromHours(5));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(5, 5)]
    [InlineData(99, 1)]
    public void CadenceRunsOncePerSlotAcrossRestart(int cadence, int expected)
    {
        var state = new SuggestionState();
        var count = 0;
        for (var now = At(0); now < At(0).AddDays(1); now = now.AddMinutes(1))
        {
            if (!SuggestionSchedule.IsDue(state, now, cadence)) continue;
            count++;
            SuggestionSchedule.Succeeded(state, now, [], cadence);
            state = JsonSerializer.Deserialize<SuggestionState>(JsonSerializer.Serialize(state))!;
            Assert.False(SuggestionSchedule.IsDue(state, now, cadence));
        }
        Assert.Equal(expected, count);
    }

    [Fact]
    public void LateWakeSkipsMissedSlotsAndClockRewindDoesNotRepeat()
    {
        var state = new SuggestionState();
        SuggestionSchedule.Succeeded(state, At(17, 30), [], 5);
        Assert.False(SuggestionSchedule.IsDue(state, At(11), 5));
        Assert.False(SuggestionSchedule.IsDue(state, At(19, 59), 5));
        Assert.True(SuggestionSchedule.IsDue(state, At(9).AddDays(1), 5));
        Assert.False(SuggestionSchedule.IsDue(new(), At(20), 5));
        Assert.False(SuggestionSchedule.IsDue(new(), At(8, 59), 3));
        Assert.False(SuggestionSchedule.IsDue(new() { Day = "2026-10-28" }, At(17), 5));
    }

    [Theory]
    [InlineData(2026, 3, 8)]
    [InlineData(2026, 11, 1)]
    public void InjectedClockUsesLocalSlotsAcrossDst(int year, int month, int day)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var clock = new Clock(zone) { Utc = new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.Zero) };
        var state = new SuggestionState();
        var seen = new List<int>();
        for (var i = 0; i < 30 * 60; i++, clock.Utc = clock.Utc.AddMinutes(1))
        {
            var local = clock.GetLocalNow();
            if (local.Day != day || !SuggestionSchedule.IsDue(state, local, 5)) continue;
            seen.Add(local.Hour);
            SuggestionSchedule.Succeeded(state, local, [], 5);
        }
        Assert.Equal(new[] { 9, 11, 13, 15, 17 }, seen);
    }

    [Theory]
    [InlineData(true, false, "Onboarding")]
    [InlineData(false, true, "Signing in")]
    public void AdmissionBlocksAllReadsAndSaves(bool onboarding, bool signingIn, string reason)
    {
        var sink = new Sink();
        var c = new ProactiveCoordinator(sink, new Quiet(), _ => throw new Exception("calendar read"),
            new Source(), new(), _ => throw new Exception("save"), _ => { });
        c.Tick(new(new() { Suggestions = true, MorningBrief = true, CalendarConnector = "cal" }, At(9), true,
            false, At(9), null, null, [], 0, 0, [], [], [], onboarding, signingIn));
        Assert.Equal(reason, c.SuppressionReason);
        Assert.Equal(0, sink.Shows);
    }

    private sealed class Clock(TimeZoneInfo zone) : TimeProvider
    {
        public DateTimeOffset Utc;
        public override DateTimeOffset GetUtcNow() => Utc;
        public override TimeZoneInfo LocalTimeZone => zone;
    }
    private sealed class Quiet : IQuietSignal { public string? QuietReason() => "Quiet hours"; }
    private sealed class Source : ISuggestionSource
    {
        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken ct) => throw new Exception("provider read");
    }
    private sealed class Sink : IProactiveCardSink
    {
        public int Shows;
        public void Show(NotchCard card) => Shows++;
        public void Update(NotchCard card) { }
        public void Remove(string cardId) { }
    }
}
