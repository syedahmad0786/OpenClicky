namespace OpenClicky.Core.Dictation;

/// <summary>Explicit no-keystroke multiline capability. Implementations must certify the destination,
/// retain a pre-cleanup value/selection snapshot, revalidate focus and reject stale snapshots.</summary>
public interface ISafeMultilineDictationField : IDictationField
{
    Task<FieldInsertOutcome> InsertMultilineAsync(string text, CancellationToken ct);
}

public sealed record MultilineSnapshot(string Destination, string Value, int SelectionStart, int SelectionLength);

/// <summary>Only writes a bound field value, never keys or clipboard. readCertified returns null for unknown,
/// password, terminal, non-multiline, unfocused or unavailable destinations. Certification is adapter-owned.</summary>
public static class SafeMultilineInsertion
{
    public static FieldInsertOutcome Insert(string text, MultilineSnapshot expected,
        Func<MultilineSnapshot?> readCertified, Action<string> setBoundValue, CancellationToken ct)
    {
        var attempted = false;
        try
        {
            ct.ThrowIfCancellationRequested();
            if (text.Length > 12000 || expected.SelectionStart < 0 || expected.SelectionLength < 0
                || expected.SelectionStart > expected.Value.Length - expected.SelectionLength
                || readCertified() != expected)
                return new(false, null, null, "Destination or selection changed. Formatted draft retained.");
            var value = expected.Value[..expected.SelectionStart] + text
                + expected.Value[(expected.SelectionStart + expected.SelectionLength)..];
            ct.ThrowIfCancellationRequested();
            // Repeat immediately before the bound write; no focus restoration or asynchronous gap.
            if (readCertified() != expected)
                return new(false, null, null, "Focus or destination changed. Formatted draft retained.");
            attempted = true;
            setBoundValue(value);
            var after = readCertified();
            var verified = after?.Destination == expected.Destination && after.Value == value;
            return new(verified, expected.Value, after?.Value,
                verified ? "Formatted text inserted and read back." : "Value write unverified. Formatted draft retained.", true);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return new(false, expected.Value, null, "Formatted insertion failed: " + ex.Message, attempted);
        }
    }
}
