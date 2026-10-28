using NAudio.Wave;
namespace OpenClicky.MeetingAudio;
public enum AudioSourceKind { Microphone, RenderLoopback }
public sealed record AudioSourceDescriptor(string Id, string Label, AudioSourceKind Kind);
public sealed record SourceConsent(string EndpointId, AudioSourceKind Kind, bool ExplicitlyGranted, bool AcknowledgesSystemWideAudio);
public sealed record CaptureConsent(IReadOnlyList<SourceConsent> Sources);
public sealed record CaptureLimits
{
    public TimeSpan MaximumDuration { get; init; } = TimeSpan.FromMinutes(20);
    public long MaximumArtifactBytes { get; init; } = 128L * 1024 * 1024;
    public TimeSpan StopTimeout { get; init; } = TimeSpan.FromSeconds(3);
    internal void Validate()
    {
        if (MaximumDuration <= TimeSpan.Zero || MaximumDuration > TimeSpan.FromMinutes(60) ||
            MaximumArtifactBytes < 4096 || MaximumArtifactBytes > 128L * 1024 * 1024 ||
            StopTimeout < TimeSpan.FromMilliseconds(10) || StopTimeout > TimeSpan.FromSeconds(10))
            throw new ArgumentOutOfRangeException(nameof(CaptureLimits));
    }
}
// Implementations must return promptly from lifecycle calls. The group still bounds its waits.
public interface IAudioSampleSource : IDisposable
{
    WaveFormat Format { get; }
    event Action<byte[], int>? Samples;
    event Action<Exception?>? Stopped;
    void Start();
    void Stop();
}
public interface IAudioSourceFactory { IAudioSampleSource Create(AudioSourceDescriptor selected); }
// Callback arrival clock, not a hardware sample clock. Bounded to 100,000 entries per track.
public sealed record SampleTiming(long SampleByteOffset, TimeSpan ArrivalSinceGroupStart, int CallbackBytes);
public sealed record TrackResult(AudioSourceDescriptor Source, string? LocalTrackPath,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? FirstCallbackAtUtc,
    TimeSpan Duration, long SampleBytes, bool ConfirmedStopped, string? Error, IReadOnlyList<SampleTiming> Timing);
public sealed record CaptureResult(IReadOnlyList<TrackResult> Tracks, DateTimeOffset RequestedAtUtc,
    TimeSpan Duration, bool ConfirmedStopped, string StopReason);
