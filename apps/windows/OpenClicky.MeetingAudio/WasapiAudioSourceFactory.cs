using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace OpenClicky.MeetingAudio;

/// <summary>Production-only boundary. Construction never accesses devices.</summary>
public sealed class WasapiAudioSourceFactory : IAudioSourceFactory
{
    public IReadOnlyList<AudioSourceDescriptor> ListActiveEndpoints(AudioSourceKind kind)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        using var enumerator = new MMDeviceEnumerator();
        var result = new List<AudioSourceDescriptor>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(
            kind == AudioSourceKind.Microphone ? DataFlow.Capture : DataFlow.Render, DeviceState.Active))
        { using (device) result.Add(new(device.ID, device.FriendlyName, kind)); }
        return result.AsReadOnly();
    }
    public IAudioSampleSource Create(AudioSourceDescriptor selected)
    {
        if (!Enum.IsDefined(selected.Kind)) throw new ArgumentOutOfRangeException(nameof(selected));
        using var enumerator = new MMDeviceEnumerator();
        var device = enumerator.GetDevice(selected.Id);
        try
        {
            if (device.ID != selected.Id || device.State != DeviceState.Active || device.DataFlow !=
                (selected.Kind == AudioSourceKind.Microphone ? DataFlow.Capture : DataFlow.Render))
                throw new InvalidOperationException("Selected endpoint is unavailable or has the wrong source kind.");
            return new NativeSource(device, selected.Kind);
        }
        catch { device.Dispose(); throw; }
    }
    sealed class NativeSource : IAudioSampleSource
    {
        readonly MMDevice device;
        readonly WasapiCapture capture;
        int disposed;
        public NativeSource(MMDevice device, AudioSourceKind kind)
        {
            this.device = device;
            capture = kind == AudioSourceKind.Microphone ? new WasapiCapture(device) : new WasapiLoopbackCapture(device);
            capture.DataAvailable += OnData; capture.RecordingStopped += OnStopped;
        }
        public WaveFormat Format => capture.WaveFormat;
        public event Action<byte[], int>? Samples;
        public event Action<Exception?>? Stopped;
        void OnData(object? sender, WaveInEventArgs e) => Samples?.Invoke(e.Buffer, e.BytesRecorded);
        void OnStopped(object? sender, StoppedEventArgs e) => Stopped?.Invoke(e.Exception);
        public void Start() => capture.StartRecording();
        public void Stop() => capture.StopRecording();
        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            capture.DataAvailable -= OnData; capture.RecordingStopped -= OnStopped;
            try { capture.Dispose(); } finally { device.Dispose(); }
        }
    }
}
