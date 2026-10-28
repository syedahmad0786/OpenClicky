using System.Text.Json;
using OpenClicky.Core.Work;
namespace OpenClicky.Core.Tests;
public class RoutineToolIngressTests
{
    private const string Id = "0123456789abcdef0123456789abcdef";
    private static Routine Saved => new(Id, "job", RoutineCadence.Daily, 540, 127, 0, false, DateTimeOffset.UtcNow);
    private static TalkAction Action(object value) => Assert.Single(TalkActionParser.Parse("proposal [ROUTINE:" + JsonSerializer.Serialize(value) + "]").Actions);
    [Theory]
    [InlineData("routine_pause", RoutineChange.Pause)]
    [InlineData("routine_resume", RoutineChange.Resume)]
    [InlineData("routine_delete", RoutineChange.Delete)]
    [InlineData("routine_update", RoutineChange.Update)]
    public void SerializedReplyReachesOnlyValidatedProposal(string tool, RoutineChange change)
    {
        var count = 0;
        var action = Action(new { tool, id = Id, timing = change == RoutineChange.Update ? new { cadence = "daily", minuteOfDay = 600, weekdayMask = 127, intervalMinutes = 0 } : null });
        var result = RoutineToolIngress.Dispatch(action.Value, id => new[] { Saved }, (id, actual, timing) => { count++; Assert.Equal(Id, id); Assert.Equal(change, actual); }, DateTimeOffset.UtcNow, TimeZoneInfo.Utc);
        Assert.Equal(1, count);
        Assert.Contains("awaiting_confirmation", result);
    }
    [Theory]
    [InlineData("{\"tool\":\"run_now\",\"id\":\"0123456789abcdef0123456789abcdef\"}")]
    [InlineData("{\"tool\":\"routine_pause\",\"id\":\"bad\"}")]
    [InlineData("{\"tool\":\"routine_pause\",\"id\":\"0123456789abcdef0123456789abcdef\",\"confirm\":true}")]
    [InlineData("{\"tool\":\"routine_update\",\"id\":\"0123456789abcdef0123456789abcdef\",\"timing\":{\"cadence\":\"daily\",\"minuteOfDay\":1440,\"weekdayMask\":127,\"intervalMinutes\":0}}")]
    public void InvalidReplyNeverCallsProposal(string json)
    {
        Assert.Empty(TalkActionParser.Parse("[ROUTINE:" + json + "]").Actions);
        Assert.ThrowsAny<ArgumentException>(() => RoutineToolIngress.Dispatch(json, _ => new[] { Saved }, (_, _, _) => Assert.Fail("proposal"), DateTimeOffset.UtcNow, TimeZoneInfo.Utc));
    }
    [Fact]
    public void MissingIdFailsBeforeProposal() => Assert.Throws<KeyNotFoundException>(() => RoutineToolIngress.Dispatch(Action(new { tool = "routine_pause", id = Id }).Value, _ => Array.Empty<Routine>(), (_, _, _) => Assert.Fail("proposal"), DateTimeOffset.UtcNow, TimeZoneInfo.Utc));
    [Fact]
    public void StatusIsBoundedAndReadOnly()
    {
        var result = RoutineToolIngress.Dispatch(Action(new { tool = "routine_status" }).Value, _ => Enumerable.Repeat(Saved, 100).ToArray(), (_, _, _) => Assert.Fail("proposal"), DateTimeOffset.UtcNow, TimeZoneInfo.Utc);
        using var doc = JsonDocument.Parse(result);
        Assert.Equal(20, doc.RootElement.GetProperty("routines").GetArrayLength());
        Assert.True(doc.RootElement.GetProperty("truncated").GetBoolean());
    }
}
