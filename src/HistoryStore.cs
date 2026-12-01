using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

sealed class HistoryStore : IDisposable
{
    static readonly DateTimeOffset Epoch = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
    readonly BlockingCollection<Action<Sqlite>> pending = new BlockingCollection<Action<Sqlite>>(8192);
    readonly Task writer;
    volatile string error;

    public static string DefaultPath
    {
        get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "historico.sqlite3"); }
    }

    public static HistoryStore OpenPortable()
    {
        var legacyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GarminOBS", "historico.sqlite3");
        CopyLegacyIfNeeded(DefaultPath, legacyPath);
        return new HistoryStore(DefaultPath);
    }

    internal static void CopyLegacyIfNeeded(string path, string legacyPath)
    {
        if (File.Exists(path) || !File.Exists(legacyPath))
            return;

        var temporary = path + ".migracao-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var source = new Sqlite(legacyPath, true))
                source.CopyTo(temporary);
            File.Move(temporary, path);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public string FilePath { get; private set; }
    public const string QueueFullErrorCode = "queue-full";
    public string Error { get { return error; } }

    public HistoryStore(string filePath)
    {
        FilePath = filePath;
        Directory.CreateDirectory(Path.GetDirectoryName(filePath));
        using (var db = new Sqlite(filePath))
        {
            using (var version = db.Prepare("PRAGMA user_version"))
                if (version.Next() && version.Number(0) > 1)
                    throw new InvalidOperationException(InterfaceText.Current.NewerHistoryDatabase);
            db.Execute("PRAGMA journal_mode = WAL");
            db.Execute(@"CREATE TABLE IF NOT EXISTS sessions (
                id TEXT PRIMARY KEY,
                started_utc_ms INTEGER NOT NULL,
                started_offset_min INTEGER NOT NULL,
                ended_utc_ms INTEGER,
                duration_ms INTEGER,
                device TEXT NOT NULL,
                context TEXT NOT NULL DEFAULT '',
                status TEXT NOT NULL CHECK(status IN ('open','closed','recovered'))
            )");
            db.Execute(@"CREATE TABLE IF NOT EXISTS readings (
                id INTEGER PRIMARY KEY,
                session_id TEXT NOT NULL REFERENCES sessions(id),
                captured_utc_ms INTEGER NOT NULL,
                offset_min INTEGER NOT NULL,
                elapsed_ms INTEGER NOT NULL,
                bpm INTEGER NOT NULL CHECK(bpm > 0),
                in_average INTEGER NOT NULL CHECK(in_average IN (0,1))
            )");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_readings_session ON readings(session_id, id)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_readings_time ON readings(captured_utc_ms)");
            db.Execute("CREATE INDEX IF NOT EXISTS ix_sessions_started ON sessions(started_utc_ms DESC)");
            db.Execute(@"UPDATE sessions
                SET ended_utc_ms = COALESCE(
                        (SELECT captured_utc_ms FROM readings WHERE session_id = sessions.id ORDER BY id DESC LIMIT 1),
                        started_utc_ms),
                    duration_ms = COALESCE(
                        (SELECT elapsed_ms FROM readings WHERE session_id = sessions.id ORDER BY id DESC LIMIT 1), 0),
                    status = 'recovered'
                WHERE status = 'open'");
            db.Execute("PRAGMA user_version = 1");
        }
        writer = Task.Factory.StartNew(WritePending, TaskCreationOptions.LongRunning);
    }

    public void Append(string id, string device, DateTimeOffset timestamp, long elapsedMs, int bpm, bool inAverage, bool first)
    {
        var utc = UnixMilliseconds(timestamp);
        var offset = (int)timestamp.Offset.TotalMinutes;
        Queue(db =>
        {
            if (first)
                db.Execute(@"INSERT INTO sessions(id, started_utc_ms, started_offset_min, device, status)
                    VALUES(?1, ?2, ?3, ?4, 'open')", id, utc, offset, device);
            db.Execute(@"INSERT INTO readings(session_id, captured_utc_ms, offset_min, elapsed_ms, bpm, in_average)
                VALUES(?1, ?2, ?3, ?4, ?5, ?6)", id, utc, offset, elapsedMs, bpm, inAverage ? 1 : 0);
        });
    }

    public void End(string id, DateTimeOffset timestamp, long elapsedMs)
    {
        var utc = UnixMilliseconds(timestamp);
        Queue(db => db.Execute(@"UPDATE sessions
            SET ended_utc_ms = ?2, duration_ms = ?3, status = 'closed'
            WHERE id = ?1", id, utc, elapsedMs));
    }

    void Queue(Action<Sqlite> action)
    {
        if (error != null || pending.IsAddingCompleted)
            return;
        if (!pending.TryAdd(action))
            error = QueueFullErrorCode;
    }

    void WritePending()
    {
        try
        {
            using (var db = new Sqlite(FilePath))
            {
                Action<Sqlite> first;
                while (pending.TryTake(out first, Timeout.Infinite))
                {
                    if (!pending.IsAddingCompleted)
                        Thread.Sleep(300);
                    var batch = new List<Action<Sqlite>> { first };
                    Action<Sqlite> next;
                    while (batch.Count < 128 && pending.TryTake(out next))
                        batch.Add(next);

                    db.Execute("BEGIN IMMEDIATE");
                    foreach (var apply in batch)
                        apply(db);
                    db.Execute("COMMIT");
                }
            }
        }
        catch (Exception failure)
        {
            error = failure.Message;
        }
    }

    public List<HistorySession> Sessions()
    {
        var list = new List<HistorySession>();
        using (var db = new Sqlite(FilePath))
        using (var query = db.Prepare(@"SELECT s.id, s.started_utc_ms, s.started_offset_min, s.ended_utc_ms,
                COALESCE(s.duration_ms, MAX(r.elapsed_ms), 0), s.device, s.context, s.status,
                MIN(r.bpm), AVG(CASE WHEN r.in_average = 1 THEN r.bpm END), MAX(r.bpm), COUNT(r.id)
            FROM sessions s JOIN readings r ON r.session_id = s.id
            GROUP BY s.id ORDER BY s.started_utc_ms DESC"))
        {
            while (query.Next())
                list.Add(new HistorySession
                {
                    Id = query.Text(0),
                    Start = At(query.Number(1), query.Number(2)),
                    EndUtcMs = query.IsNull(3) ? (long?)null : query.Number(3),
                    DurationMs = query.Number(4),
                    Device = query.Text(5),
                    Context = query.Text(6),
                    Status = query.Text(7),
                    Min = (int)query.Number(8),
                    Average = query.Decimal(9),
                    Max = (int)query.Number(10),
                    Count = query.Number(11)
                });
        }
        return list;
    }

    public List<HistoryReading> Latest(string sessionId)
    {
        var list = new List<HistoryReading>();
        using (var db = new Sqlite(FilePath))
        using (var query = db.Prepare(@"SELECT captured_utc_ms, offset_min, elapsed_ms, bpm, in_average
            FROM readings WHERE session_id = ?1 ORDER BY id DESC LIMIT 500", sessionId))
            while (query.Next())
                list.Add(Read(query));
        return list;
    }

    public void SetContext(string sessionId, string context)
    {
        using (var db = new Sqlite(FilePath))
            db.Execute("UPDATE sessions SET context = ?2 WHERE id = ?1", sessionId, context.Trim());
    }

    public void Export(string sessionId, string exportPath)
    {
        using (var db = new Sqlite(FilePath))
        using (var query = db.Prepare(@"SELECT r.captured_utc_ms, r.offset_min, r.elapsed_ms, r.bpm,
                r.in_average, s.id, s.device, s.context
            FROM readings r JOIN sessions s ON s.id = r.session_id
            WHERE r.session_id = ?1 ORDER BY r.id", sessionId))
        using (var output = new StreamWriter(exportPath, false, new UTF8Encoding(true)))
        {
            output.WriteLine("sessao;dispositivo;contexto;data_hora_local;data_hora_utc;fuso_minutos;tempo_sessao_ms;bpm;incluido_na_media");
            while (query.Next())
            {
                var reading = Read(query);
                output.WriteLine(String.Join(";", new[] {
                    Field(query.Text(5)), Field(query.Text(6)), Field(query.Text(7)),
                    reading.At.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture),
                    reading.At.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                    ((int)reading.At.Offset.TotalMinutes).ToString(CultureInfo.InvariantCulture),
                    reading.ElapsedMs.ToString(CultureInfo.InvariantCulture),
                    reading.Bpm.ToString(CultureInfo.InvariantCulture),
                    reading.InAverage ? "1" : "0"
                }));
            }
        }
    }

    static HistoryReading Read(Sqlite.Statement query)
    {
        return new HistoryReading
        {
            At = At(query.Number(0), query.Number(1)),
            ElapsedMs = query.Number(2),
            Bpm = (int)query.Number(3),
            InAverage = query.Number(4) != 0
        };
    }

    static string Field(string value)
    {
        if (String.IsNullOrEmpty(value))
            return "\"\"";
        if ("=+-@\t\r\n".IndexOf(value[0]) >= 0)
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    static long UnixMilliseconds(DateTimeOffset value) { return (value.UtcTicks - Epoch.UtcTicks) / TimeSpan.TicksPerMillisecond; }

    static DateTimeOffset At(long utcMs, long offsetMin)
    {
        return Epoch.AddMilliseconds(utcMs).ToOffset(TimeSpan.FromMinutes(offsetMin));
    }

    public void Dispose()
    {
        pending.CompleteAdding();
        writer.Wait();
        pending.Dispose();
    }
}

sealed class HistorySession
{
    public string Id, Device, Context, Status;
    public DateTimeOffset Start;
    public long? EndUtcMs;
    public long DurationMs, Count;
    public int Min, Max;
    public double Average;
}

sealed class HistoryReading
{
    public DateTimeOffset At;
    public long ElapsedMs;
    public int Bpm;
    public bool InAverage;
}




