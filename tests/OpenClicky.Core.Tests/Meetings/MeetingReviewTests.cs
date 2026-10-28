using OpenClicky.Core.Meetings;
namespace OpenClicky.Core.Tests.Meetings;

public sealed class MeetingReviewTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "meeting-review-" + Guid.NewGuid().ToString("N"));
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-10-28T00:00:00Z");
    private MeetingStore Store() => new(Path.Combine(root, "fixture.db"));
    private static MeetingSession Session(string id = "s", DateTimeOffset? expires = null) => new(id, "Fixture", At, expires);
    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }

    [Fact]
    public void DeletedIdCannotBeRecreatedEvenAfterReopen()
    {
        var stale = Session();
        Store().Save(stale);
        Assert.True(Store().Delete("s"));
        Assert.Throws<InvalidOperationException>(() => Store().Save(stale));
        Assert.Null(Store().Get("s"));
    }

    [Fact]
    public void PurgedIdCannotBeRecreated()
    {
        var stale = Session(expires: At.AddDays(1));
        Store().Save(stale);
        Assert.Equal(1, Store().PurgeExpired(At.AddDays(1)));
        Assert.Throws<InvalidOperationException>(() => Store().Save(stale));
    }

    [Fact]
    public void AggregateBudgetRejectsPreviouslyLegalHugeSnapshot()
    {
        Assert.Throws<ArgumentException>(() => new MeetingSession("s", "t", At, segments:
            Enumerable.Range(0, 100).Select(i => new TranscriptSegment("s" + i, TimeSpan.Zero, TimeSpan.FromSeconds(1), new string('x', 16000)))));
    }

    [Fact]
    public void MarkdownDoesNotCorruptQuoteEntities()
    {
        var session = new MeetingSession("s", "O'Brien & اردو", At);
        var md = MeetingExport.Markdown(session, At);
        Assert.DoesNotContain("&\\#", md);
        Assert.Contains("&amp;", md);
    }
    [Fact]
    public async Task ConcurrentSnapshotsHaveExactlyOneWinner()
    {
        var original = Session();
        var saved = Store().Create(original);
        Assert.Equal(0, original.Revision);
        Assert.Equal(1, saved.Revision);
        var stale = Store().Get("s")!;
        using var gate = new ManualResetEventSlim(false);
        Task<bool> Attempt(MeetingSession snapshot) => Task.Run(() =>
        {
            gate.Wait();
            try { Store().Update(snapshot); return true; }
            catch (InvalidOperationException) { return false; }
        });
        var first = Attempt(saved);
        var second = Attempt(stale);
        gate.Set();
        var results = await Task.WhenAll(first, second);
        Assert.Single(results, x => x);
        Assert.Equal(2, Store().Get("s")!.Revision);
        Assert.Throws<InvalidOperationException>(() => Store().Create(original));
    }

    [Fact]
    public void SourceDeletionIsAtomicRevisionCheckedAndDoesNotResurrect()
    {
        var segment = new TranscriptSegment("a", TimeSpan.Zero, TimeSpan.FromSeconds(1), "ACTION: fixture");
        var saved = Store().Create(new MeetingSession("s", "t", At, segments: new[] { segment }).ExtractNotes());
        var deleted = Store().DeleteSource("s", "a", saved.Revision);
        Assert.Empty(deleted.Segments);
        Assert.Empty(Store().Get("s")!.Notes);
        Assert.Single(saved.Segments);
        Assert.Throws<InvalidOperationException>(() => Store().Update(saved));
        Assert.Throws<InvalidOperationException>(() => Store().DeleteSource("s", "a", saved.Revision));
        Store().Delete("s");
        Assert.Throws<InvalidOperationException>(() => Store().Update(deleted));
    }

    [Fact]
    public void PersistedLifecycleAndConsentCannotRewindOrChange()
    {
        var draft = Store().Create(Session());
        var recording = Store().Update(draft.StartRecording(new(At, "synthetic")));
        Assert.Throws<InvalidOperationException>(() => Store().Update(new("s", "t", At, revision: recording.Revision)));
        Assert.Throws<InvalidOperationException>(() => Store().Update(new("s", "t", At, state: MeetingState.Recording,
            consent: new(At, "changed"), revision: recording.Revision)));
        var complete = Store().Update(recording.Complete());
        Assert.Equal(MeetingState.Completed, Store().Get("s")!.State);
        Assert.Throws<InvalidOperationException>(() => Store().Update(new("s", "t", At, state: MeetingState.Recording,
            consent: complete.Consent, revision: complete.Revision)));
        var imported = Store().Create(new("imported", "t", At, state: MeetingState.Completed, origin: MeetingOrigin.Imported));
        Assert.Null(imported.Consent);
        Assert.Equal(MeetingOrigin.Imported, Store().Get("imported")!.Origin);
        Assert.Throws<ArgumentException>(() => new MeetingSession("bad", "t", At, state: MeetingState.Completed));
    }

    [Fact]
    public void SerializedBudgetFailurePreservesExistingSnapshot()
    {
        var saved = Store().Create(Session());
        var segments = Enumerable.Range(0, 10000).Select(i => new TranscriptSegment("a" + i.ToString().PadLeft(99, '0'),
            TimeSpan.Zero, TimeSpan.FromSeconds(1), "x")).ToArray();
        var tooLarge = new MeetingSession("s", "t", At, segments: segments, revision: saved.Revision).ExtractNotes();
        Assert.Throws<ArgumentException>(() => Store().Update(tooLarge));
        Assert.Equal(saved.Revision, Store().Get("s")!.Revision);
        Assert.Empty(Store().Get("s")!.Segments);
    }

    [Fact]
    public void SearchMaterializationHasAggregateByteBudget()
    {
        var segments = Enumerable.Range(0, 15).Select(i => new TranscriptSegment("a" + i,
            TimeSpan.Zero, TimeSpan.FromSeconds(1), new string('中', 16000))).ToArray();
        for (var i = 0; i < 6; i++) Store().Create(new("s" + i, "Fixture", At, segments: segments));
        var results = Store().Search("Fixture", 100);
        Assert.InRange(results.Count, 1, 5);
        Assert.All(results, x => Assert.True(x.Revision > 0));
    }

    [Fact]
    public void QuoteUnicodeAndControlLinkFidelity()
    {
        const string text = "O'Brien \"quoted\" اردو 😀 & [x](javascript:evil)\nnext\tline";
        var session = new MeetingSession("s", "t", At, segments: new[] {
            new TranscriptSegment("a", TimeSpan.Zero, TimeSpan.FromSeconds(1), text) });
        using var json = System.Text.Json.JsonDocument.Parse(MeetingExport.Json(session, At));
        Assert.Equal(text, json.RootElement.GetProperty("session").GetProperty("Segments")[0].GetProperty("Text").GetString());
        var markdown = MeetingExport.Markdown(session, At);
        Assert.DoesNotContain("&\\#", markdown);
        Assert.Contains("اردو", markdown);
        Assert.Contains("😀", markdown);
        Assert.DoesNotContain("[x](javascript:", markdown);
        Assert.Throws<ArgumentException>(() => new MeetingSession("s", "bad\u0001", At));
    }}


