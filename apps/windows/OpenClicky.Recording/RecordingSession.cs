using System.Diagnostics;
using System.Text;

namespace OpenClicky.Recording;

/// <summary>
/// Cancellation wins until the locked terminal/publication commit begins. After that commit,
/// cancel/stop/dispose do not change the result or delete published media. Limits bound final
/// artifacts, not transient disk use. Recovery is unsupported: orphan partials must never be
/// auto-published or used to restart capture; caller may explicitly inspect/delete them offline.
/// </summary>
public sealed class RecordingSession : IAsyncDisposable
{
    private readonly IEncoderProcess _process;
    private readonly IRecordingFiles _files;
    private readonly string _partial, _final;
    private readonly RecordingRequest _request;
    private readonly TimeSpan _timeout;
    private readonly object _gate = new();
    private readonly StringBuilder _diagnostic = new();
    private readonly CancellationTokenRegistration _registration;
    private readonly TaskCompletionSource _cancelSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _cancel, _terminal;
    private Task? _stop, _dispose, _kill;
    public Task<RecordingResult> Completion { get; }

    internal RecordingSession(IEncoderProcess process, string partial, string final,
        RecordingRequest request, CancellationToken token, IRecordingFiles files, TimeSpan timeout)
    {
        _process = process; _partial = partial; _final = final;
        _request = request; _files = files; _timeout = timeout;
        _registration = token.Register(RequestCancel);
        Completion = ObserveAsync();
    }

    private void Note(string text)
    {
        lock (_gate)
            if (_diagnostic.Length < 8192)
                _diagnostic.Append(text.AsSpan(0, Math.Min(text.Length, 8192 - _diagnostic.Length)));
    }

    private void RequestCancel()
    {
        lock (_gate)
        {
            if (_terminal) return;
            _cancel = true;
            _cancelSignal.TrySetResult();
        }
    }

    private async Task KillAsync()
    {
        try { if (_kill == null || _kill.IsCompleted) _kill = Task.Run(_process.Kill); await _kill.WaitAsync(_timeout); }
        catch (Exception ex) { Note(" Kill failed: " + ex.Message); if (_kill != null) _ = _kill.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted); }
    }

    private async Task<bool> Bounded(Task task, string operation)
    {
        try { await task.WaitAsync(_timeout); return true; }
        catch (Exception ex)
        {
            Note(" " + operation + " failed: " + ex.Message);
            // Observe faults of operations that may outlive their timeout.
            _ = task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            return false;
        }
    }

    private async Task<RecordingResult> ObserveAsync()
    {
        var status = RecordingStatus.Failed;
        var exitCode = -1;
        string? media = null;
        Task? exit = null;
        Task<string>? drain = null;
        var reaped = false;
        PendingRecordingTermination? pending = null;
        try
        {
            exit = _process.Exit; // Exactly one waiter for the entire session.
            drain = _process.ReadErrorAsync();
            var clock = Stopwatch.StartNew();
            while (!exit.IsCompleted)
            {
                if (_cancelSignal.Task.IsCompleted) break;
                if (clock.Elapsed > _request.MaxDuration + TimeSpan.FromSeconds(10)
                    || _files.Length(_partial) > _request.MaxBytes)
                {
                    status = RecordingStatus.LimitExceeded;
                    break;
                }
                await Task.WhenAny(exit, _cancelSignal.Task, Task.Delay(50));
            }
            if (!exit.IsCompleted) await KillAsync();
            reaped = await Bounded(exit, "reap");
            if (reaped) exitCode = _process.ExitCode;
            if (await Bounded(drain, "stderr drain")) Note(await drain);
            lock (_gate)
            {
                // This lock is the terminal/publication linearization point.
                if (_cancel) status = RecordingStatus.Cancelled;
                else if (status != RecordingStatus.LimitExceeded)
                    status = reaped && exitCode == 0 ? RecordingStatus.Completed : RecordingStatus.Failed;
                _terminal = true;
                if (status == RecordingStatus.Completed)
                {
                    var length = _files.Length(_partial);
                    if (length > _request.MaxBytes) status = RecordingStatus.LimitExceeded;
                    else if (length <= 0) status = RecordingStatus.Failed;
                    else { _files.Publish(_partial, _final); media = _final; }
                }
            }
        }
        catch (Exception ex) { status = RecordingStatus.Failed; Note(" Session failure: " + ex.Message); }
        finally
        {
            lock (_gate) _terminal = true;
            if (!reaped)
            {
                await KillAsync();
                if (exit != null) reaped = await Bounded(exit, "cleanup reap");
            }
            if (media == null && reaped)
            {
                try { _files.Delete(_partial); }
                catch (Exception ex) { Note(" Partial deletion failed; manual recovery required: " + ex.Message); }
            }
            if (reaped && (_kill == null || _kill.IsCompleted))
            {
                try { _process.Dispose(); }
                catch (Exception ex) { Note(" Process disposal failed: " + ex.Message); }
            }
            else
            {
                if (!reaped) status = RecordingStatus.TerminationFailed;
                Note(" Ownership retained; retry termination or escalate to host/operator. Partial retained until verified exit.");
                pending = new PendingRecordingTermination(_process, exit, _kill, _files, _partial, _timeout);
            }
        }
        lock (_gate) return new(status, exitCode, media, _request, _diagnostic.ToString()) { ProcessExited = reaped, PendingTermination = pending };
    }

    public Task StopAsync()
    {
        lock (_gate) return _stop ??= StopCoreAsync();
    }

    private async Task StopCoreAsync()
    {
        if (Completion.IsCompleted) { await Completion; return; }
        Task stop;
        try { stop = _process.StopAsync(); }
        catch (Exception ex) { Note(" stdin failed: " + ex.Message); stop = Task.CompletedTask; }
        if (!await Bounded(stop, "stdin")) RequestCancel();
        if (!await Bounded(Completion, "stop")) RequestCancel();
        await Completion;
    }

    public async Task CancelAsync() { RequestCancel(); await Completion; }

    public ValueTask DisposeAsync()
    {
        // Never execute the disposal body inline under _gate: registration disposal can wait
        // for a token callback that itself needs _gate, even when Completion is already done.
        lock (_gate) return new(_dispose ??= Task.Run(DisposeCoreAsync));
    }

    private async Task DisposeCoreAsync()
    {
        try { await CancelAsync(); }
        finally { _registration.Dispose(); }
    }
}
