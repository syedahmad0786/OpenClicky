using Microsoft.Data.Sqlite;
namespace OpenClicky.Core.Dictation;

public sealed record DictationArchiveSession(string Generation, DateTimeOffset StartedAt);
public sealed record DictationArchiveEntry(long Id, DateTimeOffset CreatedAt, string Text);

/// <summary>Local text only. Each operation reads persisted consent inside an immediate SQLite transaction.
/// Clear/disable rotates the generation so in-flight work cannot restore deleted transcripts.</summary>
public sealed class DictationTranscriptArchive : IDisposable
{
    public const int MaxEntries = 500;
    public const int MaxTextLength = 12000;
    public const string RetentionExplanation = "Off by default. When enabled, final dictated text is stored only on this PC for up to 14 days (at most 500 entries). No audio is archived. Disabling or Clear deletes saved text and rejects pending saves. Expired text is removed on startup and archive operations; disk backups are outside this control.";
    private readonly SqliteConnection db;
    private readonly Func<DateTimeOffset> clock;
    private readonly object gate = new();

    public DictationTranscriptArchive(string databasePath, Func<DateTimeOffset>? clock = null)
    {
        this.clock = clock ?? (() => DateTimeOffset.UtcNow);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        db = new(new SqliteConnectionStringBuilder { DataSource=databasePath, Pooling=false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "PRAGMA secure_delete=ON; CREATE TABLE IF NOT EXISTS consent(id INTEGER PRIMARY KEY CHECK(id=1), enabled INTEGER NOT NULL, generation TEXT NOT NULL, watermark INTEGER NOT NULL); INSERT OR IGNORE INTO consent VALUES(1,0,lower(hex(randomblob(16))),0); CREATE TABLE IF NOT EXISTS transcripts(id INTEGER PRIMARY KEY AUTOINCREMENT, created INTEGER NOT NULL, text TEXT NOT NULL);";
        command.ExecuteNonQuery();
        Read(); // startup retention, never returns stale content
    }

    private T Transaction<T>(Func<SqliteTransaction,long,T> action)
    {
        lock(gate)
        {
            using var tx=db.BeginTransaction(deferred:false);
            var now=Math.Max(clock().ToUnixTimeMilliseconds(), Convert.ToInt64(Scalar(tx,"SELECT watermark FROM consent WHERE id=1")));
            Execute(tx,"UPDATE consent SET watermark=$v WHERE id=1",("$v",now));
            Execute(tx,"DELETE FROM transcripts WHERE created <= $v",("$v",now-(long)TimeSpan.FromDays(14).TotalMilliseconds));
            var result=action(tx,now); tx.Commit(); return result;
        }
    }
    public void SetEnabled(bool enabled) => Transaction((tx,now) => {
        var was=Convert.ToInt64(Scalar(tx,"SELECT enabled FROM consent WHERE id=1")) != 0;
        if(was != enabled) Execute(tx,"UPDATE consent SET enabled=$e,generation=$g WHERE id=1",("$e",enabled?1:0),("$g",Guid.NewGuid().ToString("N")));
        if(!enabled) Execute(tx,"DELETE FROM transcripts");
        return 0;
    });
    public void Clear() => Transaction((tx,now) => { Execute(tx,"DELETE FROM transcripts"); Execute(tx,"UPDATE consent SET generation=$g WHERE id=1",("$g",Guid.NewGuid().ToString("N"))); return 0; });
    public DictationArchiveSession? BeginSession() => Transaction<DictationArchiveSession?>((tx,now) =>
        Convert.ToInt64(Scalar(tx,"SELECT enabled FROM consent WHERE id=1")) == 0 ? null : new((string)Scalar(tx,"SELECT generation FROM consent WHERE id=1")!,DateTimeOffset.FromUnixTimeMilliseconds(now)));
    public bool Append(DictationArchiveSession session, string text) => Transaction((tx,now) => {
        if(string.IsNullOrWhiteSpace(text) || text.Length>MaxTextLength || session.StartedAt.ToUnixTimeMilliseconds()<=now-(long)TimeSpan.FromDays(14).TotalMilliseconds || session.StartedAt.ToUnixTimeMilliseconds()>now) return false;
        if(Convert.ToInt64(Scalar(tx,"SELECT enabled FROM consent WHERE id=1"))==0 || !Equals(Scalar(tx,"SELECT generation FROM consent WHERE id=1"),session.Generation)) return false;
        Execute(tx,"INSERT INTO transcripts(created,text) VALUES($c,$t)",("$c",now),("$t",text));
        Execute(tx,"DELETE FROM transcripts WHERE id NOT IN (SELECT id FROM transcripts ORDER BY id DESC LIMIT 500)"); return true;
    });
    public IReadOnlyList<DictationArchiveEntry> Read() => Transaction<IReadOnlyList<DictationArchiveEntry>>((tx,now) => {
        var entries=new List<DictationArchiveEntry>();
        using var cmd=db.CreateCommand(); cmd.Transaction=tx; cmd.CommandText="SELECT id,created,text FROM transcripts WHERE (SELECT enabled FROM consent WHERE id=1)=1 ORDER BY id DESC";
        using var reader=cmd.ExecuteReader(); while(reader.Read()) entries.Add(new(reader.GetInt64(0),DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1)),reader.GetString(2))); return entries;
    });
    private object? Scalar(SqliteTransaction tx,string sql) { using var c=db.CreateCommand(); c.Transaction=tx;c.CommandText=sql;return c.ExecuteScalar(); }
    private void Execute(SqliteTransaction tx,string sql,params (string,object)[] values) { using var c=db.CreateCommand(); c.Transaction=tx;c.CommandText=sql;foreach(var (key,value) in values)c.Parameters.AddWithValue(key,value);c.ExecuteNonQuery(); }
    public void Dispose() { lock(gate) db.Dispose(); }
}
