using OpenClicky.Core.Dictation;
namespace OpenClicky.App;

internal sealed partial class TrayApplicationContext
{
    // Borrowed service: the composition root owns disposal after dictation deliveries have drained.
    private DictationTranscriptArchive? _dictationArchive;
    private string? _nextDictationName;
    private string[] _nextDictationTerms = [];

    internal void AttachDictationArchive(DictationTranscriptArchive archive) => _dictationArchive = archive;

    /// <summary>UI thread, before starting a run. Inputs must come from explicit user choices, not credentials or scraped text.
    /// Consumed once at BeginDictationSession; never changes the persistent dictionary or the running decoder.</summary>
    internal void SetNextDictationVocabulary(string? explicitName, IEnumerable<string> explicitTerms)
    {
        _nextDictationName = explicitName;
        _nextDictationTerms = explicitTerms.Take(50).ToArray();
    }

    // Shared recognizer factory must pass this exact prompt to LocalWhisperSttClient (see scoped report).
    private string? CurrentDictationPrompt() => _dictationSession is { } run
        ? run.Vocabulary.Prompt : WhisperPrompt.FromDictionary(_settings.DictionaryWords ?? []);

    private DictationArchiveSession? BeginArchiveSession()
    {
        try { return _dictationArchive?.BeginSession(); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Log("dictation_archive_unavailable=" + ex.GetType().Name); return null; }
    }

    private void SaveArchivedDictation(DictationRun run, string text, CancellationToken token)
    {
        if (token.IsCancellationRequested || run.Cancel.IsCancellationRequested || run.ArchiveSession is null) return;
        try { run.Archive?.Append(run.ArchiveSession, text); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Log("dictation_archive_save_failed=" + ex.GetType().Name); }
    }
}
