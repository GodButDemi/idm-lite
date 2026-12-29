using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace IdmLite.Core;

internal sealed class StateStore : IDisposable
{
    private readonly SqliteConnection _db;
    private readonly object _mutex = new();

    public StateStore(string directory)
    {
        Directory.CreateDirectory(directory);
        _db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "state.db"), Pooling = false, ForeignKeys = true
        }.ToString());
        _db.Open();
        using var command = _db.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=FULL;
            CREATE TABLE IF NOT EXISTS downloads (
                id TEXT PRIMARY KEY, metadata TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS segments (
                download TEXT REFERENCES downloads(id) ON DELETE CASCADE,
                idx INTEGER NOT NULL, first_byte INTEGER NOT NULL, last_byte INTEGER,
                offset INTEGER NOT NULL CHECK(offset >= 0), PRIMARY KEY (download,idx)
            );
            """;
        command.ExecuteNonQuery();
    }

    public List<Job> Load()
    {
        var jobs = new Dictionary<string, JobInfo>();
        var parts = new Dictionary<string, List<Segment>>();
        using var query = _db.CreateCommand();
        query.CommandText = "SELECT id, metadata FROM downloads ORDER BY rowid";
        using (var rows = query.ExecuteReader())
        {
            while (rows.Read())
            {
                var id = rows.GetString(0);
                jobs.Add(id, JsonSerializer.Deserialize<JobInfo>(rows.GetString(1)) ?? throw new InvalidDataException());
                parts.Add(id, []);
            }
        }
        query.CommandText = "SELECT download,idx,first_byte,last_byte,offset FROM segments ORDER BY download,idx";
        using (var rows = query.ExecuteReader())
        {
            while (rows.Read())
                parts[rows.GetString(0)].Add(new Segment(rows.GetInt32(1), rows.GetInt64(2),
                    rows.IsDBNull(3) ? null : rows.GetInt64(3), rows.GetInt64(4)));
        }
        return jobs.Select(kv => new Job(kv.Value, parts[kv.Key].ToArray())).ToList();
    }

    // Status transitions and replacement of a segment plan are atomic.
    public void Save(Job job, bool includeParts = false)
    {
        lock (_mutex)
        {
            using var transaction = _db.BeginTransaction();
            using var command = _db.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO downloads (id,metadata) VALUES ($id,$data)
                ON CONFLICT(id) DO UPDATE SET metadata=excluded.metadata
                """;
            command.Parameters.AddWithValue("$id", job.Info.Id.ToString("N"));
            command.Parameters.AddWithValue("$data", JsonSerializer.Serialize(job.Info));
            command.ExecuteNonQuery();
            if (includeParts)
            {
                command.CommandText = "DELETE FROM segments WHERE download=$id";
                command.ExecuteNonQuery();
                command.CommandText = """
                    INSERT INTO segments(download,idx,first_byte,last_byte,offset)
                    VALUES($id,$idx,$first,$last,$offset)
                    """;
                var idx = command.Parameters.Add("$idx", SqliteType.Integer);
                var first = command.Parameters.Add("$first", SqliteType.Integer);
                var last = command.Parameters.Add("$last", SqliteType.Integer);
                var offset = command.Parameters.Add("$offset", SqliteType.Integer);
                foreach (var part in job.Parts)
                {
                    idx.Value = part.Index;
                    first.Value = part.Start;
                    last.Value = (object?)part.End ?? DBNull.Value;
                    offset.Value = part.Offset;
                    command.ExecuteNonQuery();
                }
            }
            transaction.Commit();
        }
    }

    public void Checkpoint(Guid id, Segment part)
    {
        lock (_mutex)
        {
            using var command = _db.CreateCommand();
            command.CommandText = "UPDATE segments SET offset=$n WHERE download=$id AND idx=$i";
            command.Parameters.AddWithValue("$n", part.Offset);
            command.Parameters.AddWithValue("$id", id.ToString("N"));
            command.Parameters.AddWithValue("$i", part.Index);
            command.ExecuteNonQuery();
        }
    }

    // A bulk action changes all selected records in one transaction. The FK on
    // segments deletes their offsets together with the parent download.
    public void ApplyRemoval(IReadOnlyList<JobInfo> records, bool keepHistory)
    {
        lock (_mutex)
        {
            using var tx = _db.BeginTransaction();
            using var command = _db.CreateCommand();
            command.Transaction = tx;
            command.CommandText = keepHistory
                ? """
                  UPDATE downloads SET metadata=$data WHERE id=$id;
                  UPDATE segments SET offset=0 WHERE download=$id AND $cancelled=1;
                  """
                : "DELETE FROM downloads WHERE id=$id";
            var id = command.Parameters.Add("$id", SqliteType.Text);
            if (keepHistory)
            {
                command.Parameters.Add("$data", SqliteType.Text);
                command.Parameters.Add("$cancelled", SqliteType.Integer);
            }
            foreach (var record in records)
            {
                id.Value = record.Id.ToString("N");
                if (keepHistory)
                {
                    command.Parameters["$data"].Value = JsonSerializer.Serialize(record);
                    command.Parameters["$cancelled"].Value = record.Status == DownloadStatus.Cancelled ? 1 : 0;
                }
                command.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public void Dispose() => _db.Dispose();
}
