using Microsoft.Data.Sqlite;
using System.Text;
using System.Text.Json;

namespace OpenClicky.Core.Meetings;

/// <summary>Revision-checked local snapshots. Deleted IDs are permanently reserved.</summary>
public sealed class MeetingStore
{
    public const int MaxSerializedBytes = 2_000_000;
    public const int MaxSearchBytes = 4_000_000;
    private readonly string databasePath;
    public MeetingStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        this.databasePath = Path.GetFullPath(databasePath);
    }

    private SqliteConnection Open()
    {
        var connection = LocalSqliteStore.Open(databasePath);
        try
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "CREATE TABLE IF NOT EXISTS meeting_records(id TEXT PRIMARY KEY, title TEXT NOT NULL, content TEXT NOT NULL, expires_at INTEGER NULL, revision INTEGER NOT NULL DEFAULT 1); CREATE TABLE IF NOT EXISTS meeting_record_tombstones(id TEXT PRIMARY KEY);";
            command.ExecuteNonQuery();
            command.CommandText = "SELECT count(*) FROM pragma_table_info('meeting_records') WHERE name='revision'";
            if (Convert.ToInt32(command.ExecuteScalar()) == 0)
            {
                command.CommandText = "ALTER TABLE meeting_records ADD COLUMN revision INTEGER NOT NULL DEFAULT 1";
                command.ExecuteNonQuery();
            }
            transaction.Commit();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    private sealed record Snapshot(string Id, string Title, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt,
        MeetingState State, MeetingConsent? Consent, TranscriptSegment[] Segments, MeetingNote[] Notes,
        MeetingOrigin Origin = MeetingOrigin.Local);

    private static string Encode(MeetingSession session) => MeetingBudgetStream.Serialize(new Snapshot(session.Id,
        session.Title, session.CreatedAt, session.ExpiresAt, session.State, session.Consent,
        session.Segments.ToArray(), session.Notes.ToArray(), session.Origin), MaxSerializedBytes);

    private static MeetingSession Decode(string json, long revision)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxSerializedBytes) throw new InvalidDataException("Oversized meeting snapshot.");
        var s = JsonSerializer.Deserialize<Snapshot>(json) ?? throw new InvalidDataException("Invalid meeting snapshot.");
        return new(s.Id, s.Title, s.CreatedAt, s.ExpiresAt, s.State, s.Consent, s.Segments, s.Notes, revision, s.Origin);
    }

    private static MeetingSession? Read(SqliteConnection connection, SqliteTransaction? transaction, string id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT content,revision,length(CAST(content AS BLOB)) FROM meeting_records WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        if (reader.GetInt64(2) > MaxSerializedBytes) throw new InvalidDataException("Oversized meeting snapshot.");
        return Decode(reader.GetString(0), reader.GetInt64(1));
    }

    /// <summary>Revision zero creates; positive revision updates. Returns a new persisted snapshot.</summary>
    public MeetingSession Save(MeetingSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.Revision == 0 ? Create(session) : Update(session);
    }

    public MeetingSession Create(MeetingSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Revision != 0) throw new InvalidOperationException("Create requires revision zero.");
        var json = Encode(session);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO meeting_records(id,title,content,expires_at,revision) SELECT $id,$title,$content,$expiry,1 WHERE NOT EXISTS(SELECT 1 FROM meeting_record_tombstones WHERE id=$id) AND NOT EXISTS(SELECT 1 FROM meeting_records WHERE id=$id)";
        Bind(command, session, json);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Meeting ID exists or was deleted.");
        transaction.Commit();
        return session.WithRevision(1);
    }

    public MeetingSession Update(MeetingSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Revision < 1) throw new InvalidOperationException("Update requires a persisted revision.");
        var json = Encode(session);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var current = Read(connection, transaction, session.Id);
        ValidateUpdate(current, session);
        Write(connection, transaction, session, json);
        transaction.Commit();
        return session.WithRevision(checked(session.Revision + 1));
    }

    private static void ValidateUpdate(MeetingSession? current, MeetingSession next)
    {
        if (current is null || current.Revision != next.Revision) throw new InvalidOperationException("Meeting revision conflict or deleted record.");
        if (current.CreatedAt != next.CreatedAt || current.Origin != next.Origin ||
            (current.Consent is not null && current.Consent != next.Consent) ||
            (current.State == MeetingState.Completed && next.State != MeetingState.Completed) ||
            (current.State == MeetingState.Recording && next.State == MeetingState.Draft) ||
            (current.State == MeetingState.Draft && next.State == MeetingState.Completed))
            throw new InvalidOperationException("Invalid persisted lifecycle or changed recording consent.");
    }

    private static void Bind(SqliteCommand command, MeetingSession session, string json)
    {
        command.Parameters.AddWithValue("$id", session.Id);
        command.Parameters.AddWithValue("$title", session.Title);
        command.Parameters.AddWithValue("$content", json);
        command.Parameters.AddWithValue("$expiry", session.ExpiresAt is { } at ? at.UtcTicks : DBNull.Value);
    }

    private static void Write(SqliteConnection connection, SqliteTransaction transaction, MeetingSession session, string json)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE meeting_records SET title=$title,content=$content,expires_at=$expiry,revision=$next WHERE id=$id AND revision=$expected";
        Bind(command, session, json);
        command.Parameters.AddWithValue("$expected", session.Revision);
        command.Parameters.AddWithValue("$next", checked(session.Revision + 1));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Meeting revision conflict.");
    }

    public MeetingSession DeleteSource(string id, string segmentId, long expectedRevision)
    {
        MeetingSession.ValidateId(id);
        MeetingSession.ValidateId(segmentId);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var current = Read(connection, transaction, id);
        if (current is null || current.Revision != expectedRevision) throw new InvalidOperationException("Meeting revision conflict or deleted record.");
        var next = current.DeleteSource(segmentId);
        Write(connection, transaction, next, Encode(next));
        transaction.Commit();
        return next.WithRevision(checked(expectedRevision + 1));
    }

    public MeetingSession? Get(string id)
    {
        MeetingSession.ValidateId(id);
        using var connection = Open();
        return Read(connection, null, id);
    }

    public IReadOnlyList<MeetingSession> Search(string query, int limit = 50)
    {
        MeetingSession.ValidateText(query, 500);
        if (limit < 1 || limit > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT content,revision,length(CAST(content AS BLOB)) FROM meeting_records WHERE instr(lower(title),lower($query))>0 OR EXISTS(SELECT 1 FROM json_each(meeting_records.content, '$.Segments') AS segment WHERE instr(lower(json_extract(segment.value, '$.Text')),lower($query))>0) ORDER BY id LIMIT $limit";
        command.Parameters.AddWithValue("$query", query);
        command.Parameters.AddWithValue("$limit", limit);
        using var reader = command.ExecuteReader();
        var results = new List<MeetingSession>();
        long bytes = 0;
        while (reader.Read())
        {
            var size = reader.GetInt64(2);
            if (size > MaxSerializedBytes) throw new InvalidDataException("Oversized meeting snapshot.");
            if (bytes + size > MaxSearchBytes) break;
            bytes += size;
            results.Add(Decode(reader.GetString(0), reader.GetInt64(1)));
        }
        return results.AsReadOnly();
    }

    public IReadOnlyList<MeetingSession> List(int limit = 100)
    {
        if (limit < 1 || limit > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        using var connection = Open(); using var command = connection.CreateCommand();
        command.CommandText = "SELECT content,revision FROM meeting_records ORDER BY rowid DESC LIMIT $limit";
        command.Parameters.AddWithValue("$limit", limit); using var reader = command.ExecuteReader();
        var result = new List<MeetingSession>(); long bytes = 0;
        while (reader.Read()) { var json = reader.GetString(0); bytes += Encoding.UTF8.GetByteCount(json); if (bytes > MaxSearchBytes) break; result.Add(Decode(json, reader.GetInt64(1))); }
        return result;
    }
    public bool Delete(string id)
    {
        MeetingSession.ValidateId(id);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$id", id);
        command.CommandText = "INSERT OR IGNORE INTO meeting_record_tombstones(id) VALUES($id)";
        command.ExecuteNonQuery();
        command.CommandText = "DELETE FROM meeting_records WHERE id=$id";
        var deleted = command.ExecuteNonQuery() > 0;
        transaction.Commit();
        return deleted;
    }

    public int PurgeExpired(DateTimeOffset now)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$now", now.UtcTicks);
        command.CommandText = "INSERT OR IGNORE INTO meeting_record_tombstones(id) SELECT id FROM meeting_records WHERE expires_at IS NOT NULL AND expires_at<=$now";
        command.ExecuteNonQuery();
        command.CommandText = "DELETE FROM meeting_records WHERE expires_at IS NOT NULL AND expires_at<=$now";
        var count = command.ExecuteNonQuery();
        transaction.Commit();
        return count;
    }
}

