using System.Diagnostics;
using NAudio.Wave;
namespace OpenClicky.MeetingAudio;

/// <summary>Single-use source adapter, not a meeting controller.</summary>
public sealed class CaptureGroup : IAsyncDisposable
{
    readonly IAudioSourceFactory factory;
    readonly AudioSourceDescriptor[] selected;
    readonly CaptureLimits limits;
    readonly string root;
    readonly object gate = new();
    readonly List<Track> tracks = new();
    readonly Stopwatch elapsed = new();
    readonly CancellationTokenSource lifetime = new();
    CancellationTokenRegistration cancellation;
    Task<CaptureResult>? completion;
    readonly TaskCompletionSource<CaptureResult> resultReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task<CaptureResult> Completion => resultReady.Task;
    bool started, closing;
    long remaining;
    DateTimeOffset requested;
    public IReadOnlyList<AudioSourceDescriptor> SelectedSources => Array.AsReadOnly(selected);
    public CaptureGroup(IAudioSourceFactory factory, IEnumerable<AudioSourceDescriptor> selectedSources,
        string artifactDirectory, CaptureLimits? limits = null)
    {
        this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
        selected = selectedSources.ToArray();
        if (selected.Length is < 1 or > 2 || selected.Any(s => string.IsNullOrWhiteSpace(s.Id) ||
            string.IsNullOrWhiteSpace(s.Label) || !Enum.IsDefined(s.Kind)) ||
            selected.Select(s => s.Kind).Distinct().Count() != selected.Length ||
            selected.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != selected.Length)
            throw new ArgumentException("Select one exact endpoint per source kind, at most two.");
        this.limits = limits ?? new(); this.limits.Validate();
        root = Path.GetFullPath(artifactDirectory);
        remaining = this.limits.MaximumArtifactBytes - 128 * selected.Length;
    }
    public async Task StartAsync(CaptureConsent consent, CancellationToken token = default)
    {
        var grants = consent?.Sources?.ToArray();
        if (grants is null || grants.Length != selected.Length || selected.Any(s =>
            grants.Count(c => c.EndpointId == s.Id && c.Kind == s.Kind && c.ExplicitlyGranted &&
            (s.Kind != AudioSourceKind.RenderLoopback || c.AcknowledgesSystemWideAudio)) != 1))
            throw new ArgumentException("Explicit consent must match each exact selected endpoint and kind; loopback captures system-wide output.");
        token.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (started || closing) throw new InvalidOperationException("Capture groups are single-use.");
            Directory.CreateDirectory(root);
            started = true; requested = DateTimeOffset.UtcNow; elapsed.Start();
            foreach (var s in selected) tracks.Add(new Track(s));
            foreach (var t in tracks) t.Setup = Task.Run(() => Setup(t));
        }
        cancellation = token.Register(() => { _ = StopAsync("cancelled"); });
        _ = EnforceDuration();
        try { await Task.WhenAll(tracks.Select(t => t.Setup)).WaitAsync(limits.StopTimeout, token).ConfigureAwait(false); }
        catch (Exception e) { await StopAsync(e is OperationCanceledException ? "cancelled" : "start-timeout"); throw; }
        if (tracks.Any(t => t.Error != null)) await StopAsync("source-failure");
    }
    async Task EnforceDuration()
    {
        try { await Task.Delay(limits.MaximumDuration, lifetime.Token); await StopAsync("duration-limit"); }
        catch (OperationCanceledException) { }
    }
    void Setup(Track t)
    {
        try
        {
            var source = factory.Create(t.Source); t.Native = source;
            var f = source.Format;
            lock (gate)
            {
                if (closing) t.NoStart = true;
                else
                {
                    if (f.BlockAlign <= 0 || f.BlockAlign > 1024 || f.AverageBytesPerSecond <= 0 || f.SampleRate <= 0 || f.SampleRate > 384000 || f.Channels < 1 || f.Channels > 32 || f.ExtraSize > 64)
                        throw new InvalidDataException("Unsupported source format.");
                    t.Path = System.IO.Path.Combine(root, $"audio-{Guid.NewGuid():N}.wav");
                    t.DataHandler = (b, n) => Receive(t, b, n);
                    t.StopHandler = e => { lock (gate) { t.Error ??= e?.Message; t.Ack.TrySetResult(); } if (e != null) _ = StopAsync("source-failure"); };
                    source.Samples += t.DataHandler; source.Stopped += t.StopHandler;
                    t.Writer = new WaveFileWriter(t.Path, f);
                    t.Started = DateTimeOffset.UtcNow;
                }
            }
            if (t.NoStart) { source.Dispose(); t.Ack.TrySetResult(); return; }
            source.Start();
        }
        catch (Exception e) { lock (gate) t.Error = e.Message; _ = StopAsync("source-failure"); }
    }
    void Receive(Track t, byte[] bytes, int count)
    {
        string? reason = null;
        lock (gate)
        {
            if (closing || t.Writer == null || t.Ack.Task.IsCompleted) return;
            try
            {
                if (count < 0 || count > bytes.Length) throw new InvalidDataException("Invalid sample count.");
                t.First ??= DateTimeOffset.UtcNow;
                int align = t.Writer.WaveFormat.BlockAlign;
                if (count > 4 * 1024 * 1024) throw new InvalidDataException("Callback exceeds 4 MiB limit.");
                if (t.Timing.Count >= 100000) throw new InvalidDataException("Timing entry limit reached.");
                t.Timing.Add(new(t.Bytes, elapsed.Elapsed, count));
                int offset = 0;
                if (t.Pending.Count > 0)
                {
                    int take = Math.Min(align - t.Pending.Count, count);
                    t.Pending.AddRange(bytes.AsSpan(0, take).ToArray()); offset += take;
                    if (t.Pending.Count == align && remaining >= align)
                    { t.Writer.Write(t.Pending.ToArray(), 0, align); t.Pending.Clear(); remaining -= align; t.Bytes += align; }
                }
                int available = (count - offset) / align * align;
                int write = (int)Math.Min(available, remaining / align * align);
                if (write > 0) { t.Writer.Write(bytes, offset, write); remaining -= write; t.Bytes += write; offset += write; }
                if (write < available || (t.Pending.Count == align && remaining < align)) reason = "artifact-budget";
                else if (offset < count) t.Pending.AddRange(bytes.AsSpan(offset, count - offset).ToArray());
            }
            catch (Exception e) { t.Error = e.Message; reason = "write-failure"; }
        }
        if (reason != null) _ = StopAsync(reason);
    }
    public Task<CaptureResult> StopAsync(string reason = "requested")
    {
        lock (gate)
        {
            if (completion != null) return completion;
            closing = true; lifetime.Cancel();
            return completion = Task.Run(() => Finish(reason));
        }
    }
    async Task<CaptureResult> Finish(string reason)
    {
        var cleanup = tracks.Select(t => Task.Run(async () =>
        {
            try
            {
                await t.Setup.ConfigureAwait(false);
                if (t.Native != null && !t.NoStart)
                {
                    try
                    {
                        t.Native.Stop();
                        await t.Ack.Task.WaitAsync(limits.StopTimeout).ConfigureAwait(false);
                    }
                    finally
                    {
                        t.Native.Samples -= t.DataHandler; t.Native.Stopped -= t.StopHandler;
                        t.Native.Dispose();
                    }
                }
                else if (t.Native == null) t.Ack.TrySetResult(); // Factory failed: no source was acquired.
            }
            catch (Exception e) { lock (gate) t.Error ??= e.Message; }
        })).ToArray();
        try { await Task.WhenAll(cleanup).WaitAsync(limits.StopTimeout).ConfigureAwait(false); }
        catch (TimeoutException) { }
        lock (gate)
        {
            elapsed.Stop();
            var results = tracks.Select(t =>
            {
                var format = t.Writer?.WaveFormat;
                try { t.Writer?.Dispose(); } catch (Exception e) { t.Error ??= e.Message; }
                t.Writer = null;
                return new TrackResult(t.Source, t.Path, t.Started, t.First,
                    format == null ? TimeSpan.Zero : TimeSpan.FromSeconds((double)t.Bytes / format.AverageBytesPerSecond),
                    t.Bytes, t.Ack.Task.IsCompletedSuccessfully, t.Error, t.Timing.AsReadOnly());
            }).ToArray();
            var result = new CaptureResult(Array.AsReadOnly(results), requested, elapsed.Elapsed,
                results.All(t => t.ConfirmedStopped), reason);
            resultReady.TrySetResult(result);
            return result;
        }
    }
    public async ValueTask DisposeAsync() { await StopAsync("disposed"); cancellation.Dispose(); }
    sealed class Track(AudioSourceDescriptor source)
    {
        public readonly AudioSourceDescriptor Source = source;
        public readonly TaskCompletionSource Ack = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Setup = Task.CompletedTask;
        public IAudioSampleSource? Native;
        public WaveFileWriter? Writer;
        public Action<byte[], int>? DataHandler;
        public Action<Exception?>? StopHandler;
        public string? Path, Error;
        public DateTimeOffset? Started, First;
        public bool NoStart;
        public long Bytes;
        public readonly List<byte> Pending = new();
        public readonly List<SampleTiming> Timing = new();
    }
}
