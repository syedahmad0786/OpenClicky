namespace OpenClicky.Core.Meetings;

public enum MeetingState { Draft, Recording, Completed }
public enum MeetingOrigin { Local, Imported }
public sealed record MeetingConsent(DateTimeOffset GrantedAt, string Sources);
public sealed record TranscriptSegment(string Id, TimeSpan Start, TimeSpan End, string Text);
public sealed record MeetingNote(string Id, string SessionId, string SegmentId, string Text, bool IsAction);

/// <summary>Immutable validated snapshot. Revision zero means not yet persisted.</summary>
public sealed class MeetingSession
{
    public const int MaxAggregateTextCharacters = 256_000;
    public const int MaxItems = 10_000;
    public string Id { get; }
    public string Title { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset? ExpiresAt { get; }
    public MeetingState State { get; }
    public MeetingOrigin Origin { get; }
    public long Revision { get; }
    public MeetingConsent? Consent { get; }
    public IReadOnlyList<TranscriptSegment> Segments { get; }
    public IReadOnlyList<MeetingNote> Notes { get; }

    public MeetingSession(string id, string title, DateTimeOffset createdAt, DateTimeOffset? expiresAt = null,
        MeetingState state = MeetingState.Draft, MeetingConsent? consent = null,
        IEnumerable<TranscriptSegment>? segments = null, IEnumerable<MeetingNote>? notes = null,
        long revision = 0, MeetingOrigin origin = MeetingOrigin.Local)
    {
        ValidateId(id);
        ValidateText(title, 500);
        if (!Enum.IsDefined(state) || !Enum.IsDefined(origin) || expiresAt <= createdAt || revision < 0)
            throw new ArgumentException("Invalid lifecycle, retention or revision.");
        if (origin == MeetingOrigin.Imported && (state != MeetingState.Completed || consent is not null))
            throw new ArgumentException("Imported records must be completed and cannot attest local recording consent.");
        if (origin == MeetingOrigin.Local && ((state != MeetingState.Draft && consent is null) || (state == MeetingState.Draft && consent is not null)))
            throw new ArgumentException("Local recording/completion requires consent; drafts cannot attest recording consent.");
        if (consent is not null)
        {
            ValidateText(consent.Sources, 2000);
            if (consent.GrantedAt < createdAt) throw new ArgumentException("Consent predates session.");
        }

        var total = title.Length + (consent?.Sources.Length ?? 0);
        var sources = new List<TranscriptSegment>();
        var byId = new Dictionary<string, TranscriptSegment>(StringComparer.Ordinal);
        foreach (var segment in segments ?? [])
        {
            if (segment is null) throw new ArgumentException("Null segment.");
            ValidateId(segment.Id);
            ValidateText(segment.Text, 16_000);
            if (sources.Count >= MaxItems || segment.Start < TimeSpan.Zero || segment.End <= segment.Start ||
                segment.End > TimeSpan.FromDays(7) || !byId.TryAdd(segment.Id, segment))
                throw new ArgumentException("Invalid or duplicate segment.");
            AddText(ref total, segment.Text.Length);
            sources.Add(segment);
        }
        var extracts = new List<MeetingNote>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var note in notes ?? [])
        {
            if (note is null) throw new ArgumentException("Null note.");
            ValidateId(note.Id);
            if (extracts.Count >= MaxItems || !ids.Add(note.Id) || note.SessionId != id ||
                note.SegmentId is null || !byId.TryGetValue(note.SegmentId, out var source) ||
                note.Text != source.Text || (note.IsAction && !IsActionText(note.Text) && !LegacyActionText(note.Text)))
                throw new ArgumentException("Notes require same-session verbatim sources and literal action markers.");
            AddText(ref total, note.Text.Length);
            extracts.Add(note);
        }
        Id = id;
        Title = title;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        State = state;
        Consent = consent;
        Origin = origin;
        Revision = revision;
        Segments = sources.AsReadOnly();
        Notes = extracts.AsReadOnly();
    }

    private static void AddText(ref int total, int count)
    {
        total += count;
        if (total > MaxAggregateTextCharacters) throw new ArgumentException("Aggregate text budget exceeded.");
    }

    internal static void ValidateId(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 100 || id.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
            throw new ArgumentException("Invalid identifier.");
    }

    internal static void ValidateText(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > max || text.Any(c => char.IsControl(c) && c is not '\n' and not '\r' and not '\t'))
            throw new ArgumentException("Invalid or oversized text.");
    }

    // Persisted fallback extracts remain valid when recognition improves. Legacy true labels
    // are readable too; ExtractNotes always applies the current conservative cue rule.
    private static bool LegacyActionText(string text) => text.TrimStart().StartsWith("ACTION:", StringComparison.OrdinalIgnoreCase);
    private static readonly System.Text.RegularExpressions.Regex ActionCue = new(
        @"(?:^|[.!?\r\n])\s*Action(?:\s+item)?\s*[:,]\s*(?<body>[^.!?\r\n]+)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));
    private static readonly System.Text.RegularExpressions.Regex EmptyOrNegatedAction = new(
        @"^(?:none\b|no\s+(?:action|task|follow[- ]?up)\b|not\s+(?:required|needed|applicable)\b|cancelled\b|canceled\b)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));
    private static bool IsActionText(string text) => ActionCue.Matches(text).Cast<System.Text.RegularExpressions.Match>()
        .Any(match => !string.IsNullOrWhiteSpace(match.Groups["body"].Value)
            && !EmptyOrNegatedAction.IsMatch(match.Groups["body"].Value.TrimStart()));
    internal MeetingSession WithRevision(long revision) => Copy(revision: revision);
    private MeetingSession Copy(MeetingState? state = null, MeetingConsent? consent = null,
        IEnumerable<TranscriptSegment>? segments = null, IEnumerable<MeetingNote>? notes = null, long? revision = null) =>
        new(Id, Title, CreatedAt, ExpiresAt, state ?? State, consent ?? Consent,
            segments ?? Segments, notes ?? Notes, revision ?? Revision, Origin);

    public MeetingSession StartRecording(MeetingConsent consent)
    {
        ArgumentNullException.ThrowIfNull(consent);
        if (State != MeetingState.Draft || Origin != MeetingOrigin.Local)
            throw new InvalidOperationException("Only local drafts can start recording.");
        return Copy(state: MeetingState.Recording, consent: consent);
    }

    public MeetingSession Complete()
    {
        if (State != MeetingState.Recording) throw new InvalidOperationException("Only recording sessions can complete.");
        return Copy(state: MeetingState.Completed);
    }

    public MeetingSession ExtractNotes() => Copy(notes: Segments.Select((s, i) =>
        new MeetingNote("extract-" + i, Id, s.Id, s.Text, IsActionText(s.Text))));

    public MeetingSession DeleteSource(string segmentId)
    {
        ValidateId(segmentId);
        return Copy(segments: Segments.Where(s => s.Id != segmentId), notes: Notes.Where(n => n.SegmentId != segmentId));
    }
}
