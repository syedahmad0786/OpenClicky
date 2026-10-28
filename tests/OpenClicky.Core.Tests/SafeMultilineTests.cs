using OpenClicky.Core.Dictation;
namespace OpenClicky.Core.Tests;
public class SafeMultilineTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void UnsafeOrStaleDestinationGetsNoInput(bool certified, bool stale, bool focusChanged)
    {
        var original = new MultilineSnapshot("destination", "before", 6, 0);
        var writes = new List<string>();
        var outcome = SafeMultilineInsertion.Insert("\nfirst\nsecond", original,
            () => !certified || focusChanged ? null : stale ? original with { Value = "changed" } : original,
            writes.Add, default);
        Assert.False(outcome.Verified);
        Assert.False(outcome.InputSent);
        Assert.Empty(writes);
    }
    [Fact]
    public void CertifiedValueWritePreservesFormattingAndVerifiesWholeValue()
    {
        var current = new MultilineSnapshot("destination", "Hello OLD!", 6, 3);
        var writes = new List<string>();
        var result = SafeMultilineInsertion.Insert("one\ntwo", current, () => current,
            value => { writes.Add(value); current = current with { Value = value }; }, default);
        Assert.True(result.Verified);
        Assert.Equal(new[] { "Hello one\ntwo!" }, writes);
    }
    [Fact]
    public void WrongReadbackIsNotVerified()
    {
        var current = new MultilineSnapshot("destination", "", 0, 0);
        var result = SafeMultilineInsertion.Insert("one\ntwo", current, () => current, _ => {}, default);
        Assert.False(result.Verified);
        Assert.True(result.InputSent);
    }
    private sealed class Field(bool certified) : ISafeMultilineDictationField
    {
        public List<string> LegacyReceipts { get; } = [];
        public List<string> ValueReceipts { get; } = [];
        public Task<DictationFieldContext?> ReadContextAsync(CancellationToken ct) =>
            Task.FromResult<DictationFieldContext?>(new("fake", null, "", "", "", false));
        public Task<FieldInsertOutcome> InsertAsync(string text, CancellationToken ct)
        { LegacyReceipts.Add(text); return Task.FromResult(new FieldInsertOutcome(true, "", text, "legacy")); }
        public Task<FieldInsertOutcome> InsertMultilineAsync(string text, CancellationToken ct)
        {
            if (certified) ValueReceipts.Add(text);
            return Task.FromResult(new FieldInsertOutcome(certified, "", certified ? text : null, "fake value", certified));
        }
    }
    private sealed class Cleaner : IDictationCleaner
    {
        public Task<string?> CleanAsync(string raw, DictationFieldContext? context, IReadOnlyList<string> dictionary, CancellationToken ct)
            => Task.FromResult<string?>("Hi Sam,\n\n- First item\n- Second item\n\nThanks!");
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CleanupFormattingNeverUsesKeyboardOrTerminalPaste(bool certified)
    {
        var field = new Field(certified);
        string? draft = null;
        var result = await DictationFlow.DeliverAsync("write my email please", field, new Cleaner(),
            new(true, []), text => draft = text, default);
        Assert.Empty(field.LegacyReceipts);
        Assert.Equal("Hi Sam,\n\n- First item\n- Second item\n\nThanks!", result.Text);
        Assert.Equal(certified ? DictationDeliveryKind.Inserted : DictationDeliveryKind.Clipboard, result.Kind);
        if (certified) { Assert.Single(field.ValueReceipts); Assert.Null(draft); }
        else { Assert.Empty(field.ValueReceipts); Assert.Equal(result.Text, draft); }
    }
    [Fact]
    public void FocusChangeImmediatelyBeforeWriteHasZeroReceipts()
    {
        var captured = new MultilineSnapshot("native", "", 0, 0);
        var reads = 0;
        var writes = new List<string>();
        var result = SafeMultilineInsertion.Insert("list\nitem", captured,
            () => ++reads == 1 ? captured : null, writes.Add, default);
        Assert.Empty(writes);
        Assert.False(result.InputSent);
    }}
