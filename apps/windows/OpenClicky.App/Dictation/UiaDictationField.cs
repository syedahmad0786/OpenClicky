using OpenClicky.Agent;
using OpenClicky.Core.Dictation;
using OpenClicky.Core.Work;

namespace OpenClicky.App;

/// <summary>The captured field over UI Automation: a 400 ms context read, and a verified insert only while it still has focus. The insert
/// holds the desktop lease (holder "talk") so a job's input waits; a job that keeps the screen past a short wait leaves it unverified
/// (the text then goes to the clipboard).</summary>
internal sealed class UiaDictationField(DictationTarget target, IAgentActionExecutor executor, Func<IEnumerable<string>> exclusions, DesktopLease lease) : ISafeMultilineDictationField
{
    private static readonly TimeSpan ContextBudget = TimeSpan.FromMilliseconds(400);

    private MultilineSnapshot? _multiline;

    public async Task<DictationFieldContext?> ReadContextAsync(CancellationToken ct)
    {
        _multiline = target.CaptureSafeMultiline(exclusions());
        if (_multiline is { } captured)
            return DictationFieldContext.FromValue(target.AppTitle, null, captured.Value,
                captured.SelectionStart, captured.SelectionLength, singleLine: false);
        return await DictationContextReader.ReadAsync(target, ContextBudget, ct).ConfigureAwait(false);
    }

    public async Task<FieldInsertOutcome> InsertMultilineAsync(string text, CancellationToken ct)
    {
        var captured = _multiline;
        _multiline = null; // one delivery only; a later phrase must capture fresh context
        if (captured is null) return new(false, null, null, "No certified multiline field. Formatted draft retained.");
        using var screen = await lease.TryAcquireAsync(DesktopLease.TalkHolder, DesktopLease.TalkWait, ct).ConfigureAwait(false);
        if (screen is null) return new(false, null, null, TrayApplicationContext.ScreenBusyForText);
        return target.InsertSafeMultiline(text, captured, ct, exclusions());
    }

    public async Task<FieldInsertOutcome> InsertAsync(string text, CancellationToken ct)
    {
        using var screen = await lease.TryAcquireAsync(DesktopLease.TalkHolder, DesktopLease.TalkWait, ct).ConfigureAwait(false);
        if (screen is null) return new(false, null, null, TrayApplicationContext.ScreenBusyForText);
        var result = await target.InsertAsync(text, executor, ct, requireCurrentFocus: true, exclusions: exclusions()).ConfigureAwait(false);
        return new(result.Verified, result.ValueBefore, result.FinalText, result.Message, result.InputAttempted);
    }
}
