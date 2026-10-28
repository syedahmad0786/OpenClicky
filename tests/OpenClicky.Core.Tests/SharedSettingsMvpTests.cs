using System.Text.Json;
using OpenClicky.Core.Settings;
using OpenClicky.Core.Shell;
namespace OpenClicky.Core.Tests;
public class SharedSettingsMvpTests
{
    [Theory]
    [InlineData(1)] [InlineData(3)] [InlineData(5)]
    public void CadencePatchProjectsAcrossBuilder(int cadence)
    {
        var s = new AppSettings();
        Assert.Equal(PatchResult.Applied, SettingsPatch.TryApply(s, "proactive.suggestionCadence", JsonSerializer.SerializeToElement(cadence), out _));
        Assert.Equal(cadence, ShellSettingsBuilder.Build(s, SettingsRuntime.Empty).Proactive.SuggestionCadence);
        Assert.False(s.Proactive.Suggestions);
    }
    [Theory]
    [InlineData("0")] [InlineData("2")] [InlineData("7")] [InlineData("1.5")] [InlineData("\"3\"")] [InlineData("null")]
    public void RejectInvalidCadence(string json)
    {
        var s = new AppSettings();
        Assert.Equal(PatchResult.Rejected, SettingsPatch.TryApply(s, "proactive.suggestionCadence", JsonDocument.Parse(json).RootElement, out _));
        Assert.Equal(1, ShellSettingsBuilder.Build(s, SettingsRuntime.Empty).Proactive.SuggestionCadence);
    }
}
