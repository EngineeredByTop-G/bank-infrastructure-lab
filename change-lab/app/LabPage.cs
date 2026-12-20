using System.Net;

static class LabPage
{
    static string H(string text) => WebUtility.HtmlEncode(text);
    static readonly Dictionary<string, string> Names = new()
    {
        ["N01"] = "Preflight",
        ["N02"] = "Failover",
        ["N03"] = "Deferral",
        ["N04"] = "Outage",
        ["N05"] = "Stall",
        ["N06"] = "Lost reply",
        ["N07"] = "Quorum",
        ["N08"] = "Recovery"
    };
    static string Shell(string content) => $"""
        <!DOCTYPE html><html lang="en"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>Change Lab · Router maintenance</title><link rel="stylesheet" href="/lab.css">
        <script defer src="/progress.js"></script></head><body>
        <header><div class="wrap top"><a class="brand" href="/">
        <svg viewBox="0 0 36 32" width="36" height="32" aria-hidden="true"><path d="M4 17 18 4 32 17 18 28Z" fill="none" stroke="#6ee4cb" stroke-width="2.5"/>
        <g fill="#fff"><circle cx="4" cy="17" r="4"/><circle cx="32" cy="17" r="4"/><circle cx="18" cy="4" r="4"/><circle cx="18" cy="28" r="4"/></g></svg>Change Lab</a>
        <nav><a href="/">Latest run</a>{(Trials.HasReference ? "<a href='/runs/reference'>FRR recording</a>" : "")}<a href="/history">History</a></nav></div></header>
        <main class="wrap">{content}</main>
        <footer class="wrap">Gowtham Gowda Nagaraju &nbsp; / &nbsp; Bank infrastructure lab &nbsp; · &nbsp; Synthetic settlement</footer></body></html>
        """;

    public static string History()
    {
        string Row(string id)
        {
            try
            {
                var t = Trials.Open(id);
                return $"<a class='entry' href='/runs/{id}'><span>{t.Started:dd MMM yyyy · HH:mm:ss} UTC</span><strong>{H(t.Campaign)}</strong><code>{id}</code><b>{H(t.Outcome)} ↗</b></a>";
            }
            catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException)
            {
                return $"<p>{id} · Unable to verify the saved files.</p>";
            }
        }
        return Shell("<h1>Run history</h1><p>Each run has an independent journal and a checksummed evidence bundle.</p><section>" +
            (Trials.HasReference ? Row("reference") : "") + string.Concat(Trials.Ids().Select(Row)) + "</section>");
    }

    static string Diagram(string stage, bool onStandby)
    {
        bool blackout = stage == "N04";
        bool offA = blackout || onStandby, offB = blackout || stage == "N03";
        string a = offA ? "down" : "active", b = offB ? "down" : onStandby ? "active" : "ready";
        string Node(int x, int y, string id, string type, string label) => $"""
            <g class="{type}" transform="translate({x} {y})"><circle r="23"/><text y="6">{id}</text><text class="label" y="44">{label}</text></g>
            """;
        string caption = blackout ? "Data paths isolated" : onStandby ? "C → R1 → R3 → R4 → S" : "C → R1 → R2 → R4 → S";
        return $"""
            <figure><figcaption><span>ROUTE SNAPSHOT</span><strong>{caption}</strong></figcaption>
            <svg viewBox="0 0 664 250" role="img" aria-label="{caption}. R2 cost 10 per link, R3 cost 30 per link.">
            <path class="edge {(blackout ? "ready" : "active")}" d="M52 120H177 M487 120H612"/>
            <path class="edge {a}" d="M177 120 332 38 487 120"/><path class="edge {b}" d="M177 120 332 192 487 120"/>
            <text class="cost" x="237" y="64">10</text><text class="cost" x="427" y="64">10</text>
            <text class="cost" x="237" y="184">30</text><text class="cost" x="427" y="184">30</text>
            {Node(52, 120, "C", "end", "Client")}{Node(177, 120, "R1", "end", "Ingress")}
            {Node(332, 38, "R2", a, offA ? "Offline" : "Primary")}{Node(332, 192, "R3", b, offB ? "Offline" : "Standby")}
            {Node(487, 120, "R4", "end", "Egress")}{Node(612, 120, "S", "end", "Service")}
            </svg><div class="legend"><span>Selected</span><span>Available</span><span>Offline</span><small>OSPF link costs</small></div></figure>
            """;
    }

    static (string, string, string, string) Detail(Trial trial, string s)
    {
        var m = trial.Metrics;
        string Time(string key) => m.GetProperty(key).GetDouble().ToString("F1") + " ms";
        return s switch
        {
            "N01" => (trial.Read("prediction.json").GetProperty("decision").GetString()!, "Standby proved both ways",
                "R3 carried the canary. After R2 returned, three consecutive writes committed. The plan matched and the queue was empty.", "prediction.json"),
            "N02" => ("VERIFIED", "R3 carried the traffic",
                $"Both directions were confirmed by {Time("verified_route_ms")}. The first fresh write was verified by {Time("first_verified_commit_ms")}. Early reads missed {m.GetProperty("early_reads_missed")} of 3.", "switched.txt"),
            "N03" => (trial.Read("defer.json").GetProperty("decision").GetString()!, "Keep R2 in service",
                "R3 was unavailable. R2 still answered, but taking it offline would remove the only working path. The change stopped here.", "defer.json"),
            "N04" => ("ISOLATED", "Two causes of silence",
                "With the listener stopped, R2 still had a route. After restart the service answered. With both paths down, the listener was up and unreachable.", "outage.json"),
            "N05" => (trial.Read("http-control.json").GetProperty("correct").GetString()!, "Reads hid a stalled write",
                $"All three reads answered. No new commit arrived during the three one-second probes. The oldest pending write reached {Time("oldest_pending_ms")}.", "http-control.json"),
            "N06" => ("COMMITTED", "One transfer after a lost reply",
                "The service committed TX19 before dropping the response. Lookup and retry returned the same EV19. Client A received three units once.", "instruction.json"),
            "N07" => ("VERIFIED", "Three connected voters",
                "Both pairs stalled. The pending receipt survived a restart. A group of three committed it. Five of the sixteen membership combinations have enough votes.", "quorum.json"),
            _ => ("RESTORED", "Primary service restored",
                "Both directions through R2 were checked. Every accepted instruction was resolved and a fresh probe committed." +
                (trial.Routed ? " Terraform reported no changes." : " Routing was simulated."), "recovery.json")
        };
    }

    public static string Report(Trial t)
    {
        Require(t.Outcome == "PASS", "A passing rehearsal is required");
        var stages = Names.Keys.Where(key => t.Checks.Any(c => c.StartsWith(key + " "))).ToArray();
        var css = File.ReadAllText("lab.css");
        string Panel(string s)
        {
            var (badge, title, description, file) = Detail(t, s);
            bool standby = s == "N02" || (s == "N06" && t.Text("timeline.csv").Contains(",N06,route_standby,"));
            return $"""
                <section class="review" id="{s}">{Diagram(s, standby)}
                <article><div class="kicker">{s} &nbsp; / &nbsp; {Names[s]}</div>
                <b class="pill {(s is "N03" or "N04" or "N05" ? "warn" : "")}">{H(badge)}</b>
                <h2>{H(title)}</h2><p>{H(description)}</p><a href="#{file}">Inspect {file} ↗</a></article></section>
                """;
        }
        return $"""
            <!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Change Lab · {H(t.Campaign)}</title><style>{css}</style></head>
            <body class="offline"><header><div class="wrap top"><strong class="brand">Change Lab</strong>
            <nav><a href="#metrics.json">Metrics</a><a href="#timeline.csv">Timeline</a></nav></div></header>
            <main class="wrap"><div class="eyebrow">{(t.Routed ? "Recorded Linux routing · FRRouting" : "Simulated routing")} &nbsp; / &nbsp; Four-member fixture</div>
            <h1>Router maintenance</h1><p>{H(t.Campaign)} &nbsp; · &nbsp; {t.Started:dd MMM yyyy, HH:mm:ss} UTC</p>
            <div class="strip"><b>✓ PASS &nbsp; / &nbsp; {stages.Length} verified</b><span>{H(t.Read("manifest.json").GetProperty("run_id").GetString()!)}</span></div>
            <nav class="tabs">{string.Concat(stages.Select(s => $"<a href='#{s}'><span>{s}</span>{Names[s]}</a>"))}</nav>
            {string.Concat(stages.Select(Panel))}
            <h2>Recorded evidence</h2><p>Expand any file to inspect the recorded observations. The manifest lists checksums for the original files.</p>
            {string.Concat(t.Files.OrderBy(f => f.Key).Select(f => $"<details id='{f.Key}'><summary>{f.Key}</summary><pre>{H(f.Value)}</pre></details>"))}
            </main><footer class="wrap">Gowtham Gowda Nagaraju &nbsp; / &nbsp; Synthetic settlement</footer></body></html>
            """;
    }

    public static string Render(Trial t, string token, string? stage)
    {
        string url = "/runs/" + t.Id;
        string choices = string.Concat(Trials.Options.Where(p => p.Key != "reference").Select(p =>
            $"<option value='{p.Key}'{(p.Key == t.Mode ? " selected" : "")}>{p.Value}</option>"));
        string controls = $"""
            <form method="post" action="/run"><input type="hidden" name="token" value="{token}">
            <label for="mode">New simulation</label><select name="experiment" id="mode">{choices}</select>
            <button type="submit">Run experiment <span>→</span></button></form>
            """;
        string head = $"""
            <div class="intro"><div><div class="eyebrow">{(t.Routed ? "Recorded Linux routing · FRRouting" : "Simulated routing")} &nbsp; / &nbsp; Four-member fixture</div>
            <h1>Router maintenance</h1><p>{H(t.Campaign)} &nbsp; · &nbsp; {t.Started:dd MMM yyyy, HH:mm:ss} UTC</p></div>{controls}</div>
            """;
        if (t.Outcome != "PASS")
            return Shell(head + $"<section><h2>Run failed</h2><p>{H(t.Read("result.json").GetProperty("error").ToString())}</p><a href='{url}/evidence'>Download diagnostic evidence</a></section>");
        var stages = Names.Keys.Where(key => t.Checks.Any(c => c.StartsWith(key + " "))).ToArray();
        string s = stage != null && stages.Contains(stage) ? stage : t.Mode switch
        {
            "all" or "reference" or "switch" => "N02",
            _ => stages.First()
        };
        string tabs = string.Concat(stages.Select(key => $"<a href='{url}?stage={key}' {(s == key ? "aria-current='page'" : "")}><span>{key}</span>{Names[key]}</a>"));
        var (badge, title, description, file) = Detail(t, s);
        var rows = t.Text("timeline.csv").Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1)
            .Select(line => line.Split(',')).Where(row => row[1] == s).ToArray();
        bool standby = s == "N02" || (s == "N06" && rows.Any(row => row[2] == "route_standby"));
        string Row(string[] r) => $"""
            <tr><td>{H(r[7])}</td><td>{H(r[2].Replace("route_primary", "R2").Replace("route_standby", "R3"))}</td>
            <td>{H(r[8])}</td><td>{H(r[9])}</td><td>{H(r[11])}</td><td>{H(r[10])}</td></tr>
            """;
        string M(string key) => H(t.Metrics.GetProperty(key).ToString());
        string Stat(string name, string value, string hint) => $"<div><small>{name}</small><strong>{value}</strong><p>{hint}</p></div>";
        string Files() => string.Concat(t.Files.Keys.Order().Select(f => $"<a href='{url}/files/{f}'>{f}</a>"));
        string caption = s == "N04" ? "Blackout control" : s == "N01" ? "After canary" : Names[s];
        return Shell($"""
            {head}
            <div class="strip"><div><b>✓ &nbsp; PASS</b> &nbsp; {stages.Length} {(stages.Length == 1 ? "scenario" : "scenarios")} verified</div>
            <nav><a href="{url}/report">Offline report ↓</a><a href="{url}/evidence">Download evidence ↓</a></nav></div>
            <nav class="tabs" aria-label="Scenarios">{tabs}</nav>
            <section class="review">{Diagram(s, standby)}
            <article><div class="kicker">{s} &nbsp; / &nbsp; {caption}</div>
            <b class="pill {(s is "N03" or "N04" or "N05" ? "warn" : "")}">{H(badge)}</b>
            <h2>{H(title)}</h2><p>{H(description)}</p>
            <a href="{url}/files/{file}">Inspect {file} ↗</a></article></section>
            <div class="line"><h2>Run totals</h2><small>Includes retries and intentional faults</small></div>
            <section class="stats">
            {Stat("Status reads", M("answers") + " / " + M("reads"), "responses / probes")}
            {Stat("Acknowledgements", M("acknowledgements") + " / " + M("writes"), M("unknown_replies") + " lost · " + M("rejected") + " rejected")}
            {Stat("Verified commits", M("unique_verified"), "unique instructions")}
            {Stat("Outstanding", M("outstanding"), "accepted instructions")}</section>
            <div class="line"><h2>{s} event timeline</h2><a href="{url}/files/timeline.csv">All events ↗</a></div>
            <section class="scroll"><table><thead><tr><th>At · ms</th><th>Path</th><th>Operation</th><th>Result</th><th>Latency · ms</th><th>Observation</th></tr></thead>
            <tbody>{string.Concat(rows.Select(Row))}</tbody></table></section>
            <small>Times use one monotonic observer clock. Path labels show the intended route. Route checks and commits are separate observations.</small>
            <details><summary>Evidence files · {t.Files.Count} &nbsp; / &nbsp; {H(t.Read("manifest.json").GetProperty("run_id").GetString()!)}</summary><div class="files">{Files()}</div></details>
            """);
    }
}
