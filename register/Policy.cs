using System.Diagnostics;

sealed partial class Books
{
    public double ComparisonMs
    {
        get; private set;
    }
    string Freeze(string book, long cut, Balance[] rows)
    {
        var id = Guid.NewGuid().ToString("N");
        foreach (var r in rows)
        {
            if (!Entry.Token(r.Account) || !Entry.Token(r.Asset) || r.Units < 0)
                throw new InvalidDataException("SNAPSHOT");
            Exec("INSERT INTO snapshots VALUES($0,$1,$2,$3,$4,$5,$6,$7)", id, book, stream, epoch, cut, r.Asset, r.Account, r.Units);
        }
        return id;
    }
    Break[] Compare(string o, string m, long cut)
    {
        Exec("DROP VIEW IF EXISTS temp.official_at_cut; DROP VIEW IF EXISTS temp.mirror_at_cut; DROP VIEW IF EXISTS temp.expected_accounts; DROP TABLE IF EXISTS temp.selection; CREATE TEMP TABLE selection(o,m,s,e,n)");
        Exec("INSERT INTO selection VALUES($0,$1,$2,$3,$4)", o, m, stream, epoch, cut);
        Exec("""
        CREATE TEMP VIEW official_at_cut AS SELECT asset,account,units FROM snapshots,selection WHERE id=o AND book='official' AND stream=s AND epoch=e AND cut=n;
        CREATE TEMP VIEW mirror_at_cut AS SELECT asset,account,units FROM snapshots,selection WHERE id=m AND book='mirror' AND stream=s AND epoch=e AND cut=n;
        CREATE TEMP VIEW expected_accounts AS SELECT asset,account FROM inventory,selection WHERE stream=s AND epoch=e;
        """);
        var sql = File.ReadAllText("register/sql/reconcile.sql");
        var sw = Stopwatch.StartNew();
        var result = Read(sql, r => new Break(r.GetString(0), r.GetString(1), r[2] as long?, r[3] as long?, r[4] as long?, r.GetString(5))).ToArray();
        ComparisonMs = sw.Elapsed.TotalMilliseconds;
        return result;
    }
    public Decision Decide(string run, long? head, long request = 51, string account = "A", string asset = "FUND", string? faultFile = null, bool sameEpoch = true, Balance[]? savedFault = null)
        => Write(() =>
        {
            long cut = Cursor(), applied = Cursor("mirror");
            var official = Positions();
            var imported = faultFile != null || savedFault != null;
            var mirror = savedFault ?? (faultFile == null ? Positions("mirror") : Snapshot(faultFile, cut));
            if (imported)
                applied = cut;
            var o = Freeze("official", cut, official);
            var m = Freeze("mirror", applied, mirror);
            Break[] rows = applied == cut && sameEpoch ? Compare(o, m, cut) : [];
            var flags = new List<string>();
            var conflict = One("SELECT id||':'||seq||':'||original||':'||competing FROM quarantine WHERE stream=$0 AND epoch=$1 ORDER BY rowid DESC LIMIT 1", stream, epoch) as string;
            var held = official.SingleOrDefault(r => r.Asset == asset && r.Account == account)?.Units;
            long? shortfall = held.HasValue && request > 0 ? Math.Max(0, request - held.Value) : null;
            if (request <= 0)
                flags.Add("INVALID_UNITS");
            if (!Entry.Token(account))
                flags.Add("INVALID_ACCOUNT");
            if (!Entry.Token(asset))
                flags.Add("INVALID_ASSET");
            bool invalid = flags.Count > 0;
            if (conflict != null)
                flags.Add("IDENTITY_CONFLICT");
            if (head == null)
                flags.Add("HEAD_UNKNOWN");
            if (!sameEpoch)
                flags.Add("EPOCH");
            if (head != cut)
                flags.Add("HEAD_UNALIGNED");
            if (head > applied)
                flags.Add($"GAP_{applied + 1}_{head}");
            var breaks = rows.Where(r => r.Asset == asset && r.Status != "MATCH").ToArray();
            if (held == null)
                flags.Add("MISSING_HOLDING");
            if (breaks.Length > 0)
                flags.Add("ALLOCATION");
            if (shortfall > 0)
                flags.Add("INSUFFICIENT");
            var outcome = invalid ? "REJECT_INVALID" : conflict != null ? "HOLD_CONFLICT" :
                !sameEpoch || head != cut || cut != applied ? "PENDING_SYNC" : held == null || breaks.Length != 0 ? "HOLD_RECONCILIATION" :
                shortfall > 0 ? "HOLD_INSUFFICIENT" : "ELIGIBLE";
            var d = new Decision(Guid.NewGuid().ToString("N"), outcome, account, asset, request, held, shortfall, cut, applied, head, flags.ToArray(), rows, DateTime.UtcNow, o, m, conflict);
            Exec("INSERT INTO decisions VALUES($0,$1,$2,$3,$4,$5,$6,$7,$8,$9,'v1',$10)", d.Id, request, account, asset, o, m, cut, string.Join(',', flags), shortfall, outcome, d.At.ToString("O"));
            Exec("INSERT INTO decision_records VALUES($0,$1,$2,$3,$4,$5,$6,$7)",
                d.Id, run, stream, epoch, applied, head, imported ? "IMPORTED" : "DERIVED", System.Text.Json.JsonSerializer.Serialize(d));
            foreach (var r in breaks)
                Exec("INSERT INTO exceptions VALUES($0,$1,'official/mirror',$2,$3,$4,$5,$6,$7,$8,NULL)", run, d.Id, cut, r.Account, r.Asset, r.Official, r.Mirror, r.Delta, r.Status);
            if (!imported && outcome is "ELIGIBLE" or "HOLD_INSUFFICIENT")
                Exec("""
                INSERT INTO resolutions(evaluation,resolved_by)
                SELECT previous.id,$0 FROM decisions previous
                JOIN decision_records rec ON rec.evaluation=previous.id
                WHERE rec.stream=$1 AND rec.epoch=$2 AND previous.asset=$3
                  AND previous.cut=$4 AND previous.outcome='HOLD_RECONCILIATION'
                  AND EXISTS(SELECT 1 FROM exceptions WHERE evaluation=previous.id)
                  AND NOT EXISTS(SELECT 1 FROM resolutions WHERE evaluation=previous.id)
                """, d.Id, stream, epoch, asset, cut);
            return d;
        });
}
