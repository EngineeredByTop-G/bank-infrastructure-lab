using Microsoft.Data.Sqlite;

sealed partial class Books : IDisposable
{
    readonly SqliteConnection db;
    readonly string stream, epoch;
    public Books(string file, string s = "S1", string ep = "E1", bool init = false)
    {
        stream = s;
        epoch = ep;
        db = new(new SqliteConnectionStringBuilder { DataSource = file, ForeignKeys = true, Pooling = false, DefaultTimeout = 1 }.ToString());
        db.Open();
        Exec("PRAGMA recursive_triggers=ON");
        if (init)
            Exec(File.ReadAllText("register/sql/schema.sql"));
    }
    public void Dispose() => db.Dispose();
    SqliteCommand Cmd(string sql, params object?[] p)
    {
        var c = db.CreateCommand();
        c.CommandText = sql;
        for (int i = 0; i < p.Length; i++)
            c.Parameters.AddWithValue("$" + i, p[i] ?? DBNull.Value);
        return c;
    }
    public int Exec(string sql, params object?[] p)
    {
        using var c = Cmd(sql, p);
        return c.ExecuteNonQuery();
    }
    public object? One(string sql, params object?[] p)
    {
        using var c = Cmd(sql, p);
        return c.ExecuteScalar();
    }
    List<T> Read<T>(string sql, Func<SqliteDataReader, T> map, params object?[] p)
    {
        using var c = Cmd(sql, p);
        using var r = c.ExecuteReader();
        List<T> rows = [];
        while (r.Read())
            rows.Add(map(r));
        return rows;
    }
    bool inWrite;
    // The desk can record one action and its evaluation in a single transaction.
    // Each connection is owned by exactly one operation.
    T Write<T>(Func<T> body)
    {
        if (inWrite)
            return body();
        Exec("BEGIN IMMEDIATE");
        inWrite = true;
        try
        {
            var result = body();
            Exec("COMMIT");
            return result;
        }
        catch { Exec("ROLLBACK"); throw; }
        finally { inWrite = false; }
    }
    static string Now() => DateTime.UtcNow.ToString("O");
    public const string Header = "stream_id,epoch,as_of_seq,asset,account,units";
    public Balance[] Snapshot(string file, long at)
    {
        var rows = Entry.Csv(file, Header).Select(l =>
        {
            var f = l.Split(',');
            if (f.Length != 6 || f[0] != stream || f[1] != epoch || Entry.Number(f[2]) != at || !Entry.Token(f[3]) || !Entry.Token(f[4]))
                throw new InvalidDataException("BAD_SNAPSHOT");
            return new Balance(f[3], f[4], f[5] == "" ? null : Entry.Number(f[5]));
        }).ToArray();
        if (rows.Length == 0 || rows.DistinctBy(x => (x.Asset, x.Account)).Count() != rows.Length)
            throw new InvalidDataException("INVENTORY");
        return rows;
    }
    public void Open(string file = "fixtures/v1/opening.csv", long at = 15)
    {
        var rows = Snapshot(file, at);
        if (rows.Any(r => r.Units == null))
            throw new InvalidDataException("UNKNOWN");
        Write(() =>
        {
            foreach (var r in rows)
                Exec("INSERT INTO inventory VALUES($0,$1,$2,$3)", stream, epoch, r.Asset, r.Account);
            foreach (string book in new[] { "official", "mirror" })
            {
                Exec("INSERT INTO cursors VALUES($0,$1,$2,$3)", book, stream, epoch, at);
                foreach (var r in rows)
                    Exec("INSERT INTO positions VALUES($0,$1,$2,$3,$4,$5)", book, stream, epoch, r.Asset, r.Account, r.Units);
            }
            return true;
        });
    }
    public long Cursor(string book = "official") => (long)(One("SELECT seq FROM cursors WHERE book=$0 AND stream=$1 AND epoch=$2", book, stream, epoch) ?? throw new InvalidDataException("NO_CHECKPOINT"));
    public Balance[] Positions(string book = "official") => Read("SELECT asset,account,units FROM positions WHERE book=$0 AND stream=$1 AND epoch=$2 ORDER BY asset,account",
        r => new Balance(r.GetString(0), r.GetString(1), r.GetInt64(2)), book, stream, epoch).ToArray();
    public Entry[] Journal(long start = 0, long end = long.MaxValue) => Read("SELECT seq,event,instruction,asset,src,dst,units FROM events WHERE stream=$0 AND epoch=$1 AND seq BETWEEN $2 AND $3 ORDER BY seq",
        r => new Entry(stream, epoch, r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt64(6)), stream, epoch, start, end).ToArray();
    public Receipt Lookup(string id) => Read("SELECT i.state,i.reason,i.digest,i.event,e.seq FROM instructions i LEFT JOIN events e ON e.stream=i.stream AND e.epoch=i.epoch AND e.instruction=i.id WHERE i.stream=$0 AND i.epoch=$1 AND i.id=$2",
        r => new Receipt(r.GetString(0), r[1] as string, r.GetString(2), r[3] as string, r[4] as long?), stream, epoch, id).SingleOrDefault() ?? new Receipt("UNKNOWN", null);
    public Entry[] Pending() => Read("SELECT request FROM instructions WHERE state='PENDING' AND stream=$0 AND epoch=$1 ORDER BY received",
        r => Entry.Parse(r.GetString(0).TrimEnd('\n')), stream, epoch).ToArray();
    public string Quarantine(long seq, string original, string competing)
    {
        var id = Guid.NewGuid().ToString("N");
        Exec("INSERT INTO quarantine VALUES($0,$1,$2,$3,$4,$5,$6)", id, stream, epoch, seq, original, competing, Now());
        return id;
    }
    public Receipt Post(Entry e, bool progress = true, string fault = "")
    {
        if (e.Stream != stream || e.Epoch != epoch)
            return new("REJECTED", "WRONG_EPOCH");
        if (!Entry.Token(e.InstructionId))
            return new("REJECTED", "BAD_ID");
        try
        {
            var admitted = Write(() =>
            {
                var prior = Lookup(e.InstructionId);
                if (prior.State != "UNKNOWN")
                {
                    if (prior.Digest == e.Digest())
                        return prior;
                    Quarantine(e.Seq, prior.Digest!, e.Digest());
                    return new Receipt("CONFLICT", "ID_REUSE", e.Digest());
                }
                string? invalid = e.Invalid();
                Exec("INSERT INTO instructions VALUES($0,$1,$2,$3,$4,$5,$6,NULL,$7)", stream, epoch, e.InstructionId, e.Digest(), Now(), invalid == null ? "PENDING" : "REJECTED", invalid, e.Wire());
                return Lookup(e.InstructionId);
            });
            if (!progress || admitted.State != "PENDING")
                return admitted;
            var answer = Write(() =>
            {
                var current = Lookup(e.InstructionId);
                if (current.State != "PENDING" || current.Digest != e.Digest())
                    return current;
                var reason = Validate(e, "official");
                if (reason == "SEQUENCE" && One("SELECT digest FROM events WHERE stream=$0 AND epoch=$1 AND seq=$2", stream, epoch, e.Seq) is string previous)
                {
                    reason = "SEQUENCE_REUSE";
                    Quarantine(e.Seq, previous, e.Digest());
                }
                if (reason != "SEQUENCE_REUSE" && One("SELECT 1 FROM events WHERE stream=$0 AND epoch=$1 AND event=$2", stream, epoch, e.EventId) != null)
                    reason = "EVENT_REUSE";
                if (reason != null)
                {
                    Exec("UPDATE instructions SET state='REJECTED',reason=$0 WHERE stream=$1 AND epoch=$2 AND id=$3", reason, stream, epoch, e.InstructionId);
                    if (reason == "EVENT_REUSE")
                        Quarantine(e.Seq, (string)One("SELECT digest FROM events WHERE stream=$0 AND epoch=$1 AND event=$2", stream, epoch, e.EventId)!, e.Digest());
                }
                else
                {
                    Transfer(e, "official", fault);
                    Exec("INSERT INTO events VALUES($0,$1,$2,$3,$4,$5,$6,$7,$8,$9,$10)", stream, epoch, e.Seq, e.EventId, e.InstructionId, e.Asset, e.From, e.To, e.Units, e.Digest(), Now());
                    Exec("UPDATE instructions SET state='COMMITTED',event=$0 WHERE stream=$1 AND epoch=$2 AND id=$3", e.EventId, stream, epoch, e.InstructionId);
                }
                return Lookup(e.InstructionId);
            });
            if (fault == "reply")
                Environment.Exit(72);
            return answer;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6) { return new("RETRY", "BUSY"); }
    }
    string? Validate(Entry e, string book)
    {
        if (e.Invalid() is string invalid)
            return invalid;
        if (Cursor(book) == long.MaxValue)
            return "OVERFLOW";
        if (e.Seq != Cursor(book) + 1)
            return "SEQUENCE";
        long? Units(string account) => One("SELECT units FROM positions WHERE book=$0 AND stream=$1 AND epoch=$2 AND asset=$3 AND account=$4", book, stream, epoch, e.Asset, account) as long?;
        var a = Units(e.From);
        var b = Units(e.To);
        if (a == null || b == null)
            return "ACCOUNT_OR_ASSET";
        if (a < e.Units)
            return "INSUFFICIENT";
        return b > long.MaxValue - e.Units ? "OVERFLOW" : null;
    }
    void Transfer(Entry e, string book, string fault)
    {
        const string key = " WHERE book=$1 AND stream=$2 AND epoch=$3 AND asset=$4 AND account=$5";
        if (Exec("UPDATE positions SET units=units-$0" + key + " AND units>=$0", e.Units, book, stream, epoch, e.Asset, e.From) != 1)
            throw new InvalidOperationException("DEBIT");
        if (fault == "debit")
            Environment.Exit(71);
        if (Exec("UPDATE positions SET units=units+$0" + key, e.Units, book, stream, epoch, e.Asset, e.To) != 1)
            throw new InvalidOperationException("CREDIT");
        if (fault == "mirror")
            Environment.Exit(73);
        if (Exec("UPDATE cursors SET seq=$0 WHERE book=$1 AND stream=$2 AND epoch=$3 AND seq=$4", e.Seq, book, stream, epoch, e.Seq - 1) != 1)
            throw new InvalidOperationException("CURSOR");
    }
    public string Consume(Entry e, string fault = "") => Write(() =>
    {
        if (e.Stream != stream || e.Epoch != epoch || e.Invalid() != null)
            return "INVALID";
        var stored = One("SELECT digest FROM mirror_receipts WHERE stream=$0 AND epoch=$1 AND seq=$2", stream, epoch, e.Seq) as string;
        var known = stored ?? One("SELECT digest FROM events WHERE stream=$0 AND epoch=$1 AND (seq=$2 OR event=$3 OR instruction=$4)", stream, epoch, e.Seq, e.EventId, e.InstructionId) as string;
        if (known == null)
            return "UNKNOWN";
        if (known != e.Digest())
        {
            Quarantine(e.Seq, known, e.Digest());
            return "CONFLICT";
        }
        if (stored != null)
            return "DUPLICATE";
        if (Cursor("mirror") == long.MaxValue)
            return "OVERFLOW";
        if (e.Seq != Cursor("mirror") + 1)
            return "GAP_" + (Cursor("mirror") + 1);
        if (Validate(e, "mirror") != null)
            throw new InvalidDataException("MIRROR_STATE");
        Exec("INSERT INTO mirror_receipts VALUES($0,$1,$2,$3)", stream, epoch, e.Seq, e.Digest());
        Transfer(e, "mirror", fault);
        return "APPLIED";
    });
    // Rewind a copy of the official book to the last applied mirror boundary.
    // Never substitute this historical comparison for the live eligibility check.
    public Break[] Historical() => Write(() =>
    {
        long at = Cursor("mirror");
        var holdings = Positions().ToDictionary(x => (x.Asset, x.Account), x => x.Units!.Value);
        foreach (var e in Journal().Where(e => e.Seq > at).Reverse())
        {
            holdings[(e.Asset, e.To)] -= e.Units;
            holdings[(e.Asset, e.From)] += e.Units;
        }
        var rows = holdings.Select(k => new Balance(k.Key.Asset, k.Key.Account, k.Value)).ToArray();
        return Compare(Freeze("official", at, rows), Freeze("mirror", at, Positions("mirror")), at);
    });
    public void Repair()
    {
        var applied = Cursor("mirror");
        if (applied == long.MaxValue)
            return;
        foreach (var e in Journal(applied + 1))
            if (Consume(e) != "APPLIED")
                throw new InvalidDataException("RECOVERY");
    }
}
