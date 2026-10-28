using OpenClicky.Core.Onboarding;
using OpenClicky.Core.Shell;

namespace OpenClicky.Core.Tests;

public class OnboardingResumeTests
{
    [Fact]
    public void ResumeRestoresOnlyPositionNeverDoneOrBusy()
    {
        var flow = new OnboardingFlow();
        flow.Start();
        flow.Next();
        flow.MarkDone(flow.Step);
        flow.Busy = true;
        flow.End();
        Assert.True(flow.Resume(OnboardingStep.Colour));
        Assert.Equal(OnboardingStep.Colour, flow.Step);
        Assert.False(flow.StepDone);
        Assert.False(flow.Busy);
    }

    [Fact]
    public void InvalidResumeAndBusyJumpDoNotMutateFlow()
    {
        var flow = new OnboardingFlow();
        Assert.False(flow.Resume((OnboardingStep)999));
        Assert.False(flow.Active);
        flow.Start();
        flow.Busy = true;
        Assert.False(flow.GoTo(OnboardingStep.Finale));
        Assert.False(flow.Resume(OnboardingStep.Finale));
        Assert.Equal(OnboardingStep.Welcome, flow.Step);
    }

    [Fact]
    public void JumpNeverAcknowledgesStepAndRestartOnlyResetsTour()
    {
        var flow = new OnboardingFlow();
        flow.Start();
        Assert.True(flow.GoTo(OnboardingStep.Screen));
        Assert.False(flow.StepDone);
        flow.MarkDone(flow.Step);
        flow.Start();
        Assert.Equal(OnboardingStep.Welcome, flow.Step);
        Assert.False(flow.StepDone);
    }

    [Fact]
    public void ProgressRoundTripDoesNotTouchSettingsOrCredentials()
    {
        var dir = Path.Combine(Path.GetTempPath(), "onboarding-fixture-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            var settings = Path.Combine(dir, "settings.json");
            var credentials = Path.Combine(dir, "fake-credentials.txt");
            File.WriteAllText(settings, "{\"FirstRunCompleted\":true,\"PrivacyConsent\":false,\"RecordingConsent\":false,\"ProviderConsent\":false}");
            File.WriteAllText(credentials, "fixture-not-a-real-secret");
            var before = File.ReadAllText(settings);
            var store = new OnboardingProgressStore(Path.Combine(dir, "tour-progress.json"));
            Assert.Null(store.Load());
            store.Save(OnboardingStep.Screen);
            Assert.Equal(OnboardingStep.Screen, store.Load());
            store.Clear();
            Assert.Null(store.Load());
            Assert.Equal(before, File.ReadAllText(settings));
            Assert.Equal("fixture-not-a-real-secret", File.ReadAllText(credentials));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("broken")]
    [InlineData("{\"Version\":1,\"Step\":999}")]
    [InlineData("{\"Version\":2,\"Step\":2}")]
    public void InvalidCheckpointIsIgnored(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, json);
            Assert.Null(new OnboardingProgressStore(path).Load());
        }
        finally { File.Delete(path); }
    }
}
