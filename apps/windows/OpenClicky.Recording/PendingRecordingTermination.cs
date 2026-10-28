using System.Collections.Concurrent;

namespace OpenClicky.Recording;

public sealed record TerminationAttempt(bool ProcessExited, string Diagnostic);

/// <summary>
/// Owns an unconfirmed encoder after recording completion. Active retains ownership even if
/// callers drop the result. RetryAsync makes one bounded attempt; false requires host/operator
/// escalation, never a claim that capture stopped. Completion waits for verified exit and cleanup.
/// No automatic capture restart and no guarantee that Windows permits termination.
/// </summary>
public sealed class PendingRecordingTermination
{
    private static readonly ConcurrentDictionary<Guid, PendingRecordingTermination> Owners = new();
    public static IReadOnlyCollection<PendingRecordingTermination> Active => Owners.Values.ToArray();
    public Guid Id { get; } = Guid.NewGuid();
    private readonly IEncoderProcess _process;
    private readonly Task? _exit;
    private readonly IRecordingFiles _files;
    private readonly string _partial;
    private readonly TimeSpan _timeout;
    private readonly object _gate = new();
    private Task? _kill;
    private Task<TerminationAttempt>? _retry;
    private readonly TaskCompletionSource<TerminationAttempt> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task<TerminationAttempt> Completion => _completion.Task;

    internal PendingRecordingTermination(IEncoderProcess process, Task? exit, Task? kill,
        IRecordingFiles files, string partial, TimeSpan timeout)
    {
        _process = process; _exit = exit; _kill = kill; _files = files; _partial = partial; _timeout = timeout;
        Owners[Id] = this;
        _ = CompleteObservationAsync();
    }

    private async Task CompleteObservationAsync()
    {
        try { _completion.TrySetResult(await WatchAsync()); }
        catch (Exception ex) { _completion.TrySetException(ex); }
    }

    private async Task<TerminationAttempt> WatchAsync()
    {
        // An unavailable/faulted exit waiter is not evidence of OS exit. Keep ownership registered.
        if (_exit == null) return new(false, "Exit observation unavailable; host/operator escalation required.");
        try { await _exit; }
        catch (Exception ex) { return new(false, "Exit observation failed; host/operator escalation required: " + ex.Message); }
        // Never dispose the process wrapper while an outstanding Kill still uses it.
        Task? kill;
        lock (_gate) kill = _kill;
        if (kill != null) { try { await kill; } catch { } }
        var diagnostic = "Process exit verified.";
        try { _files.Delete(_partial); } catch (Exception ex) { diagnostic += " Partial deletion failed; manual recovery required: " + ex.Message; }
        try { _process.Dispose(); } catch (Exception ex) { diagnostic += " Process disposal failed: " + ex.Message; }
        Owners.TryRemove(Id, out _);
        return new(true, diagnostic);
    }

    public Task<TerminationAttempt> RetryAsync()
    {
        lock (_gate)
        {
            if (_retry == null || _retry.IsCompleted) _retry = Task.Run(RetryCoreAsync);
            return _retry;
        }
    }

    private async Task<TerminationAttempt> RetryCoreAsync()
    {
        if (Completion.IsCompleted) return await Completion;
        var diagnostic = "";
        // Reuse a hung kill; do not stack new blocked threads or dispose its wrapper.
        lock (_gate)
            if (_exit?.IsCompletedSuccessfully != true && (_kill == null || _kill.IsCompleted))
                _kill = Task.Run(_process.Kill);
        if (_kill != null)
        {
            try { await _kill.WaitAsync(_timeout); }
            catch (Exception ex) { diagnostic = "Kill failed: " + ex.Message; _ = _kill.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted); }
        }
        try { return await Completion.WaitAsync(_timeout); }
        catch (TimeoutException) { return new(false, diagnostic + " Exit/cleanup unconfirmed; ownership retained; host/operator escalation required."); }
    }
}

