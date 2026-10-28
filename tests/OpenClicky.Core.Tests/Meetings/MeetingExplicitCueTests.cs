using OpenClicky.Core.Meetings;
namespace OpenClicky.Core.Tests.Meetings;
public sealed class MeetingExplicitCueTests
{
    static MeetingSession Session(string text) => new("fixture", "Synthetic", DateTimeOffset.UnixEpoch,
        segments: [new("segment", TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(20), text)]);
    [Theory]
    [InlineData("Action: Alex will label blue folders.")]
    [InlineData("Synthetic meeting. Action, Alex will label blue folders on Friday.")]
    [InlineData("Decision: Use blue folders. Action item: Alex will label them.")]
    [InlineData("First sentence! ACTION ITEM, Label the folders.")]
    [InlineData("First line\nAction: Label the folders.")]
    public void ExplicitSentenceCueClassifiesWholeVerbatimSource(string text)
    {
        var session = Session(text).ExtractNotes();
        var note = Assert.Single(session.Notes);
        Assert.True(note.IsAction); Assert.Equal(text, note.Text);
        Assert.Equal(session.Id, note.SessionId); Assert.Equal("segment", note.SegmentId);
        Assert.Equal(TimeSpan.FromSeconds(3), session.Segments[0].Start);
        Assert.Equal(TimeSpan.FromSeconds(20), session.Segments[0].End);
        Assert.Equal(session.Notes, session.ExtractNotes().Notes);
    }
    [Theory]
    [InlineData("We discussed action in ordinary prose.")]
    [InlineData("Our next action: consider options.")]
    [InlineData("No action: this is only a discussion.")]
    [InlineData("Not an action: label folders.")]
    [InlineData("Action: none.")]
    [InlineData("Action, no action is required.")]
    [InlineData("Action item: not needed.")]
    [InlineData("Action: cancelled.")]
    [InlineData("Action:   ")]
    [InlineData("Decision: Use blue folders.")]
    [InlineData("Decision, use blue folders.")]
    public void OrdinaryNegatedOrDecisionTextRemainsFallbackExtract(string text)
    {
        var note = Assert.Single(Session(text).ExtractNotes().Notes);
        Assert.False(note.IsAction); Assert.Equal(text, note.Text);
    }
    [Fact] public void LegacyFalseAndTrueSnapshotsRemainReadable()
    {
        foreach (var item in new[] { ("Intro. Action, label folders.", false), ("ACTION: none.", true) })
        {
            var old = Session(item.Item1);
            var reopened = new MeetingSession(old.Id, old.Title, old.CreatedAt, segments: old.Segments,
                notes: [new("old-note", old.Id, "segment", item.Item1, item.Item2)]);
            Assert.Equal(item.Item2, Assert.Single(reopened.Notes).IsAction);
        }
    }
    [Fact] public void ForgedPositiveLabelWithoutCueRejected()
    {
        var s = Session("Ordinary discussion.");
        Assert.Throws<ArgumentException>(() => new MeetingSession(s.Id, s.Title, s.CreatedAt,
            segments: s.Segments, notes: [new("n", s.Id, "segment", s.Segments[0].Text, true)]));
    }
}
