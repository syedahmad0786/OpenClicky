namespace OpenClicky.Core.Dictation;

/// <summary>Immutable, explicit per-session vocabulary. Never reads credentials, field content or history.
/// Pass Prompt to the existing LocalWhisperSttClient and use this same snapshot for echo rejection.</summary>
public sealed class DictationSessionVocabulary
{
    private DictationSessionVocabulary(string? prompt) => Prompt=prompt;
    public string? Prompt { get; }
    public WhisperDecodeOptions DecodeOptions(string language) => new(language,Prompt);
    public bool IsEcho(string transcript) => WhisperPrompt.IsEcho(transcript,Prompt);
    public static DictationSessionVocabulary Create(IEnumerable<string> dictionary, string? explicitName, IEnumerable<string> explicitKeyterms)
    {
        var terms=new List<string>(); var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Bounded input and plain lexical terms only; no raw surrounding text or instruction prompt is ingested.
        foreach(var raw in dictionary.Take(50).Concat(new[]{explicitName ?? ""}).Concat(explicitKeyterms.Take(50)))
        {
            if(raw is null || raw.Any(char.IsControl)) continue;
            var term=raw.Trim();
            if(term.Length is <1 or >60 || !term.Any(char.IsLetterOrDigit) || term.Any(c=>!char.IsLetterOrDigit(c) && c is not (' ' or '-' or '\'' or '’' or '.'))) continue;
            if(seen.Add(term)) terms.Add(term);
            if(terms.Count==50) break;
        }
        return new(WhisperPrompt.FromDictionary(terms));
    }
}
