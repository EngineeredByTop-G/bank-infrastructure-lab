using Microsoft.AspNetCore.Builder;
using System.Net.Http.Json;
using System.Security.Cryptography;
sealed class Lab : IDisposable
{
    readonly Run r;
    readonly bool live;
    readonly string octet = Environment.GetEnvironmentVariable("TF_VAR_octet") ?? "80";
    string LabName => "bp" + octet;
    string Url = "";
    Process? server;
    WebApplication? local;
    readonly string probeKey = RandomNumberGenerator.GetHexString(48);
    readonly HttpClient client = new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(2)
    };
    bool primary = true, standby = true, changed;
    string Route => primary ? "route_primary" : standby ? "route_standby" : "no_route";
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly List<string> timeline = ["run_id,scenario,path,attempt,observed_at_utc,planned_ms,send_ms,observed_ms,operation,outcome,detail,latency_ms,endpoint"];
    readonly List<double> commits = [];
    readonly HashSet<string> verified = [];
    readonly Dictionary<string, double> pending = [];
    int writes, acks, reads, answers, rejected, unknown, tries, misses, responses;
    int? earlyLoss;
    double oldest, cutAt, routeAt, firstAfter;
    string scenario = "baseline";
    readonly CancellationTokenSource cancellation = new();
    void Cancel(object? sender, ConsoleCancelEventArgs args)
    {
        args.Cancel = true;
        cancellation.Cancel();
    }
    public string Db => r.PathOf("service.db");
    public Lab(Run run)
    {
        Console.CancelKeyPress += Cancel;
        r = run;
        live = r.Profile == "ROUTED_FIXTURE";
        using (var b = new Books(Db, init: true))
        {
            b.Open();
            foreach (var entry in Entry.Journal("fixtures/v1/seed.csv"))
                Require(b.Post(entry).State == "COMMITTED", "settlement seed");
            Require(b.Cursor() == 18 && b.Lookup("TX19").State == "UNKNOWN", "unposted TX19");
        }
        using (var h = new Books(Db, "H"))
            h.Open("fixtures/v1/health.csv");
        Members("1111");
        client.DefaultRequestHeaders.Add("X-Lab-Probe", probeKey);
        r.Json("plan.json", new
        {
            scenario = r.Command,
            network = r.Profile,
            ledger = "FOUR_MEMBER_FIXTURE",
            forward = "C R1 R2 R4 S",
            alternate = "C R1 R3 R4 S",
            approval = "Verify both directions, plan, three commits, backlog and rollback",
            stall_limit = ChangePolicy.StallLimit,
            pending_age_limit_ms = ChangePolicy.AgeLimitMs,
            interval_ms = 1000,
            rollback = "restore R2, reconcile accepted IDs, verify fresh commit"
        });
    }
    public void Members(string bits)
    {
        r.Write("members.txt", bits);
        Log("connectivity", bits);
    }
    public void StartServer()
    {
        string address = live ? $"http://10.{octet}.20.10:18719" : "http://127.0.0.1:0";
        File.Delete(r.PathOf("ready.txt"));
        File.Delete(r.PathOf("stop"));
        string[] command = ["dotnet", App, "serve", r.Dir, address];
        if (r.Standalone)
        {
            local = Settlement.Start(r.Dir, address, probeKey);
            Url = local.Urls.Single();
        }
        else if (live)
        {
            var uid = Environment.GetEnvironmentVariable("LAB_UID") ?? Environment.GetEnvironmentVariable("SUDO_UID") ?? "65534";
            var gid = Environment.GetEnvironmentVariable("LAB_GID") ?? Environment.GetEnvironmentVariable("SUDO_GID") ?? "65534";
            Call("chown", uid + ":" + gid, r.Dir, Db);
            server = Start("ip", ["netns", "exec", LabName + "-s", "setpriv", "--reuid", uid, "--regid", gid, "--clear-groups", "--no-new-privs", .. command]);
        }
        else
            server = Start("dotnet", command[1..]);
        if (server != null)
        {
            Require(SpinWait.SpinUntil(() => File.Exists(r.PathOf("ready.txt")) || server.HasExited, 30000) && !server.HasExited, "service startup");
            Url = File.ReadAllText(r.PathOf("ready.txt")).Trim();
            File.Delete(r.PathOf("ready.txt"));
        }
        Log("listener", "bound");
        // A bound socket need not have completed the first HTTP/SQLite request.
        // Retry only the startup read, never a submission or a measured probe.
        for (int attempt = 1; attempt <= 5; attempt++)
        {
            if (Status() != null)
            {
                Log("listener", "ready", $"readiness_attempt={attempt}");
                return;
            }
            Thread.Sleep(100);
        }
        throw new TimeoutException("service readiness after 5 status reads");
    }
    void Stop()
    {
        if (local != null)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            local.StopAsync(deadline.Token).GetAwaiter().GetResult();
            ((IDisposable)local).Dispose();
            local = null;
            Log("listener", "stopped");
            return;
        }
        if (server == null)
            return;
        r.Write("stop", "");
        if (!server.WaitForExit(4000))
            server.Kill(true);
        server.Dispose();
        server = null;
        File.Delete(r.PathOf("stop"));
        Log("listener", "stopped");
    }
    double Ms => clock.Elapsed.TotalMilliseconds;
    void Log(string op, string outcome, string detail = "", double? send = null, double? plan = null)
    {
        double now = Ms;
        var endpoint = send == null ? "observer" : live ? $"10.{octet}.20.10:18719" : "loopback";
        timeline.Add(FormattableString.Invariant($"{r.Id},{scenario},{Route},{tries},{DateTime.UtcNow:O},{plan ?? send ?? now:F3},{send ?? now:F3},{now:F3},{op},{outcome},{detail.Replace(',', ' ')},{now - (send ?? now):F3},{endpoint}"));
    }
    static readonly JsonSerializerOptions web = new(JsonSerializerDefaults.Web);
    T? Request<T>(string path, Entry? e = null, bool drop = false, double? plan = null) where T : class
    {
        cancellation.Token.ThrowIfCancellationRequested();
        ++tries;
        double send = Ms;
        if (path == "/status")
            ++reads;
        if (e != null)
            ++writes;
        string data = "";
        if (r.Standalone && (primary || standby))
        {
            using var message = new HttpRequestMessage(e == null ? HttpMethod.Get : HttpMethod.Post, Url + path);
            if (e != null)
                message.Content = JsonContent.Create(e, options: web);
            if (drop)
                message.Headers.Add("X-Fault", "lose-reply");
            try
            {
                using var response = client.SendAsync(message, cancellation.Token).GetAwaiter().GetResult();
                if (response.IsSuccessStatusCode)
                    data = response.Content.ReadAsStringAsync(cancellation.Token).GetAwaiter().GetResult();
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) when (!cancellation.IsCancellationRequested) { }
        }
        else if (primary || standby)
        {
            var start = new ProcessStartInfo(live ? "ip" : "curl") { RedirectStandardOutput = true, RedirectStandardError = true };
            if (live)
                foreach (var a in new[] { "netns", "exec", LabName + "-c", "curl" })
                    start.ArgumentList.Add(a);
            foreach (var a in new[] { "-q", "--noproxy", "*", "-fs", "--max-time", "1", Url + path })
                start.ArgumentList.Add(a);
            if (e != null)
            {
                start.ArgumentList.Add("--json");
                start.ArgumentList.Add(JsonSerializer.Serialize(e, web));
                if (drop)
                {
                    start.ArgumentList.Add("-H");
                    start.ArgumentList.Add("X-Fault: lose-reply");
                }
            }
            using var p = Process.Start(start)!;
            data = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0)
                data = "";
        }
        else if (live)
        {
            // Also attempt the negative control on the actual network.
            using var p = Start("ip", "netns", "exec", LabName + "-c", "curl", "-q", "--noproxy", "*", "-fs", "--max-time", "1", Url + path);
            Require(p.WaitForExit(2500) && p.ExitCode != 0, "both paths unavailable");
        }
        var result = data == "" ? null : JsonSerializer.Deserialize<T>(data, web);
        if (result != null && path == "/status")
            ++answers;
        if (result is Receipt rec && e != null)
        {
            if (rec.State is "PENDING" or "COMMITTED")
                acks++;
            if (rec.State == "REJECTED")
                rejected++;
        }
        if (e != null && result == null)
            unknown++;
        Log((e == null ? "GET " : "POST ") + path, result switch
        {
            null => "UNREACHABLE_OR_LOST",
            Receipt a => a.State,
            _ => "OK"
        },
            result switch
            {
                Head h => $"head={h.Height} health={h.Health} pending={h.Pending} age_ms={h.AgeMs:F1} committed_utc={h.LastCommit:O}",
                Receipt a => $"{e?.InstructionId} {a.EventId} {a.Seq} {a.Digest}",
                _ => e == null ? "" : $"{e.InstructionId} {e.Digest()}"
            }, send, plan);
        return result;
    }
    public Head? Status() => Request<Head>("/status");
    public RangeReply? Range(long from, long to, string stream = "S1") => Request<RangeReply>($"/events?from={from}&to={to}&stream={stream}");
    Receipt? Lookup(Entry e) => Request<Receipt>($"/instructions/{e.InstructionId}?stream={e.Stream}");
    bool Confirm(Entry e)
    {
        var rec = Lookup(e);
        if (rec?.State != "COMMITTED")
            return false;
        if (rec.Digest != e.Digest() || rec.Seq != e.Seq || rec.EventId != e.EventId || Range(e.Seq, e.Seq, e.Stream)?.Events.Single() != e)
        {
            Log("rollback", "INCONSISTENT");
            Restore();
            throw new InvalidDataException("receipt inconsistent");
        }
        pending.Remove(e.InstructionId);
        if (verified.Add(e.InstructionId))
        {
            commits.Add(Ms);
            Log("verified", e.InstructionId);
        }
        return true;
    }
    Entry Health()
    {
        var next = Status()!.Health + 1;
        return new Entry("H", "E1", next, "HE" + next, "HT" + next, "FUND", next % 2 == 0 ? "A" : "B", next % 2 == 0 ? "B" : "A", 1);
    }
    bool SubmitAndVerify(Entry e, bool loseReply = false)
    {
        var reply = Request<Receipt>("/instructions", e, loseReply);
        if (reply == null)
            Log("uncertain", "lookup_before_retry", e.InstructionId);
        if (loseReply)
            Require(reply == null, "fault did not drop the response");
        // A transport timeout is ambiguous even when a quorum is available.
        // Always reconcile the original ID and event before declaring success.
        return (reply == null || reply.State == "COMMITTED") && Confirm(e);
    }
    bool Fresh()
    {
        var e = Health();
        return SubmitAndVerify(e);
    }
    void Action(string path, bool up)
    {
        changed = true;
        if (live)
            Call("bash", "change-lab/route.sh", path, up ? "up" : "down");
        if (path != "standby")
            primary = up;
        if (path != "primary")
            standby = up;
        Log(path, up ? "link_up" : "link_down");
    }
    void Inspect(string stage, string operation = "inspect", string arg = "")
    {
        string file = r.PathOf(stage + ".txt");
        if (live)
        {
            var psi = new ProcessStartInfo("bash") { RedirectStandardOutput = true };
            foreach (var a in new[] { "change-lab/route.sh", operation, arg })
                psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            string data = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            File.WriteAllText(file, data);
            Require(p.ExitCode == 0, stage);
        }
        else
            File.WriteAllText(file, "SIMULATED " + Route + " forward and return · " + operation + "\n");
        Log(stage, "observed", operation + " " + arg);
    }
    public void Preflight(bool withdraw = true)
    {
        scenario = "N01";
        if (live)
        {
            Call("bash", "change-lab/infra.sh", "steady", r.Dir);
            Inspect("config-check", "validate");
        }
        StartServer();
        Inspect("baseline", "wait", "primary");
        Inspect("routes");
        Inspect("zones", "matrix");
        var baseline = Status() ?? throw new InvalidDataException("baseline unreachable");
        var sources = Directory.EnumerateFiles("change-lab/infra", "*", SearchOption.AllDirectories)
            .Select(f => f.Replace('\\', '/'))
            .Where(f => !f.Contains("/.terraform/") && Path.GetExtension(f) is ".tf" or ".tftpl" or ".sh")
            .Append("change-lab/route.sh").Order(StringComparer.Ordinal).ToDictionary(f => f, Sha);
        var config = Entry.Hash(JsonSerializer.Serialize(new
        {
            octet,
            sources
        }));
        r.Json("canary-plan.json", new
        {
            scenario = "N01 controlled isolation",
            config,
            octet,
            sources,
            baseline,
            hypothesis = "R3 must carry both directions",
            decision = "PREFLIGHT_ONLY",
            trigger = "restore primary on any failed reachability or fresh commit check",
            rollback = "restore R2 before approval",
            profile = r.Profile
        });
        Action("primary", false);
        Inspect("canary", "wait", "standby");
        bool canary = Fresh();
        Action("primary", true);
        Inspect("restored", "wait", "primary");
        var recent = Enumerable.Range(0, 3).Select(_ => Fresh()).ToArray();
        var observed = Status() ?? throw new InvalidDataException("preflight unreachable");
        r.Json("freshness.json", new
        {
            baseline,
            observed
        });
        r.Pass("N01 health writes cannot refresh the ownership head",
            baseline.LastCommit.HasValue && baseline.LastCommit == observed.LastCommit && baseline.Height == observed.Height &&
            observed.Health == baseline.Health + 4 && observed.AgeMs >= baseline.AgeMs);
        var unchanged = sources.All(kv => Sha(kv.Key) == kv.Value);
        var gate = new ChangePolicy(canary && standby, canary && standby, unchanged, recent, observed.Pending, primary);
        r.Json("prediction.json", new
        {
            scenario = "N02",
            profile = r.Profile,
            ledger = "FOUR_MEMBER_FIXTURE",
            config,
            unchanged,
            observations = Sha(r.PathOf("routes.txt")),
            canary,
            recent,
            committed = verified.ToArray(),
            decision = gate.Decision,
            blockers = gate.Blockers(),
            pending = observed.Pending,
            rollback_available = primary,
            written_utc = DateTime.UtcNow,
            hypothesis = "R3 carries both directions after R2 withdrawal",
            trigger = "three stalled probes, age over 5 s or inconsistent receipt",
            rollback = "restore R2, verify both directions, reconcile IDs and send fresh write"
        });
        Log("preflight", gate.Decision, Sha(r.PathOf("prediction.json")));
        r.Pass("N01 primary, bidirectional standby canary and three commits", gate.Decision == "APPROVE");
        if (!withdraw)
            return;
        scenario = "N02";
        cutAt = Ms;
        Action("primary", false);
        int missing = 0;
        for (int i = 0; i < 3; i++)
        {
            var due = cutAt + i * 250;
            Thread.Sleep((int)Math.Max(0, due - Ms));
            if (Request<Head>("/status", plan: due) == null)
                missing++;
        }
        earlyLoss = missing;
        Inspect("switched", "wait", "standby");
        routeAt = Ms;
        Require(Fresh(), "first post-change write");
        firstAfter = Ms;
        Inspect("standby");
        r.Pass($"N02 alternate path, {missing}/3 probes missed, verified commit", Status()?.Pending == 0);
    }
    public Entry LostReply()
    {
        scenario = "N06";
        var request = new Entry("S1", "E1", 19, "EV19", "TX19", "FUND", "B", "A", 3);
        Require(Status()?.Height == 18 && Lookup(request)?.State == "UNKNOWN", "no preloaded event");
        var lost = Request<Receipt>("/instructions", request, true);
        var lookup = Lookup(request);
        Require(lost == null && Confirm(request), "commit after dropped response");
        var retry = Request<Receipt>("/instructions", request);
        var range = Range(19, 19)!;
        var actual = range.Events.Single();
        using var b = new Books(Db);
        r.Pass("N06 lost reply, one TX19 effect", actual == request && lookup == retry && range.Head == 19 && b.Journal().Count(x => x.InstructionId == "TX19") == 1 && b.Positions().Select(x => x.Units).SequenceEqual(new long?[] { 51, 29, 20 }));
        r.Json("instruction.json", new
        {
            request,
            lost,
            lookup,
            retry,
            actual
        });
        return actual;
    }
    void Restore()
    {
        Action("both", true);
        Inspect("rollback", "wait", "primary");
        Log("rollback", "primary verified");
    }
    public void Degraded()
    {
        Restore();
        scenario = "N03";
        Action("standby", false);
        if (live)
            Inspect("standby-out", "standby-out");
        Inspect("degraded", "wait", "primary");
        var status = Status() ?? throw new InvalidDataException("R2 unreachable");
        var gate = new ChangePolicy(standby, standby, true, [], status.Pending, primary);
        r.Json("defer.json", new
        {
            decision = gate.Decision,
            reason = "R3 unavailable",
            blockers = gate.Blockers(),
            profile = r.Profile,
            action = "leave R2 in service"
        });
        Log("preflight", gate.Decision, "R3 unavailable");
        r.Pass("N03 DEFER without standby", gate.Decision == "DEFER" && primary && !standby);
        Action("standby", true);
    }
    public void Failures()
    {
        Degraded();
        Outage();
        Stall();
        Recovery();
    }
    public void Outage()
    {
        scenario = "N04";
        Stop();
        Inspect("listener-down", "wait", "primary");
        bool down = Status() == null;
        StartServer();
        bool up = Status() != null;
        Action("both", false);
        Inspect("blackout", "outage");
        var noPath = Status() == null;
        Restore();
        r.Json("outage.json", new
        {
            listener_stopped = new
            {
                route = "primary",
                answered = !down
            },
            restarted = new
            {
                route = "primary",
                answered = up
            },
            paths_down = new
            {
                route = "none",
                answered = !noPath
            },
            collector = live ? "verified" : "simulated"
        });
        r.Pass("N04 listener versus no route and isolated collector", down && up && noPath && Fresh());
    }
    public void Stall(bool dropRecoveryReply = false)
    {
        scenario = "N05";
        r.Json("stall-plan.json", new
        {
            scenario,
            profile = r.Profile,
            hypothesis = "a two-member group can acknowledge work but cannot commit it",
            decision = "ROLLBACK on lost progress",
            interval_ms = 1000,
            trigger = "three consecutive stalls, pending age over 5000 ms or inconsistent receipt",
            rollback = "reconcile pending ID after restarting the service and healing the partition"
        });
        Members("1100");
        var work = Health();
        double began = Ms;
        var a = Request<Receipt>("/instructions", work);
        pending[work.InstructionId] = began;
        Require(a?.State == "PENDING", "durable ack");
        var stopped = Status()!;
        var samples = new List<object>();
        double priorAge = 0;
        bool aging = true;
        for (int i = 1; i <= 3; i++)
        {
            double due = began + 1000 * i;
            Thread.Sleep((int)Math.Max(0, due - Ms));
            var h = Request<Head>("/status", plan: due);
            oldest = Ms - began;
            if (h != null)
                responses++;
            bool stalled = h == null || (h.Height == stopped.Height && h.Health == stopped.Health && h.Pending > 0 && !Confirm(work));
            misses = stalled ? misses + 1 : 0;
            samples.Add(new
            {
                sample = i,
                observed = h,
                oldest_pending_ms = oldest,
                stalled
            });
            aging &= oldest > priorAge;
            priorAge = oldest;
            Log("pending", stalled ? "stalled" : "progress", $"age_ms={oldest:F1}");
            if (ChangePolicy.MustRollback(misses, oldest))
            {
                Log("rollback", "trigger");
                break;
            }
        }
        r.Json("http-control.json", new
        {
            http_only = responses == 3 ? "APPROVE" : "DEFER",
            correct = ChangePolicy.MustRollback(misses, oldest) ? "ROLLBACK" : "WAIT",
            samples,
            responses,
            misses,
            oldest
        });
        r.Pass("N05 HTTP-only control missed stalled commits", responses == 3 && misses == 3 && aging);
        scenario = "N07";
        Stop();
        StartServer();
        var recovered = Lookup(work);
        r.Json("restart-receipt.json", new
        {
            accepted = a,
            recovered
        });
        Require(recovered?.State == "PENDING" && recovered == a && recovered.Digest == work.Digest(), "restart pending");
        Members("0011");
        Require(Request<Receipt>("/instructions", work)?.State == "PENDING", "second pair stalls");
        var masks = Enumerable.Range(0, 16).Select(n => Convert.ToString(n, 2).PadLeft(4, '0')).ToArray();
        var admitted = masks.Where(Settlement.HasVotes).ToArray();
        r.Json("quorum.json", new
        {
            masks,
            admitted
        });
        r.Pass("N07 all 16 four-member masks", admitted.SequenceEqual(new[] { "0111", "1011", "1101", "1110", "1111" }) && !Settlement.HasVotes("111x"));
        Members("0111");
        Require(SubmitAndVerify(work, dropRecoveryReply), "three-vote receipt and journal");
        r.Pass("N07 pairs stall, three connected voters progress", Fresh());
        Members("1111");
    }
    public void Recovery()
    {
        scenario = "N08";
        Restore();
        if (live)
            Call("bash", "change-lab/infra.sh", "steady", r.Dir);
        r.Pass("N08 rollback, zero backlog, fresh commit" + (live ? ", steady plan" : " · simulation only"), pending.Count == 0 && Status()?.Pending == 0 && Fresh());
        r.Json("recovery.json", new
        {
            primary,
            standby,
            verified = verified.ToArray(),
            head = Status(),
            plan = live ? "no changes" : "simulation"
        });
        var switchReview = routeAt > 0 ? $"The [prediction](prediction.json) held. R3 carried both directions by {routeAt - cutAt:F1} ms. A fresh commit was verified by {firstAfter - cutAt:F1} ms. {earlyLoss}/3 early reads missed. " : "";
        var deferReview = File.Exists(r.PathOf("defer.json")) ? "The [degraded review](defer.json) left R2 in service. " : "";
        var stallReview = responses > 0 ? $"During the [commit stall](http-control.json) {responses}/3 reads succeeded but {misses} consecutive probes saw no progress. " : "";
        r.Write("change-review.md", File.ReadAllText("docs/change-review.md") +
            $"\n\n## Observed rehearsal · {r.Id} · {r.Profile}\n\n" + switchReview + deferReview + stallReview +
            $"After recovery {pending.Count} accepted instructions remained unresolved. See the [timeline](timeline.csv), [recovery](recovery.json) and [metrics](metrics.json).\n");
    }
    public void Dispose()
    {
        Console.CancelKeyPress -= Cancel;
        client.Dispose();
        cancellation.Dispose();
        Stop();
        if (changed && (!primary || !standby))
            Action("both", true);
        r.Write("timeline.csv", string.Join('\n', timeline) + "\n");
        r.Json("metrics.json", new
        {
            profile = r.Profile,
            ledger = "FOUR_MEMBER_FIXTURE",
            reads,
            answers,
            writes,
            acknowledgements = acks,
            rejected,
            unknown_replies = unknown,
            early_reads_missed = earlyLoss,
            early_reads_planned = earlyLoss.HasValue ? 3 : 0,
            recovery = firstAfter > 0 ? "VERIFIED" : cutAt > 0 ? "UNRESOLVED" : "NOT_REQUESTED",
            unresolved_lower_bound_ms = cutAt > 0 && firstAfter == 0 ? Ms - cutAt : (double?)null,
            unique_verified = verified.Count,
            outstanding = pending.Count,
            oldest_pending_ms = oldest,
            max_observed_intercommit_ms = commits.Zip(commits.Skip(1), (a, b) => b - a).DefaultIfEmpty().Max(),
            verified_route_ms = routeAt > 0 ? routeAt - cutAt : (double?)null,
            first_verified_commit_ms = firstAfter > 0 ? firstAfter - cutAt : (double?)null,
            elapsed_ms = Ms
        });
    }
}
