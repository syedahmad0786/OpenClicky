using OpenClicky.App.Settings;
using OpenClicky.Core.Dictation;
namespace OpenClicky.App;
internal sealed partial class TrayApplicationContext
{
    // Composition must set this only after the decoder factory uses CurrentDictationPrompt.
    private bool _dictationVocabularyReady;
    internal void SetDictationVocabularyReady() => _dictationVocabularyReady = true;

    private void ShowDictationTools() => Modal(() =>
    {
        // Explicit user open only. No history database or audio runtime is reused/created.
        if (_dictationArchive is null)
            AttachDictationArchive(new DictationTranscriptArchive(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenClicky", "dictation-transcripts.db")));
        using var owner = NativeSettings.TopMostOwner();
        using var dialog = new DictationToolsDialog(_dictationArchive!, SetNextDictationVocabulary, _dictationVocabularyReady);
        dialog.ShowDialog(owner);
        return true;
    }, false);
}
