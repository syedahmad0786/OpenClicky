using OpenClicky.Core.Dictation;
namespace OpenClicky.Core.Tests;
public sealed class DictationArchiveTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "dictation-test-" + Guid.NewGuid());
    private DateTimeOffset now = DateTimeOffset.Parse("2026-10-28T12:00:00Z");
    private DictationTranscriptArchive Open() => new(Path.Combine(dir, "archive.db"), () => now);
    [Fact] public void OffByDefaultAndNoTextSaved() { using var a=Open(); Assert.Null(a.BeginSession()); Assert.Empty(a.Read()); }
    [Fact] public void RevocationAcrossInstancesRejectsStaleSessions() { using var a=Open(); a.SetEnabled(true); var session=a.BeginSession()!; Assert.True(a.Append(session,"synthetic")); using var b=Open(); b.SetEnabled(false); b.SetEnabled(true); Assert.False(a.Append(session,"stale")); Assert.Empty(b.Read()); }
    [Fact] public void ClearInvalidatesOutstandingSession() { using var a=Open(); a.SetEnabled(true); var s=a.BeginSession()!; a.Clear(); Assert.False(a.Append(s,"stale")); }
    [Fact] public void ExactFourteenDayBoundaryAndClockRollbackDoNotResurrect() { using var a=Open(); a.SetEnabled(true); var s=a.BeginSession()!; a.Append(s,"expired"); now=now.AddDays(14); Assert.Empty(a.Read()); now=now.AddDays(-1); Assert.False(a.Append(s,"late completion")); Assert.Empty(a.Read()); }
    [Fact] public void OversizedAndEmptyTextRejected() { using var a=Open(); a.SetEnabled(true); var s=a.BeginSession()!; Assert.False(a.Append(s," ")); Assert.False(a.Append(s,new string('x',DictationTranscriptArchive.MaxTextLength+1))); }
    [Fact] public void BoundedNewestFirstAndPersistent() { using(var a=Open()) { a.SetEnabled(true); var s=a.BeginSession()!; for(int i=0;i<DictationTranscriptArchive.MaxEntries+3;i++) a.Append(s,"synthetic "+i); } using var b=Open(); Assert.Equal(DictationTranscriptArchive.MaxEntries,b.Read().Count); Assert.Equal("synthetic 502",b.Read()[0].Text); }
    public void Dispose() { if(Directory.Exists(dir)) Directory.Delete(dir,true); }
}
public sealed class DictationSessionVocabularyTests
{
    [Fact] public void ExplicitTermsOnlyBoundedDeduplicatedAndNoMutation() { var words=new[]{"Acme"}; var v=DictationSessionVocabulary.Create(words,"Jane Doe",new[]{"ACME","Postgres","bad\ntext","<|token|>"}); Assert.Equal("Acme, Jane Doe, Postgres",v.Prompt); Assert.Equal("Acme",words[0]); Assert.Equal(v.Prompt,v.DecodeOptions("en").Prompt); }
    [Fact] public void NewSessionHasNoPreviousTerms() { _=DictationSessionVocabulary.Create([],"Jane",["Acme"]); Assert.Null(DictationSessionVocabulary.Create([],null,[]).Prompt); }
    [Fact] public void PromptBoundAndEchoUseExactSessionPrompt() { var v=DictationSessionVocabulary.Create([],null,Enumerable.Range(0,100).Select(i=>"Term"+i)); Assert.True(v.Prompt!.Length<=WhisperPrompt.MaxLength); Assert.True(v.IsEcho(v.Prompt)); Assert.False(v.IsEcho("Actual spoken words")); }
}
