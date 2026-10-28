using Xunit;
using NAudio.Wave;
using OpenClicky.MeetingAudio;

public sealed class CaptureTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "audio-tests-" + Guid.NewGuid().ToString("N"));
    static AudioSourceDescriptor Mic => new("mic-exact", "Selected microphone", AudioSourceKind.Microphone);
    static AudioSourceDescriptor Loop => new("render-exact", "Selected output (system-wide)", AudioSourceKind.RenderLoopback);
    static CaptureConsent Consent(params AudioSourceDescriptor[] sources) => new(sources.Select(s => new SourceConsent(s.Id,s.Kind,true,true)).ToArray());
    CaptureGroup Group(FakeFactory f, CaptureLimits? limits = null, params AudioSourceDescriptor[] sources) => new(f, sources.Length == 0 ? new[]{Mic} : sources, dir, limits);
    [Fact] public async Task ConstructorAndInvalidConsentHaveNoSideEffects()
    {
        var f = new FakeFactory(); await using var g = Group(f);
        Assert.False(Directory.Exists(dir)); Assert.Equal(0,f.Calls);
        foreach (var bad in new[]{ new CaptureConsent([]), Consent(Loop), new CaptureConsent([new(Mic.Id,Mic.Kind,false,false)]), new CaptureConsent([new("other",Mic.Kind,true,true)]) })
            await Assert.ThrowsAsync<ArgumentException>(() => g.StartAsync(bad));
        Assert.False(Directory.Exists(dir)); Assert.Equal(0,f.Calls);
    }
    [Fact] public async Task LoopbackRequiresExplicitSystemScope()
    {
        var f = new FakeFactory(); await using var g = Group(f,null,Loop);
        await Assert.ThrowsAsync<ArgumentException>(() => g.StartAsync(new CaptureConsent([new(Loop.Id,Loop.Kind,true,false)])));
        Assert.Equal(0,f.Calls);
    }
    [Fact] public async Task SourceSelectionIsCopiedAndConsentCannotSwapIt()
    {
        var sources = new[]{Mic}; var f = new FakeFactory(); await using var g = new CaptureGroup(f,sources,dir);
        sources[0] = Loop;
        await Assert.ThrowsAsync<ArgumentException>(() => g.StartAsync(Consent(Loop)));
        await g.StartAsync(Consent(Mic)); Assert.Equal(Mic,f.Selected.Single());
    }
    [Fact] public async Task PreCancelledHasNoFactoryOrFilesystemAccess()
    {
        var f = new FakeFactory(); await using var g = Group(f);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => g.StartAsync(Consent(Mic),new CancellationToken(true)));
        Assert.Equal(0,f.Calls); Assert.False(Directory.Exists(dir));
    }
    [Fact] public async Task ShortCallbacksProduceDecodableAlignedWavAndLateCallbacksAreIgnored()
    {
        var f = new FakeFactory(); await using var g = Group(f); await g.StartAsync(Consent(Mic));
        var s = f.Sources.Single(); var late = s.Snapshot();
        s.Emit([1]); s.Emit([2,3]); s.Emit([4,5]);
        var a = g.StopAsync(); var b = g.StopAsync(); Assert.Same(a,b); var r = await a;
        var t = Assert.Single(r.Tracks); Assert.True(r.ConfirmedStopped); Assert.Equal(4,t.SampleBytes);
        late?.Invoke([99,99],2);
        using var wav = new WaveFileReader(t.LocalTrackPath!); Assert.Equal(4,wav.Length); Assert.Equal(8000,wav.WaveFormat.SampleRate);
        var bytes = new byte[4]; Assert.Equal(4,wav.Read(bytes,0,4)); Assert.Equal(new byte[]{1,2,3,4},bytes);
        Assert.Equal(3,t.Timing.Count); Assert.NotNull(t.FirstCallbackAtUtc);
        await g.DisposeAsync(); Assert.Equal(1,s.Disposes); Assert.Equal(1,s.Stops);
    }
    [Fact] public async Task CancellationStopsBothSelectedTracks()
    {
        var f = new FakeFactory(); using var cancel = new CancellationTokenSource(); await using var g = Group(f,null,Mic,Loop);
        await g.StartAsync(Consent(Mic,Loop),cancel.Token); cancel.Cancel(); var r = await g.StopAsync();
        Assert.True(r.ConfirmedStopped); Assert.Equal(2,r.Tracks.Count); Assert.All(f.Sources,s => Assert.Equal(1,s.Stops));
    }
    [Fact] public async Task ArtifactBudgetBoundsTotalWavBytes()
    {
        var f = new FakeFactory(); await using var g = Group(f,new(){MaximumArtifactBytes=4096}); await g.StartAsync(Consent(Mic));
        f.Sources.Single().Emit(new byte[8192]); var r = await g.StopAsync();
        Assert.Equal("artifact-budget",r.StopReason); Assert.InRange(new FileInfo(r.Tracks[0].LocalTrackPath!).Length,1,4096);
        using var wav = new WaveFileReader(r.Tracks[0].LocalTrackPath!); Assert.Equal(0,wav.Length % wav.WaveFormat.BlockAlign);
    }
    [Fact] public async Task MissingStopAcknowledgementIsUnknownNotStopped()
    {
        var f = new FakeFactory{Acknowledge=false}; await using var g = Group(f,new(){StopTimeout=TimeSpan.FromMilliseconds(30)});
        await g.StartAsync(Consent(Mic)); var watch = System.Diagnostics.Stopwatch.StartNew(); var r = await g.StopAsync();
        Assert.False(r.ConfirmedStopped); Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2));
        f.Sources.Single().Ack(); // Release deferred cleanup; no background capture survives test.
        Assert.True(SpinWait.SpinUntil(()=> f.Sources.Single().Disposes==1,1000));
    }
    [Fact] public async Task FactoryFailureDoesNotInventTrackOrStartHardware()
    {
        var f = new FakeFactory{FailCreate=true}; await using var g = Group(f); await g.StartAsync(Consent(Mic));
        var r = await g.StopAsync(); Assert.True(r.ConfirmedStopped); Assert.Null(r.Tracks[0].LocalTrackPath); Assert.NotNull(r.Tracks[0].Error);
    }
    [Fact] public async Task StartFailureIsStoppedAndDisposed()
    {
        var f = new FakeFactory{FailStart=true}; await using var g = Group(f); await g.StartAsync(Consent(Mic));
        var r = await g.StopAsync(); Assert.NotNull(r.Tracks[0].Error); Assert.Equal(1,f.Sources.Single().Disposes);
    }
    [Fact] public async Task InvalidCallbackStopsWithoutWritingBadBytes()
    {
        var f = new FakeFactory(); await using var g = Group(f); await g.StartAsync(Consent(Mic));
        f.Sources.Single().Snapshot()?.Invoke([1],2); var r = await g.StopAsync(); Assert.Equal("write-failure",r.StopReason); Assert.Equal(0,r.Tracks[0].SampleBytes);
    }
    [Fact] public async Task DurationBoundStopsIdleLoopbackWithoutPlayback()
    {
        var f = new FakeFactory(); await using var g = Group(f,new(){MaximumDuration=TimeSpan.FromMilliseconds(40)},Loop);
        await g.StartAsync(Consent(Loop)); await Task.Delay(120); var r = await g.StopAsync();
        Assert.Equal("duration-limit",r.StopReason); Assert.Equal(0,r.Tracks[0].SampleBytes); Assert.True(r.ConfirmedStopped);
        using var wav = new WaveFileReader(r.Tracks[0].LocalTrackPath!); Assert.Equal(0,wav.Length);
    }
    [Fact] public void LimitsAreBoundedAndDefaultsAreSafe()
    {
        Assert.Equal(TimeSpan.FromMinutes(20),new CaptureLimits().MaximumDuration);
        Assert.Equal(128L*1024*1024,new CaptureLimits().MaximumArtifactBytes);
        foreach(var limits in new[]{new CaptureLimits{MaximumDuration=TimeSpan.FromMinutes(61)},new CaptureLimits{MaximumArtifactBytes=4095},new CaptureLimits{StopTimeout=TimeSpan.FromSeconds(11)}})
            Assert.Throws<ArgumentOutOfRangeException>(() => Group(new FakeFactory(),limits));
    }
    [Fact] public async Task CannotRestartOrStartAfterDisposal()
    {
        var f = new FakeFactory(); var g = Group(f); await g.DisposeAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>g.StartAsync(Consent(Mic))); Assert.Equal(0,f.Calls);
    }
    [Fact] public async Task WavCreationFailureCleansUpAcquiredSource()
    {
        var f=new FakeFactory{BeforeReturn=()=>Directory.Delete(dir,true)};
        await using var g=Group(f); await g.StartAsync(Consent(Mic));
        var r=await g.Completion; Assert.NotNull(r.Tracks[0].Error);
        Assert.Equal(0,f.Sources.Single().Starts); Assert.Equal(1,f.Sources.Single().Disposes);
    }
    [Fact] public async Task InvalidRootFailsBeforeAnyFactoryCall()
    {
        Directory.CreateDirectory(dir); var file=Path.Combine(dir,"not-a-directory"); File.WriteAllText(file,"test");
        var f=new FakeFactory(); await using var g=new CaptureGroup(f,new[]{Mic},file);
        await Assert.ThrowsAnyAsync<IOException>(()=>g.StartAsync(Consent(Mic))); Assert.Equal(0,f.Calls);
    }
    [Fact] public async Task LateFactoryReturnAfterTimeoutNeverStarts()
    {
        using var release = new ManualResetEventSlim();
        var f = new FakeFactory{CreateGate=release}; await using var g = Group(f,new(){StopTimeout=TimeSpan.FromMilliseconds(30)});
        try
        {
            await Assert.ThrowsAsync<TimeoutException>(()=>g.StartAsync(Consent(Mic)));
            Assert.False((await g.StopAsync()).ConfirmedStopped);
        }
        finally { release.Set(); }
        Assert.True(SpinWait.SpinUntil(()=>f.Sources.Count==1 && f.Sources[0].Disposes==1,1000));
        Assert.Equal(0,f.Sources.Single().Starts);
    }
    [Fact] public async Task NativeFailureEventStopsAllSources()
    {
        var f = new FakeFactory(); await using var g = Group(f,null,Mic,Loop); await g.StartAsync(Consent(Mic,Loop));
        f.Sources[0].Fail(); var r = await g.StopAsync();
        Assert.Equal("source-failure",r.StopReason); Assert.NotNull(r.Tracks[0].Error);
        Assert.All(f.Sources,s=>Assert.Equal(1,s.Disposes));
    }
    [Fact] public async Task StopFailureIsUnknownButStillDisposes()
    {
        var f = new FakeFactory{FailStop=true}; await using var g = Group(f); await g.StartAsync(Consent(Mic));
        var r=await g.StopAsync(); Assert.False(r.ConfirmedStopped); Assert.NotNull(r.Tracks[0].Error); Assert.Equal(1,f.Sources.Single().Disposes);
    }
    [Fact] public async Task IdleGapHasMonotonicTimingButNoSynthesizedPlaybackOrSamples()
    {
        var f=new FakeFactory(); await using var g=Group(f,null,Loop); await g.StartAsync(Consent(Loop));
        f.Sources.Single().Emit([0,0]); await Task.Delay(40); f.Sources.Single().Emit([0,0]);
        var t=(await g.StopAsync()).Tracks.Single(); Assert.Equal(4,t.SampleBytes);
        Assert.True(t.Timing[1].ArrivalSinceGroupStart > t.Timing[0].ArrivalSinceGroupStart);
        Assert.Equal(2,t.Timing[1].SampleByteOffset); Assert.True(t.Duration < TimeSpan.FromMilliseconds(1));
    }
    [Fact] public void ProductionTypeIsNotCompiledIntoTests()
    {
        Assert.Null(typeof(CaptureGroup).Assembly.GetType("OpenClicky.MeetingAudio.WasapiAudioSourceFactory"));
        Assert.DoesNotContain(typeof(CaptureGroup).Assembly.GetReferencedAssemblies(),a=>a.Name=="OpenClicky.MeetingAudio");
    }
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
    sealed class FakeFactory : IAudioSourceFactory
    {
        public int Calls; public bool Acknowledge=true,FailCreate,FailStart,FailStop;
        public ManualResetEventSlim? CreateGate;
        public Action? BeforeReturn;
        public readonly List<FakeSource> Sources=[]; public readonly List<AudioSourceDescriptor> Selected=[];
        public IAudioSampleSource Create(AudioSourceDescriptor s)
        {
            CreateGate?.Wait();
            lock(this) { Calls++; Selected.Add(s); if(FailCreate) throw new IOException("injected factory failure");
                var source = new FakeSource{Acknowledge=Acknowledge,FailStart=FailStart,FailStop=FailStop}; Sources.Add(source); BeforeReturn?.Invoke(); return source; }
        }
    }
    sealed class FakeSource : IAudioSampleSource
    {
        public bool Acknowledge=true,FailStart,FailStop; public int Starts,Stops,Disposes;
        public WaveFormat Format => new(8000,16,1);
        public event Action<byte[],int>? Samples;
        public event Action<Exception?>? Stopped;
        public void Start() { Interlocked.Increment(ref Starts); if(FailStart) throw new IOException("injected start failure"); }
        public void Stop() { Interlocked.Increment(ref Stops); if(FailStop) throw new IOException("injected stop failure"); if(Acknowledge) Ack(); }
        public void Ack() => Stopped?.Invoke(null);
        public void Fail() => Stopped?.Invoke(new IOException("injected native failure"));
        public void Emit(byte[] b) => Samples?.Invoke(b,b.Length);
        public Action<byte[],int>? Snapshot()=>Samples;
        public void Dispose()=>Interlocked.Increment(ref Disposes);
    }
}
