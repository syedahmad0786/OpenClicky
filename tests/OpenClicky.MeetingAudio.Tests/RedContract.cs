using Xunit;
using OpenClicky.MeetingAudio;
public class RedContract
{
    [Fact] public async Task InvalidConsentCannotOpenHardware()
    {
        var factory = new NeverFactory();
        await using var group = new CaptureGroup(factory, new[]{new AudioSourceDescriptor("exact-id","Mic",AudioSourceKind.Microphone)}, Path.GetTempPath());
        await Assert.ThrowsAsync<ArgumentException>(() => group.StartAsync(new CaptureConsent(Array.Empty<SourceConsent>())));
        Assert.Equal(0, factory.Calls);
    }
    sealed class NeverFactory : IAudioSourceFactory
    {
        public int Calls;
        public IAudioSampleSource Create(AudioSourceDescriptor source) { Calls++; throw new Exception("No devices permitted"); }
    }
}
