using OpenClicky.Recording;
using Xunit;

public class RecorderTests
{
    internal static string Root() => Path.Combine(Path.GetTempPath(), "recording-review.partial.mp4", Guid.NewGuid().ToString("N"));
    internal static RecordingRequest Fixture() => new(true, null, null, null, true, TimeSpan.FromSeconds(1), 4000000);

    [Fact]
    public async Task FakeLauncherIsTheOnlyLifecycleBoundary()
    {
        var fake = new FakeLauncher();
        var recorder = new FfmpegRecorder(Environment.ProcessPath!, Root(), fake, new RecordingFiles(), TimeSpan.FromMilliseconds(50));
        await using var session = await recorder.StartAsync(Fixture());
        await session.CancelAsync();
        Assert.Equal(RecordingStatus.Cancelled, (await session.Completion).Status);
        Assert.True(fake.Process.Killed);
    }
}

internal sealed class FakeLauncher : IEncoderLauncher
{
    internal FakeProcess Process = new();
    internal Action<string>? Started;
    public IEncoderProcess Launch(string executable, IReadOnlyList<string> arguments)
    {
        Started?.Invoke(arguments[^1]);
        return Process;
    }
}

internal sealed class FakeProcess : IEncoderProcess
{
    internal readonly TaskCompletionSource Done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal bool Killed, Disposed, KillFails, BlockStop, BlockError;
    internal Action? KillAction;
    internal int KillCount, DisposeCount;
    public Task Exit => Done.Task;
    public int ExitCode { get; set; }
    public Task<string> ReadErrorAsync() => BlockError ? new TaskCompletionSource<string>().Task : Task.FromResult("fake diagnostic");
    public Task StopAsync() { if (BlockStop) return new TaskCompletionSource().Task; Done.TrySetResult(); return Task.CompletedTask; }
    public void Kill() { Interlocked.Increment(ref KillCount); KillAction?.Invoke(); Killed = true; if (KillFails) throw new IOException("kill fault"); Done.TrySetResult(); }
    public void Dispose() { Interlocked.Increment(ref DisposeCount); Disposed = true; }
}
