using System.Text;

namespace OpenClicky.Core.Meetings;

public static class MeetingExport
{
    public const int MaxExportBytes = 4_000_000;

    public static string Json(MeetingSession session, DateTimeOffset exportedAt)
    {
        ArgumentNullException.ThrowIfNull(session);
        return MeetingBudgetStream.Serialize(new { schemaVersion = 1, exportedAt,
            notice = "Extractive notes and action candidates, not verified commitments", session }, MaxExportBytes, true);
    }

    private static string Escape(string text)
    {
        var builder = new StringBuilder();
        // Encode each original character, never escape the syntax inside generated HTML entities.
        foreach (var character in text)
        {
            if (character == '\r') continue;
            if (character == '\n') { builder.Append("<br />"); continue; }
            switch (character)
            {
                case '&': builder.Append("&amp;"); break;
                case '<': builder.Append("&lt;"); break;
                case '>': builder.Append("&gt;"); break;
                case '"': builder.Append("&quot;"); break;
                case '\'': builder.Append("&#39;"); break;
                default:
                    if ("\\`*_{}[]()#+-.!|~".Contains(character)) builder.Append('\\');
                    builder.Append(character);
                    break;
            }
        }
        return builder.ToString();
    }

    public static string Markdown(MeetingSession session, DateTimeOffset exportedAt)
    {
        ArgumentNullException.ThrowIfNull(session);
        var builder = new StringBuilder();
        var bytes = 0;
        void Line(string line = "")
        {
            bytes = checked(bytes + Encoding.UTF8.GetByteCount(line) + Encoding.UTF8.GetByteCount(Environment.NewLine));
            if (bytes > MaxExportBytes) throw new ArgumentException("Export budget exceeded.");
            builder.AppendLine(line);
        }
        Line("# " + Escape(session.Title));
        Line();
        Line("Exported: " + exportedAt.ToString("O"));
        Line("Session: " + session.Id);
        Line("Origin: " + session.Origin);
        Line("Extractive notes and action candidates only. No inferred speakers, decisions, owners or due dates.");
        Line();
        foreach (var segment in session.Segments)
        {
            Line($"<a id=\"segment-{segment.Id}\"></a>");
            Line($"[{segment.Start:c} - {segment.End:c}] {Escape(segment.Text)}");
            Line();
        }
        Line("## Extractive notes");
        foreach (var note in session.Notes)
            Line($"- {(note.IsAction ? "Action candidate" : "Extract")}: {Escape(note.Text)} [source](#segment-{note.SegmentId})");
        return builder.ToString();
    }
}
