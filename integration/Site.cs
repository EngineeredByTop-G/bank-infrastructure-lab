using System.Text;
using System.Net;
static class Site
{
    static Dictionary<string, string> dirs = [];
    static string? Dir(string cmd) => dirs.GetValueOrDefault(cmd);
    static string A(string cmd, string file, string title)
    {
        var dir = Dir(cmd);
        if (dir == null)
            return "<span>awaiting verified run</span>";
        if (!File.Exists(dir + "/" + file) && File.Exists(dir + "/" + file + ".gz"))
            file += ".gz";
        return $"<a href='../{dir}/{file}'>{title}</a>";
    }
    static string D(string cmd)
    {
        if (Dir(cmd) == null)
            return "<p>awaiting verified run</p>";
        var m = Evidence.Validate(Dir(cmd)!);
        return $"<p class='meta'>{m.GetProperty("profile")} · {m.GetProperty("ledger")} · {A(cmd, "manifest.json", "PASS ↗")}</p>";
    }
    static string R(string name, string file) => "<a href='../" + file + "'>" + name + "</a>";
    static string Outcome(string command, string title, string why)
    {
        if (Dir(command) is not string path)
            return $"<article><h3>{title}</h3><p>awaiting verified run</p></article>";
        var story = Evidence.Read(path + "/story.json");
        var last = story.GetProperty("decisions")[3];
        var head = last.GetProperty("head");
        string known = head.ValueKind == JsonValueKind.Null ? "unknown" : head.ToString();
        return $"""
        <article><span class="kicker">{story.GetProperty("profile")}</span>
        <h3>{title}</h3><strong>{last.GetProperty("outcome")}</strong>
        <p>Mirror {last.GetProperty("applied")} · head {known}</p><p>{why}</p>
        <details><summary>Inspect the run</summary><pre>make {command}</pre>
        <p>{A(command, "story.json", "Evaluation record")} · {A(command, "manifest.json", "Checksums")}</p>
        <small>Evaluation {last.GetProperty("id")}</small></details></article>
        """;
    }
    static string Custody()
    {
        if (Dir("register-demo") is not string path)
            return "<p>awaiting verified run</p>";
        var d = Evidence.Read(path + "/decision.json").GetProperty("initial");
        var rows = d.GetProperty("rows").EnumerateArray().ToArray();
        int total(string s) => rows.Sum(x => x.GetProperty(s).GetInt32());
        return $"<figure><figcaption>FUND / event {d.GetProperty("cut")} &nbsp; · &nbsp; {d.GetProperty("outcome")}</figcaption><table><thead><tr><th>Client</th><th>Official</th><th>Mirror</th><th>Δ units</th></tr></thead><tbody>" +
            string.Concat(rows.Select(x => $"<tr><th>{x.GetProperty("account")}</th><td>{x.GetProperty("official")}</td><td>{x.GetProperty("mirror")}</td><td>{x.GetProperty("delta").GetInt32():+#;-#;0}</td></tr>")) +
            $"</tbody><tfoot><tr><th>Total</th><td>{total("official")}</td><td>{total("mirror")}</td><td>0</td></tr></tfoot></table><p>A requested {d.GetProperty("requested")} units. The official book was {d.GetProperty("shortfall")} short.</p></figure>";
    }
    static void Page(string name, string title, string label, string body)
    {
        string html = $"""
        <!doctype html>
        <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{title} · Gowtham Gowda Nagaraju</title><link rel="stylesheet" href="style.css"></head>
        <body><a class="skip" href="#main">Skip to content</a>
        <header><a class="brand" href="index.html">Gowtham Gowda Nagaraju</a><nav aria-label="Projects"><a href="register.html">Register</a><a href="change.html">Change Lab</a><a href="feed.html">Feed Recovery</a><a href="incident.html">Incident ↗</a></nav></header>
        <main id="main"><div class="kicker">London &nbsp; / &nbsp; {label}</div><h1>{title}</h1>{body}</main>
        <footer>Personal engineering lab · Synthetic holdings · Local evidence
        <p>Codex implemented and ran these experiments from Gowtham’s brief. Owner demonstration and independent review remain open. <a href="../docs/engineering-log.md">Engineering log</a></p></footer></body></html>
        """;
        File.WriteAllText("site/" + name + ".html", html);
    }
    public static void Render(Run r)
    {
        dirs = Evidence.Discover();
        // Prefer portable, checksum-verified examples for links that survive a checkout.
        foreach (var (cmd, bundle) in Evidence.Discover(true))
            dirs[cmd] = bundle;
        foreach (var dir in dirs.Values)
            Evidence.Validate(dir);
        var routed = Dir("lab-test") != null;
        string network = routed ? "lab-test" : "change-demo";
        string story = Dir("story-routed") != null ? "story-routed" : "story";
        string metrics = "awaiting verified run";
        if (Dir(network) is string path)
        {
            var m = Evidence.Read(path + "/metrics.json");
            metrics = $"The observer confirmed both directions by {m.GetProperty("verified_route_ms").GetDouble():F1} ms and a fresh commit by {m.GetProperty("first_verified_commit_ms").GetDouble():F1} ms. {m.GetProperty("outstanding")} accepted instructions remained outstanding.";
        }
        string chart = Dir("bench") is string b && File.Exists(b + "/delay.svg") ? $"<a href='../{b}/delay.svg'><img src='../{b}/delay.svg' alt='Useful p99 and released count by trial'></a><a href='../{b}/burst.svg'><img src='../{b}/burst.svg' alt='Gap detection, replay and release on the publication clock'></a>" : "<p>awaiting verified run</p>";
        Page("index", "Bank infrastructure lab", "Engineering portfolio", $"""
        <div class="hero"><div><p class="lead">A client asks for 51 units. Can the desk release them?</p>
        <p>Follow a transfer through a routing change, a missing update and a client-level reconciliation.</p>
        <a class="go" href="incident.html">Trace the nineteenth event →</a><p class="meta">Run locally · make demo</p></div>{Custody()}</div>
        <h2>Choose a decision</h2>
        <a class="row" href="register.html"><span>01 / Custody</span>Which holding can operations trust? ↗</a>
        <a class="row" href="change.html"><span>02 / Networks</span>Can the primary router go offline? ↗</a>
        <a class="row" href="feed.html"><span>03 / Markets</span>Did the stream really end? ↗</a>
        <p>{R("Reproduce the lab", "README.md")} · {R("Build status", "BUILD_STATUS.md")}</p>
        """);
        Page("register", "Who owns the units?", "01 / Custody", $"""
        <p class="lead">A total can conceal a transfer between clients. Releasing 51 on a false allocation could overdraw the official book.</p>{Custody()}
        <h2>Rebuild the mirror</h2><p>Checkpoint → journal → two snapshots at one cutoff → SQL exceptions → read-only decision</p>
        <pre>make register-demo</pre><p>Compare the three rows, then check the repaired decision. Matching books still leave a shortfall.</p>
        {D("register-demo")}<p>{A("register-demo", "reconciliation.csv", "Rows")} · {A("register-demo", "decision.json", "Decisions")} · {A("register-demo", "restart-test.json", "Process exits")} · {R("Fault input", "fixtures/v1/bad-mirror-18.csv")} · {R("Independent SQL", "register/sql/reconcile.sql")}</p>
        <h2>Limit</h2><p>The local authority is assumed. A second writer would require a new ownership and ordering model. {R("Custody note", "docs/custody-incident.md")}</p>
        """);
        Page("change", "Can R2 leave service?", "02 / Network engineering", $"""
        <p class="lead">Defer when R3 cannot carry a return packet. A route entry alone leaves the desk exposed.</p>
        <figure><pre>              R2  cost 10 per link
                    ╱    ╲
        Client ── R1        R4 ── Service
                    ╲    ╱
              R3  cost 30 per link</pre><figcaption>R1 and R4 are shared. The isolated collector has no service route.</figcaption></figure>
        <h2>Rehearse the change</h2><pre>make change-demo
        # provisioned Linux guest
        make lab-test</pre>
        {D(network)}<p>{metrics}</p><p>{A(network, "prediction.json", "Prediction")} · {A(network, "timeline.csv", "Timeline")} · {A(network, "defer.json", "Defer")} · {A(network, "canary.txt", "Canary")} · {A(network, "routes.txt", "Routes")} · {R("Topology", "change-lab/infra/main.tf")} · {R("Path checks", "change-lab/route.sh")}</p>
        <h2>Limit</h2><p>All nodes share one machine. The ledger uses a voting fixture. Rehearse independent failures before extrapolating. {R("Change review", "docs/change-review.md")}</p>
        """);
        Page("feed", "What if the last packet vanishes?", "03 / Markets connectivity", $"""
        <p class="lead">An ordered prefix can leave a desk trading on stale holdings. The publisher supplies an independent ending sequence.</p>
        <figure>16 → 17 → 18 → <strong>gap [19,19]</strong> → replay → 19<p>Both legs omit the same credit. A later duplicate changes no position.</p></figure>
        <pre>make feed-demo feed-udp
        make bench</pre>{D("feed-udp")}
        <p>{A("feed-udp", "trace.csv", "UDP trace")} · {A("feed-udp", "gaps.json", "Positions")} · {R("Oracle", "fixtures/v1/expected-positions.csv")} · {R("Tests", "feed-recovery/tests.hpp")}</p>
        <h2>Useful delay and completion</h2>{D("bench")}{chart}
        <p>Check completion before comparing the delays. Waiting for replay can increase p99 while releasing more of the journal.</p><p>{A("bench", "benchmark.md", "All repeats")} · {A("bench", "results.csv", "Trial statistics")} · {A("bench", "trace.csv", "Raw timestamps")} · {A("bench", "replay-requests.csv", "Requests")}</p>
        <h2>Limit</h2><p>Loopback shares a kernel and a clock. Longer gaps or greater loads could exhaust the pending buffer. {R("Benchmark note", "docs/benchmark.md")}</p>
        """);
        var decisions = Dir(story) is string s ? string.Concat(Evidence.Read(s + "/story.json").GetProperty("decisions").EnumerateArray().Select(d => $"<li><strong>{d.GetProperty("outcome")}</strong><br>Official {d.GetProperty("held")} · mirror cursor {d.GetProperty("applied")} · head {d.GetProperty("head")}</li>")) : "";
        Page("incident", "The missing nineteenth event", "04 / Five-minute demonstration", $"""
        <p class="lead">One instruction. One lost response. Four decisions.</p>{D(story)}
        <p>TX19 commits before its reply is dropped. The service finds EV19 by instruction ID. Both feed legs deliberately withhold it. Only a new evaluation can approve the request after replay.</p>
        <ol>{decisions}</ol><pre>make story</pre>
        <p>{A(story, "story.json", "Case record")} · {A(story, "instruction.json", "Receipt")} · {A(story, "pause/gaps.json", "Gap")} · {A(story, "resume/ordered.csv", "Released stream")} · {A(story, "timeline.csv", "Probe log")}</p>
        <h2>What changes the decision?</h2>
        <p>Keep the same transfer and change the evidence available to the operator. Expand a case to see its command and recorded decision.</p>
        <section class="outcomes" aria-label="Compare four outcomes">
        {Outcome("story", "Replay succeeds", "The missing credit arrives once. A second copy has no economic effect.")}
        {Outcome("story-unavailable", "Replay is unavailable", "The service confirms 19. Two attempts fail to retrieve the last event.")}
        {Outcome("story-conflict", "A copy changes amount", "Two payloads claim the same identity. The mirror keeps its last trusted position.")}
        {Outcome("story-no-head", "The ending signal is lost", "Both books agree. The desk still needs independent evidence that the stream is current.")}
        </section>
        <p>{R("Five-minute interview script", "docs/demo.md")} · {R("Integration runner", "integration/Story.cs")}</p>
        """);
        Evidence.Links("site");
        r.Pass("five static pages and local evidence links");
        r.Json("sources.json", dirs);
    }
}
