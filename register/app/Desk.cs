using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

record Evaluation(Decision Decision, string Source, string? ResolvedBy);
record DeskState(string Session, Evaluation[] History, Entry[] Journal, Balance[] Official, Balance[] Mirror, Attempt[] Attempts)
{
    public Decision Current => History[^1].Decision;
    public bool Imported => History[^1].Source == "IMPORTED";
    public string NextId
    {
        get
        {
            long n = Current.Cut + 1;
            var used = Attempts.Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
            while (used.Contains("TX" + n))
                n++;
            return "TX" + n;
        }
    }
}
record Attempt(string Id, string From, string To, long Units, Receipt Receipt, DateTime At);
record DeskCommand(string Action, string Account = "A", string Units = "51", string Id = "", string From = "", string To = "", bool UnknownHead = false, string? Expected = null);

sealed partial class Books
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, WriteIndented = true };
    public const string Archive = "fixtures/v1/bad-mirror-18.csv";

    public void StartDesk(string session) => Write(() =>
    {
        Exec("""
        CREATE TABLE attempts(id TEXT,src TEXT,dst TEXT,units INTEGER,receipt TEXT,at_utc TEXT) STRICT;
        CREATE TRIGGER attempts_UPDATE BEFORE UPDATE ON attempts BEGIN SELECT RAISE(ABORT,'immutable'); END;
        CREATE TRIGGER attempts_DELETE BEFORE DELETE ON attempts BEGIN SELECT RAISE(ABORT,'immutable'); END;
        """);
        Open();
        var prefix = Entry.Journal("fixtures/v1/seed.csv");
        if (prefix.Length != 3 || prefix[^1].Seq != 18)
            throw new InvalidDataException("PREFIX");
        foreach (var e in prefix)
            if (Post(e).State != "COMMITTED")
                throw new InvalidDataException("SEED");
        var first = Decide(session, Cursor(), faultFile: Archive);
        if (first.Outcome != "HOLD_RECONCILIATION" || first.Shortfall != 3 ||
            !first.Rows.Select(x => x.Delta).SequenceEqual(new long?[] { 6, -3, -3 }))
            throw new InvalidDataException("UNEXPECTED_OPENING");
        return true;
    });

    // Snapshots, including the original faulty input, are read back from this
    // session. A restart must never silently use a different file on disk.
    Balance[] SavedMirror(Decision d) => Read("""
        SELECT asset,account,units FROM snapshots WHERE id=$0 AND stream=$1 AND epoch=$2
        AND book='mirror' AND cut=$3 ORDER BY asset,account
        """, x => new Balance(x.GetString(0), x.GetString(1), x[2] as long?), d.MirrorSnapshot, stream, epoch, d.Applied).ToArray();

    Evaluation[] History(string session) => Read("""
        SELECT rec.details,rec.source,r.resolved_by FROM decision_records rec
        LEFT JOIN resolutions r ON r.evaluation=rec.evaluation
        WHERE rec.stream=$0 AND rec.epoch=$1 AND rec.run=$2 ORDER BY rec.rowid
        """, x => new Evaluation(JsonSerializer.Deserialize<Decision>(x.GetString(0))!, x.GetString(1), x[2] as string),
        stream, epoch, session).ToArray();

    public DeskState Inspect(string session) => Write(() =>
    {
        var evaluations = History(session);
        if (evaluations.Length == 0)
            throw new InvalidDataException("UNKNOWN_SESSION");
        var last = evaluations[^1].Decision;
        var attempts = Read("SELECT id,src,dst,units,receipt,at_utc FROM attempts ORDER BY rowid",
            x => new Attempt(x.GetString(0), x.GetString(1), x.GetString(2), x.GetInt64(3),
                JsonSerializer.Deserialize<Receipt>(x.GetString(4))!, DateTime.Parse(x.GetString(5), null, DateTimeStyles.RoundtripKind)));
        return new DeskState(session, evaluations, Journal(), Positions(), SavedMirror(last), attempts.ToArray());
    });

    public Decision Execute(string session, DeskCommand command) => Write(() =>
    {
        var previous = History(session).LastOrDefault() ?? throw new InvalidDataException("UNKNOWN_SESSION");
        var d = previous.Decision;
        if (command.Expected != null && command.Expected != d.Id)
            throw new InvalidDataException("STALE_FORM");
        var imported = previous.Source == "IMPORTED";
        if (command.Action == "evaluate")
        {
            if (!Entry.Token(command.Account))
                throw new InvalidDataException("INVALID_ACCOUNT");
            var amount = Entry.Number(command.Units);
            return Decide(session, command.UnknownHead ? null : Cursor(), amount, command.Account,
                savedFault: imported ? SavedMirror(d) : null);
        }
        if (d.Conflict != null)
            throw new InvalidDataException("QUARANTINED");
        if (command.Action == "repair")
        {
            Repair();
        }
        else if (command.Action == "post")
        {
            if (imported)
                throw new InvalidDataException("REBUILD_FIRST");
            if (!Entry.Token(command.Id) || !Entry.Token(command.From) || !Entry.Token(command.To))
                throw new InvalidDataException("BAD_ID");
            var units = Entry.Number(command.Units);
            if (units == 0)
                throw new InvalidDataException("BAD_UNITS");
            // Retries keep the original proposed event identity even after other
            // instructions have committed. New requests allocate only under lock.
            var stored = One("SELECT request FROM instructions WHERE stream=$0 AND epoch=$1 AND id=$2", stream, epoch, command.Id) as string;
            var original = stored == null ? null : Entry.Parse(stored.TrimEnd('\n'));
            long proposed = original?.Seq ?? checked(Cursor() + 1);
            var entry = new Entry(stream, epoch, proposed, original?.EventId ?? "EV" + proposed,
                command.Id, "FUND", command.From, command.To, units);
            if (entry.Invalid() is string reason)
                throw new InvalidDataException(reason);
            var receipt = Post(entry);
            if (receipt.State == "RETRY")
                throw new InvalidDataException("BUSY");
            Exec("INSERT INTO attempts VALUES($0,$1,$2,$3,$4,$5)", command.Id, entry.From, entry.To,
                entry.Units, JsonSerializer.Serialize(receipt), DateTime.UtcNow.ToString("O"));
        }
        else
            throw new InvalidDataException("UNKNOWN_ACTION");
        return Decide(session, Cursor(), d.Requested, d.Account);
    });
}

static partial class Desk
{
    public static string Root { get; } = Path.Combine(Environment.CurrentDirectory, "runs");
    [GeneratedRegex(@"\Aregister-[0-9]{8}T[0-9]{6}-[a-f0-9]{12}\z")]
    private static partial Regex SessionId();

    public static string[] Sessions() => !Directory.Exists(Root) ? [] :
        Directory.EnumerateDirectories(Root, "register-*")
            .Where(p => SessionId().IsMatch(Path.GetFileName(p)) && File.Exists(Path.Combine(p, "register.db")))
            .OrderDescending(StringComparer.Ordinal).Select(p => Path.GetFileName(p)!).ToArray();

    public static string NewSession()
    {
        string id = $"register-{DateTime.UtcNow:yyyyMMddTHHmmss}-{Guid.NewGuid().ToString("N")[..12]}";
        string folder = Path.Combine(Root, id);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "register.db");
        using (File.Open(path, FileMode.CreateNew))
        {
        }
        using var books = new Books(path, init: true);
        books.StartDesk(id);
        return id;
    }

    public static Books Connect(string id)
    {
        if (!SessionId().IsMatch(id))
            throw new InvalidDataException("BAD_SESSION");
        var file = new FileInfo(Path.Combine(Root, id, "register.db"));
        if (!file.Exists || file.LinkTarget != null || file.Directory!.LinkTarget != null)
            throw new InvalidDataException("UNKNOWN_SESSION");
        return new Books(file.FullName);
    }

    public static string Csv(Decision d)
    {
        var lines = d.Rows.Select(x => $"{x.Asset},{x.Account},{x.Official},{x.Mirror},{x.Delta},{x.Status}\n");
        return "asset,account,official_units,mirror_units,signed_delta,status\n" + string.Concat(lines);
    }

    public static byte[] Bundle(DeskState state)
    {
        var first = state.History[0].Decision;
        var outputs = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["decisions.json"] = JsonSerializer.Serialize(state.History, Books.Json) + "\n",
            ["attempts.json"] = JsonSerializer.Serialize(state.Attempts, Books.Json) + "\n",
            ["committed.csv"] = Entry.Header + "\n" + string.Concat(state.Journal.Select(x => x.Wire()[3..])),
            ["archived.csv"] = Books.Header + "\n" + string.Concat(first.Rows.Select(x => $"S1,E1,{first.Applied},{x.Asset},{x.Account},{x.Mirror}\n")),
            ["reconciliation.csv"] = Csv(first),
            ["latest.csv"] = Csv(state.Current),
            ["decision.json"] = JsonSerializer.Serialize(state.Current, Books.Json) + "\n",
            ["reconcile.sql"] = File.ReadAllText("register/sql/reconcile.sql")
        };
        outputs["manifest.json"] = JsonSerializer.Serialize(new
        {
            session = state.Session,
            profile = "LOCAL_REGISTER",
            stream = "S1",
            epoch = "E1",
            current = state.Current.Outcome,
            evaluation = state.Current.Id,
            comparison_available = state.Current.Comparison != null,
            exported_at = DateTime.UtcNow,
            files = outputs.ToDictionary(p => p.Key, p => Entry.Hash(p.Value))
        }, Books.Json) + "\n";
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, content) in outputs)
            {
                using var output = zip.CreateEntry(name).Open();
                output.Write(Encoding.UTF8.GetBytes(content));
            }
        return memory.ToArray();
    }
}
