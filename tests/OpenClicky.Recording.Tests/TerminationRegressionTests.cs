using System.Reflection;
using OpenClicky.Recording;
using Xunit;

public class TerminationRegressionTests
{
    [Fact]
    public async Task CompletedDisposeCannotDeadlockCancellationWaitingForGate()
    {
        var fake = new FakeLauncher();
        using var token = new CancellationTokenSource();
        var session = await new FfmpegRecorder(Environment.ProcessPath!, RecorderTests.Root(), fake,
            new RecordingFiles(), TimeSpan.FromMilliseconds(30)).StartAsync(RecorderTests.Fixture(), token.Token);
        fake.Process.Done.TrySetResult();
        await session.Completion;
        var gate = typeof(RecordingSession).GetField("_gate", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(session)!;
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Dedicated background threads ensure a regression cannot hang the test host.
        var disposer = new Thread(() =>
        {
            try
            {
                Task disposal;
                lock (gate)
                {
                    var callback = new Thread(() => token.Cancel()) { IsBackground = true };
                    callback.Start();
                    Assert.True(SpinWait.SpinUntil(() => (callback.ThreadState & ThreadState.WaitSleepJoin) != 0, 1000));
                    disposal = session.DisposeAsync().AsTask();
                }
                disposal.GetAwaiter().GetResult();
                finished.TrySetResult();
            }
            catch (Exception e) { finished.TrySetException(e); }
        }) { IsBackground = true };
        disposer.Start();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task FailedKillMustNotReportCancellationOrDisposeLiveProcess()
    {
        var fake = new FakeLauncher();
        fake.Process.KillFails = true;
        var session = await new FfmpegRecorder(Environment.ProcessPath!, RecorderTests.Root(), fake,
            new RecordingFiles(), TimeSpan.FromMilliseconds(30)).StartAsync(RecorderTests.Fixture());
        await session.CancelAsync();
        var result = await session.Completion.WaitAsync(TimeSpan.FromSeconds(2));
        try
        {
            Assert.Equal("TerminationFailed", result.Status.ToString());
            Assert.False(fake.Process.Disposed);
        }
        finally { fake.Process.KillFails = false; fake.Process.Done.TrySetResult(); }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetainedOwnershipSupportsRetryOrLateExit(bool lateExit)
    {
        var root = RecorderTests.Root();
        var fake = new FakeLauncher { Started = p => File.WriteAllText(p, "fake") };
        fake.Process.KillFails = true;
        var session = await new FfmpegRecorder(Environment.ProcessPath!, root, fake,
            new RecordingFiles(), TimeSpan.FromMilliseconds(30)).StartAsync(RecorderTests.Fixture());
        await session.CancelAsync();
        var result = await session.Completion;
        Assert.False(result.ProcessExited);
        Assert.Equal(RecordingStatus.TerminationFailed, result.Status);
        var owner = Assert.IsType<PendingRecordingTermination>(result.PendingTermination);
        Assert.Contains(owner, PendingRecordingTermination.Active);
        await Task.WhenAll(session.DisposeAsync().AsTask(), session.DisposeAsync().AsTask());
        Assert.False(fake.Process.Disposed);
        Assert.Single(Directory.GetFiles(root));
        Assert.False((await owner.RetryAsync().WaitAsync(TimeSpan.FromSeconds(2))).ProcessExited);
        fake.Process.KillFails = false;
        if (lateExit) fake.Process.Done.TrySetResult();
        else Assert.True((await owner.RetryAsync().WaitAsync(TimeSpan.FromSeconds(2))).ProcessExited);
        Assert.True((await owner.Completion.WaitAsync(TimeSpan.FromSeconds(2))).ProcessExited);
        Assert.DoesNotContain(owner, PendingRecordingTermination.Active);
        Assert.Equal(1, fake.Process.DisposeCount);
        Assert.Empty(Directory.GetFiles(root));
        Assert.True((await owner.RetryAsync()).ProcessExited);
        Assert.Equal(1, fake.Process.DisposeCount);
        Assert.False(result.ProcessExited); // immutable completion snapshot, not retroactive success
    }

    [Fact]
    public async Task HungKillIsNotDuplicatedOrDisposedAndRetryIsBounded()
    {
        using var release = new ManualResetEventSlim();
        var fake = new FakeLauncher();
        fake.Process.KillAction = () => release.Wait();
        var session = await new FfmpegRecorder(Environment.ProcessPath!, RecorderTests.Root(), fake,
            new RecordingFiles(), TimeSpan.FromMilliseconds(30)).StartAsync(RecorderTests.Fixture());
        try
        {
            await session.CancelAsync().WaitAsync(TimeSpan.FromSeconds(2));
            var owner = (await session.Completion).PendingTermination!;
            Assert.NotNull(owner);
            var attempts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => owner.RetryAsync()));
            Assert.All(attempts, a => Assert.False(a.ProcessExited));
            Assert.Equal(1, fake.Process.KillCount);
            Assert.False(fake.Process.Disposed);
            release.Set();
            Assert.True((await owner.Completion.WaitAsync(TimeSpan.FromSeconds(2))).ProcessExited);
            Assert.Equal(1, fake.Process.DisposeCount);
        }
        finally { release.Set(); await session.DisposeAsync(); }
    }}
