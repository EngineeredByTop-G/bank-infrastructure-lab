static class Story
{
    const string Feed = ".build/feed";
    static JsonElement Load(string file) => JsonDocument.Parse(File.ReadAllText(file)).RootElement.Clone();
    public static void Restart(Run r)
    {
        var interrupted = r.PathOf("interrupted");
        var restarted = r.PathOf("restarted");
        const string headFile = "fixtures/v1/head.txt";
        int exit = Wait(Start(Feed, "interrupt", interrupted, "fixtures/v1/committed.csv", headFile));
        var log = interrupted + "/replay.log";
        var digest = Sha(log);
        var expected = Entry.Journal();
        Require(exit == 74 && !File.Exists(interrupted + "/ordered.csv") &&
            File.ReadLines(interrupted + "/trace.csv").Last().Contains("interrupt_before_apply,18,GAPPED") &&
            digest == Entry.Hash(string.Concat(expected.Select(x => x.Wire()))), "F10 interrupted prefix");
        Call(Feed, "restart", restarted, log, headFile);
        var result = Load(restarted + "/gaps.json");
        r.Pass("F10 process exit mid-replay, fresh process rebuilt from durable log", Sha(log) == digest &&
            Entry.Journal(restarted + "/ordered.csv").SequenceEqual(expected) &&
            File.ReadLines(restarted + "/replay-requests.csv").Last() == "1,16,19,4" &&
            result.GetProperty("sequence_sha256").GetString() == digest &&
            result.GetProperty("state").GetString() == "CURRENT_THROUGH(19)" &&
            result.GetProperty("positions").GetRawText() == "[51,29,20]");
        r.Json("receiver-restart.json", new
        {
            exit,
            durable_log_sha256 = digest,
            checkpoint = 15,
            result
        });
    }
    public static void Demo(Run r)
    {
        Call(Feed, r.Command == "feed-udp" ? "udp" : "file", r.Dir, "fixtures/v1/committed.csv", "fixtures/v1/head.txt");
        var g = Load(r.PathOf("gaps.json"));
        var lines = Entry.Journal(r.PathOf("ordered.csv"));
        r.Pass("ordered journal, independent oracle, replay and late copy", lines.SequenceEqual(Entry.Journal()) && g.GetProperty("state").GetString() == "CURRENT_THROUGH(19)" && g.GetProperty("late").GetInt32() == 1 && g.GetProperty("positions").GetRawText() == "[51,29,20]" && g.GetProperty("sequence_sha256").GetString() == Entry.Hash(string.Concat(lines.Select(x => x.Wire()))) && File.ReadLines(r.PathOf("replay-requests.csv")).Last() == "1,19,19,1");
    }
    public static void Go(Run r, string mode)
    {
        using var lab = new Lab(r);
        using var store = new Books(lab.Db);
        var decisions = new List<Decision>();
        void Evaluate(long? watermark, string? bad = null)
        {
            var d = store.Decide(r.Id, watermark, faultFile: bad);
            decisions.Add(d);
            Console.WriteLine($"{d.Outcome} A={d.Held} applied={d.Applied} head={d.Head} evaluation={d.Id}");
        }
        File.Copy(RegisterTests.Bad, r.PathOf("archived.csv"));
        Evaluate(18, r.PathOf("archived.csv"));
        store.Repair();
        Evaluate(18);
        Require(store.Journal().Length == 3 && store.Lookup("TX19").State == "UNKNOWN" && decisions[0].Shortfall == 3 && decisions[0].Rows.Count(x => x.Status == "MISMATCH") == 3 && decisions[1].Rows.All(x => x.Status == "MATCH"), "initial books");
        lab.Preflight();
        var e = lab.LostReply();
        Require(e.Digest() == File.ReadAllText("contracts/v1/EV19.sha256").Trim(), "wire digest");
        var events = lab.Range(16, 19)!.Events;
        // Deliberately isolate the receiver from the observer's journal range.
        // Only the separate status channel can certify an ending sequence.
        long? head = mode == "no-head" ? null : lab.Status()?.Height;
        r.Write("committed.csv", Entry.Header + "\n" + string.Concat(events.Select(x => x.Wire()[3..])));
        if (head.HasValue)
            r.Write("head.txt", $"v1,{e.Stream},{e.Epoch},{head}\n");
        JsonElement Receive(string stage)
        {
            var dir = r.PathOf(stage);
            Call(Feed, stage, dir, r.PathOf("committed.csv"), head.HasValue ? r.PathOf("head.txt") : "-");
            var report = Load(dir + "/gaps.json");
            if (report.GetProperty("state").GetString() == "CONFLICT")
            {
                var original = report.GetProperty("original").GetString()!;
                var competing = report.GetProperty("competing").GetString()!;
                Require(original == e.Digest() && original != competing, "conflict evidence");
                store.Quarantine(e.Seq, original, competing);
            }
            else
            {
                foreach (var delivery in Entry.Journal(dir + "/ordered.csv"))
                    Require(store.Consume(delivery) == (delivery.Seq <= 18 ? "DUPLICATE" : "APPLIED"), "receiver to mirror");
                Require(store.Cursor("mirror") == report.GetProperty("cursor").GetInt64(), "continuous prefix");
            }
            return report;
        }
        var gap = Receive("pause");
        Evaluate(head);
        r.Json("paused.json", new
        {
            gap,
            decision = decisions.Last()
        });
        if (mode == "no-head")
            r.Pass("unknown head cannot establish a trailing gap", gap.GetProperty("head").ValueKind == JsonValueKind.Null &&
                gap.GetProperty("ranges").GetArrayLength() == 0 && gap.GetProperty("state").GetString() == "SYNCING" &&
                decisions.Last().Outcome == "PENDING_SYNC");
        else
            r.Pass("independent ending head exposes missing final transfer", gap.GetProperty("ranges").GetRawText() == "[[19,19]]" && decisions.Last().Outcome == "PENDING_SYNC");
        if (Environment.GetEnvironmentVariable("PAUSE") == "1")
        {
            Console.WriteLine($"Inspect {r.Dir}/paused.json. Resume with touch {r.Dir}/resume.ready within 120 seconds.");
            Require(SpinWait.SpinUntil(() => File.Exists(r.PathOf("resume.ready")), 120000), "operator timeout");
        }
        var final = Receive(mode);
        Evaluate(head);
        lab.Degraded();
        var oracle = File.ReadAllLines("fixtures/v1/decisions.txt");
        if (mode is "unavailable" or "no-head")
            oracle[3] = "PENDING_SYNC";
        if (mode == "conflict")
            oracle[3] = "HOLD_CONFLICT";
        var last = decisions.Last();
        var journal = store.Journal();
        r.Pass("four evaluations · " + mode, decisions.Select(d => d.Outcome).SequenceEqual(oracle) && decisions.DistinctBy(x => x.Id).Count() == 4 && journal.Length == 4 && journal[^1] == e && last.Held == 51);
        if (mode == "resume")
        {
            r.Pass("one mirror application, duplicate suppressed", last.Applied == 19 && last.Rows.All(x => x.Status == "MATCH") && final.GetProperty("late").GetInt32() == 1 && store.Positions("mirror").Select(x => x.Units).SequenceEqual(new long?[] { 51, 29, 20 }));
        }
        else if (mode == "no-head")
            r.Pass("aligned books without a trusted head remain pending", last.Applied == 19 && last.Head == null &&
                last.Flags.Contains("HEAD_UNKNOWN") && last.Comparison is { Keys: 3, Exceptions: 0 } &&
                final.GetProperty("reason").GetString() == "HEAD_UNKNOWN" && final.GetProperty("duplicates").GetInt32() == 4);
        else
            r.Pass("last trusted mirror frozen", last.Applied == 18 && (mode != "conflict" || last.Conflict != null));
        var story = new
        {
            run_id = r.Id,
            profile = r.Profile,
            ledger = "FOUR_MEMBER_FIXTURE",
            route = "timeline.csv",
            prediction = "prediction.json",
            defer = "defer.json",
            instruction = Load(r.PathOf("instruction.json")),
            digest = e.Digest(),
            gap,
            head,
            cursor = last.Applied,
            omissions = mode == "no-head" ? "Ending manifest withheld. Both legs eventually supplied EV19" : "Both publishers withheld EV19. The independent ending manifest exposed gap [19,19]",
            replay = File.ReadAllLines(r.PathOf(mode + "/replay-requests.csv")),
            final,
            decisions
        };
        r.Json("story.json", story);
        r.Write("story.md", $"# TX19 → EV19 · {story.profile} · {story.ledger}\n\n{story.run_id} · {story.digest}\n\n[Path]({story.route}) · [Preflight]({story.prediction}) · [Defer]({story.defer}) · [Receiver trace]({mode}/trace.csv)\n\nReply lost after commit. {story.omissions}. Head {story.head?.ToString() ?? "unknown"}, ending mirror cursor {story.cursor}. One shared host.\n\n|Evaluation|A|Applied|Decision|\n|---|---:|---:|---|\n" + string.Concat(story.decisions.Select(d => $"|{d.Id}|{d.Held}|{d.Applied}|{d.Outcome}|\n")) + "\n" + string.Join(" · ", story.decisions[0].Rows.Select(x => $"{x.Account} {x.Official} vs {x.Mirror} ({x.Delta:+#;-#;0})")) + "\n");
    }
}
