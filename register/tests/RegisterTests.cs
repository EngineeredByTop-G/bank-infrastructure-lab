static class RegisterTests
{
    public const string Bad = "fixtures/v1/bad-mirror-18.csv";
    public static readonly Entry[] Events = Entry.Journal();
    public static Books Seed(string db, int count = 3)
    {
        var b = new Books(db, init: true);
        b.Open();
        foreach (var e in Entry.Journal("fixtures/v1/seed.csv").Take(count))
            Require(b.Post(e).State == "COMMITTED", "seed");
        return b;
    }
    public static string State(Books b) => Entry.Hash(JsonSerializer.Serialize(b.Positions()) + string.Concat(b.Journal().Select(e => e.Wire())));
    static bool At(Books b, long n, string book = "official") => b.Cursor(book) == n && string.Join(',', b.Positions(book).Select(x => x.Units)) ==
        string.Join(',', File.ReadLines("fixtures/v1/expected-positions.csv").Single(l => l.StartsWith(n + ",")).Split(',')[1..4]);
    public static void Go(Run r)
    {
        Call("bash", "register/tests/foundation.sh", r.Dir);
        var first = Events[0];
        r.Pass("canonical EV19", Events[3].Digest() == File.ReadAllText("contracts/v1/EV19.sha256").Trim());
        foreach (var s in new[] { "v2,", "v1,S1,E1,16,EV,TX,FUND,A,B,1.0", "v1,S1,E1,16,é,TX,FUND,A,B,1", "v1,S1,E1,16,EV,TX,FUND,A,B,9223372036854775808" })
            try
            {
                Entry.Parse(s);
                throw new Exception("bad wire accepted");
            }
            catch (InvalidDataException) { }
        string db = r.PathOf("register.db");
        using var b = Seed(db);
        Require(Entry.Journal("fixtures/v1/seed.csv").SequenceEqual(Events.Take(3)), "seed prefix");
        var d = b.Decide(r.Id, 18, faultFile: Bad);
        r.Pass("R01 equal totals hide six misplaced units", d.Outcome == "HOLD_RECONCILIATION" && d.Shortfall == 3 && d.Rows.Sum(x => x.Official) == 100 && d.Rows.Sum(x => x.Mirror) == 100 && d.Rows.Select(x => x.Delta).SequenceEqual(new long?[] { 6, -3, -3 }));
        var elapsed = b.ComparisonMs;
        r.Pass("R01 complete totals and exception count", d.Comparison is { Keys: 3, Exceptions: 3, Official.Units: 100, Mirror.Units: 100 });
        File.Copy("register/sql/reconcile.sql", r.PathOf("reconcile.sql"));
        File.Copy(Bad, r.PathOf("archived.csv"));
        string Deliver(int i) => b.Consume(Events[i]);
        Require(Deliver(0) == "APPLIED" && Deliver(2) == "GAP_17" && At(b, 16, "mirror"), "gap 17");
        var historic = b.Historical();
        var pending = b.Decide(r.Id, 18);
        r.Json("historical.json", new
        {
            at = 16,
            historic,
            pending
        });
        Require(historic.All(x => x.Status == "MATCH") && pending.Outcome == "PENDING_SYNC" && pending.Comparison == null, "stale");
        b.Repair();
        var fixedView = b.Decide(r.Id, 18);
        r.Pass("R06 contiguous recovery", At(b, 18, "mirror") && fixedView.Outcome == "HOLD_INSUFFICIENT" && fixedView.Rows.All(x => x.Status == "MATCH"));
        r.Json("decision.json", new
        {
            initial = d,
            repaired = fixedView,
            rows = d.Rows.Length,
            comparison_ms = elapsed,
            misallocated = d.Rows.Sum(x => Math.Abs(x.Delta!.Value)) / 2
        });
        using (var edge = Seed(r.PathOf("edge.db")))
        {
            edge.Repair();
            edge.Exec("INSERT INTO positions VALUES('official','S1','E1','BOND','A',7),('official','S1','E1','FUND','D',0),('official','S1','E1','FUND','E',4); INSERT INTO inventory VALUES('S1','E1','FUND','F')");
            var imported = edge.Decide(r.Id, 18, faultFile: "fixtures/v1/edge.csv");
            var rows = imported.Rows;
            edge.Exec("DELETE FROM positions WHERE account='E' AND book='official'");
            var missing = edge.Decide(r.Id, 18, faultFile: "fixtures/v1/edge.csv");
            var one = missing.Rows;
            r.Json("edges.json", new
            {
                rows,
                one,
                totals = imported.Comparison,
                after_removal = missing.Comparison
            });
            r.Pass("R02 incomplete FUND totals never become partial sums", imported.Comparison is { Keys: 6, Official.Missing: 1, Official.Units: null, Mirror.Missing: 2, Mirror.Unknown: 1, Mirror.Units: null } && missing.Comparison?.Official.Missing == 2);
            r.Pass("R02 missing, zero, unknown and inventory", rows.Any(x => x.Account == "C" && x.Status == "MISSING_MIRROR") && rows.Any(x => x.Account == "D" && x.Mirror == 0 && x.Status == "MATCH") && rows.Any(x => x.Status == "UNKNOWN") && one.Any(x => x.Status == "MISSING_OFFICIAL") && one.Any(x => x.Status == "MISSING_BOTH"));
            r.Pass("R03 asset key", rows.Count(x => x.Account == "A") == 2 && (long)edge.One("SELECT count(*) FROM official_at_cut o JOIN mirror_at_cut m USING(account) WHERE account='A'")! == 4);
        }
        using (var x = Seed(r.PathOf("copy.db"), 1))
        {
            x.Consume(first);
            r.Pass("R04 duplicate before order and conflict", x.Consume(first) == "DUPLICATE" && x.Consume(first with
            {
                Units = 6
            }) == "CONFLICT" && At(x, 16, "mirror") && x.Decide(r.Id, 16).Outcome == "HOLD_CONFLICT");
        }
        var crashes = new List<object>();
        foreach (var (fault, code) in new[] { ("debit", 71), ("reply", 72), ("mirror", 73) })
        {
            var path = r.PathOf(fault + ".db");
            using (var init = Seed(path, fault == "mirror" ? 1 : 0))
            {
            }
            int exit = Wait(Start("dotnet", App, "interrupt", path, fault));
            using var x = new Books(path);
            Require(code == exit && At(x, fault == "debit" ? 15 : 16) && At(x, 15, "mirror"), fault);
            var old = x.Lookup("TX16");
            Require(x.Post(first).State == "COMMITTED", "retry");
            x.Repair();
            r.Pass((fault == "mirror" ? "R07 " : "R05 ") + fault, At(x, 16) && At(x, 16, "mirror") && x.Journal().Length == 1);
            crashes.Add(new
            {
                fault,
                exit,
                old,
                retry = x.Lookup("TX16"),
                positions = x.Positions(),
                mirror = x.Positions("mirror")
            });
        }
        r.Json("restart-test.json", crashes);
        using (var x = Seed(r.PathOf("race.db")))
        {
            using var gate = new Barrier(2);
            var attempts = Enumerable.Range(1, 2).Select(i => Task.Run(() =>
            {
                using var t = new Books(r.PathOf("race.db"));
                gate.SignalAndWait(TimeSpan.FromSeconds(5));
                return t.Post(first with
                {
                    Seq = 19,
                    Units = 30,
                    EventId = "E" + i,
                    InstructionId = "I" + i
                });
            })).ToArray();
            Task.WaitAll(attempts);
            var replies = attempts.Select(t => t.Result).ToArray();
            x.Exec("BEGIN IMMEDIATE");
            using var lockClient = new Books(r.PathOf("race.db"));
            var busy = lockClient.Post(Events[3]);
            x.Exec("ROLLBACK");
            r.Json("concurrency.json", new
            {
                replies,
                busy,
                positions = x.Positions()
            });
            r.Pass("R08 competing debits and bounded busy", busy.Reason == "BUSY" && replies.Count(y => y.State == "COMMITTED") == 1 && x.Positions().Select(y => y.Units).SequenceEqual(new long?[] { 18, 62, 20 }));
        }
        bool checks = b.Decide(r.Id, 18, 48).Outcome == "ELIGIBLE" && b.Decide(r.Id, 18, 49).Outcome == "HOLD_INSUFFICIENT" && b.Decide(r.Id, null).Outcome == "PENDING_SYNC" && b.Decide(r.Id, 18, 0).Outcome == "REJECT_INVALID" && b.Decide(r.Id, 18, sameEpoch: false).Outcome == "PENDING_SYNC";
        var invalids = new[] { first with { Units = 0 }, first with { From = "B" }, first with { Epoch = "E2" }, first with { Units = -1 }, first with { Seq = 19, Units = 1000 }, first with { Seq = 19, Asset = "X" } };
        var codes = invalids.Select((e, i) => { var a = e with { InstructionId = "INV" + i, EventId = "BAD" + i }; var v = b.Post(a); Require(b.Post(a) == v && v.Seq == null, "stable rejection"); return v.Reason; }).ToArray();
        using (var collision = Seed(r.PathOf("event-reuse.db")))
        {
            var reused = Events[3] with
            {
                EventId = first.EventId,
                Units = 500
            };
            var rejected = collision.Post(reused);
            var blocked = collision.Decide(r.Id, 18);
            r.Pass("R04 reused event identity quarantined even when funds are insufficient",
                rejected.Reason == "EVENT_REUSE" && collision.Post(reused) == rejected &&
                blocked.Outcome == "HOLD_CONFLICT" && At(collision, 18) && collision.Journal().Length == 3);
        }
        using (var x = Seed(r.PathOf("overflow.db"), 0))
        {
            x.Exec("UPDATE positions SET units=$0 WHERE account='B'", long.MaxValue);
            r.Pass("R09 validation, boundaries and overflow", checks && At(b, 18) && x.Post(first).Reason == "OVERFLOW" && x.Cursor() == 15 && codes.SequenceEqual(new[] { "BAD_UNITS", "SELF_TRANSFER", "WRONG_EPOCH", "BAD_UNITS", "INSUFFICIENT", "ACCOUNT_OR_ASSET" }));
        }
        foreach (var table in new[] { "decisions", "events", "snapshots", "decision_records", "instructions", "exceptions" })
        {
            try
            {
                b.Exec("DELETE FROM " + table);
                throw new Exception("immutable rows changed");
            }
            catch (Microsoft.Data.Sqlite.SqliteException ex) when (ex.SqliteErrorCode == 19) { }
        }
        var before = State(b);
        int duplicate = Events.Take(3).Count(e => b.Post(e).State == "COMMITTED" && b.Consume(e) == "DUPLICATE");
        using var rebuilt = Seed(r.PathOf("fresh.db"));
        var after = State(b);
        var fresh = State(rebuilt);
        r.Json("repeat.json", new
        {
            before,
            after,
            fresh,
            duplicate
        });
        r.Pass("R10 empty, repeated and rebuilt", duplicate == 3 && before == after && after == fresh);
        Require(b.Post(first with
        {
            Units = 7
        }).State == "CONFLICT" && At(b, 18), "instruction collision");
        File.Copy("docs/custody-incident.md", r.PathOf("custody-incident.md"));
    }
}
