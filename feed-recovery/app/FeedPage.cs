using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using static FeedCase;

static class FeedPage
{
    static string H(string value) => WebUtility.HtmlEncode(value);
    static string Profile(string mode) => mode == "udp" ? "UDP loopback" : "File replay";
    static bool HasRecordings => File.Exists("reference/story.json") && File.Exists("reference/results.csv");
    static string Shell(string body, bool offline = false)
    {
        string style = offline ? $"<style>{File.ReadAllText("feed.css")}</style>" : "<link rel='stylesheet' href='/feed.css'>";
        string links = offline ? "<a href='#trace'>Trace</a><a href='#evidence'>Evidence</a>" :
            "<a href='/'>Latest run</a>" + (HasRecordings ? "<a href='/recordings'>Lab results</a>" : "") + "<a href='/history'>History</a>";
        return $"""
            <!doctype html><html lang="en"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Feed Recovery · Bank infrastructure lab</title>{style}</head><body>
            <header><div class="bar wrap"><strong class="brand">
            <svg width="36" height="30" viewBox="0 0 36 30" aria-hidden="true">
            <path d="M2 5h8l10 10h13M2 25h8l10-10M28 10l5 5-5 5" stroke="#70e6cc" fill="none" stroke-width="2.8" stroke-linecap="round" stroke-linejoin="round"/>
            <circle cx="3" cy="5" r="3" fill="white"/><circle cx="3" cy="25" r="3" fill="white"/></svg>Feed Recovery</strong>
            <nav>{links}</nav></div></header><main class="wrap">{body}</main>
            <footer class="wrap">Gowtham Gowda Nagaraju &nbsp; / &nbsp; Bank infrastructure lab &nbsp; · &nbsp; Synthetic FUND</footer></body></html>
            """;
    }

    public static string History()
    {
        string Item(string id)
        {
            try
            {
                var c = Load(id).Card;
                return $"<a class='past' href='/runs/{id}'><span>{c.Started:dd MMM yyyy · HH:mm:ss} UTC</span><b>{H(Modes[c.Mode])}</b><span>{Profile(c.Transport)}</span><code>{H(c.State)}</code></a>";
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or JsonException)
            {
                return $"<p>{id} · Evidence check failed.</p>";
            }
        }
        return Shell("<h1>Run history</h1><p>Every run starts from the opening checkpoint. A continuation keeps its parent intact.</p><section>" +
            string.Concat(Ids().Select(Item)) + "</section>");
    }

    static string[] ReadReference(string name, string manifest, string command, string subdir = "")
    {
        var m = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes("reference/" + subdir + manifest));
        string file = "reference/" + subdir + name;
        var data = File.ReadAllBytes(file);
        Check(m.GetProperty("command").GetString() == "make " + command && m.GetProperty("outcome").GetString() == "PASS" &&
            m.GetProperty("files").GetProperty(name).GetString() == Convert.ToHexStringLower(SHA256.HashData(data)), "UNVERIFIED_RECORDING");
        return [m.GetProperty("run_id").GetString()!, System.Text.Encoding.UTF8.GetString(data)];
    }
    public static string Recordings(bool offline = false)
    {
        Check(HasRecordings, "NO_RECORDING");
        var results = ReadReference("results.csv", "bench-manifest.json", "bench");
        var story = ReadReference("story.json", "story-manifest.json", "story-routed");
        var s = JsonSerializer.Deserialize<JsonElement>(story[1]);
        JsonElement Live(string name) => JsonSerializer.Deserialize<JsonElement>(ReadReference(name, "story-manifest.json", "story-routed")[1]);
        var metrics = Live("metrics.json");
        string Time(string key) => metrics.GetProperty(key).GetDouble().ToString("F1");
        var gap = s.GetProperty("gap");
        var end = s.GetProperty("final");
        var phases = new[] { "01 · Reconcile", "02 · Rebuild", "03 · Detect gap", "04 · Replay" };
        var decisions = s.GetProperty("decisions").EnumerateArray().Select((d, i) =>
            $"<div><small>{phases[i]}</small><strong>{H(d.GetProperty("outcome").ToString())}</strong><p>A holds {d.GetProperty("held")} / 51<br>Mirror {d.GetProperty("applied")} · Head {d.GetProperty("head")}</p><code>{H(d.GetProperty("id").ToString())}</code></div>");
        string Variant(string mode, string label)
        {
            var result = ReadReference("story.json", "manifest.json", "story-" + mode, mode + "/");
            var value = JsonSerializer.Deserialize<JsonElement>(result[1]);
            var decision = value.GetProperty("decisions")[3];
            return $"<tr><td>{label}</td><td>{H(value.GetProperty("final").GetProperty("state").ToString())}</td><td>{decision.GetProperty("applied")}</td><td>{H(decision.GetProperty("outcome").ToString())}</td><td>{H(result[0])}</td></tr>";
        }
        var trials = results[1].Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(l => l.Split(',')).ToArray();
        Check(trials.Length == 108, "BENCHMARK_COUNT");
        string Row(IEnumerable<string[]> group)
        {
            var t = group.First();
            var values = group.Where(r => r[20] != "NA").Select(r => long.Parse(r[20]) / 1e6).ToArray();
            string p99 = values.Length == 0 ? "—" : $"{values.Min():F3}–{values.Max():F3}";
            return $"<tr><td>{string.Join(", ", group.Select(r => H(r[0])))}</td><td>{H(t[1])}</td><td>{H(t[4])}</td><td>{H(t[3])}</td><td>{H(t[2])}</td><td>{group.Sum(r => int.Parse(r[7]))} / {group.Sum(r => int.Parse(r[6]))}</td><td>{p99}</td></tr>";
        }
        var groups = trials.GroupBy(t => (t[1], t[4], t[3], t[2]));
        return Shell($"""
            <div class="eyebrow">Recorded evidence &nbsp; / &nbsp; FRRouting · Four-member fixture</div>
            <h1>The missing nineteenth event</h1>
            <p>TX19 committed once. The reply was lost and both publishers skipped EV19. The independent head exposed the gap at 19. Replay updated the mirror.</p>
            <section class="stats decisions">{string.Concat(decisions)}</section>
            <small>Routed incident &nbsp; · &nbsp; {H(story[0])}</small>
            <section class="incident">
            <div><div class="eyebrow">Register · event 18</div><h2>100 units on each book</h2>
            <p>Official A / B / C held 48 / 32 / 20. The mirror had 54 / 29 / 17. Rebuilding fixed all three differences. A still needed three units.</p></div>
            <div><div class="eyebrow">Change Lab · R3</div><h2>{H(Live("prediction.json").GetProperty("decision").ToString())}</h2>
            <p>Both directions verified by {Time("verified_route_ms")} ms. Fresh commit by {Time("first_verified_commit_ms")} ms. With R3 unavailable, the review returned {H(Live("defer.json").GetProperty("decision").ToString())}.</p></div>
            <div><div class="eyebrow">Feed Recovery · EV19</div><h2>Mirror {gap.GetProperty("cursor")} → {end.GetProperty("cursor")}</h2>
            <p>Replay supplied 19. The receiver suppressed {end.GetProperty("late")} late copy. Final A / B / C holdings were {string.Join(" / ", end.GetProperty("positions").EnumerateArray())}.</p></div>
            </section>
            <h2>When the request must stay on hold</h2>
            <p>Separate simulations with the same posting and different recovery evidence.</p>
            <section class="scroll"><table><thead><tr><th>Condition</th><th>Receiver</th><th>Mirror</th><th>Final decision</th><th>Run</th></tr></thead>
            <tbody>{Variant("unavailable", "Replay unavailable")}{Variant("conflict", "Changed amount")}{Variant("no-head", "Unknown head")}</tbody></table></section>
            <h2 id="trace">Useful delivery on UDP loopback</h2>
            <p>One-second trials on a shared host. Each row combines three repeats. The p99 range covers released records only. Compare completion counts first.</p>
            <section class="scroll"><table><thead><tr><th>Trials</th><th>Events/s</th><th>Slots</th><th>Fault</th><th>Mode</th><th>Released / offered</th><th>Useful p99 · ms</th></tr></thead>
            <tbody>{string.Concat(groups.Select(Row))}</tbody></table></section>
            <small id="evidence">108 trials &nbsp; · &nbsp; {H(results[0])} &nbsp; · &nbsp; A100 drops every 100th event on A. Burst drops ten consecutive events on both legs every 500.</small>
            """, offline);
    }
    static string Form(RunCard c, string token, bool continuation)
    {
        string Mode(string key, string name) => $"<option value='{key}' {(key == c.Mode ? "selected" : "")}>{H(name)}</option>";
        string fields = continuation
            ? $"""
                <input type="hidden" name="parent" value="{c.Id}"><input type="hidden" name="transport" value="{c.Transport}">
                <select name="mode" aria-label="Replay outcome"><option value="resume">Replay available</option><option value="unavailable">Unavailable</option><option value="conflict">Conflicting copy</option></select>
                <button>Resume →</button>
                """
            : $"""
                <label for="experiment">New experiment</label>
                <select name="mode" id="experiment">{string.Concat(Modes.Select(pair => Mode(pair.Key, pair.Value)))}</select>
                <select name="transport" aria-label="Transport"><option value="file">File</option><option value="udp" {(c.Transport == "udp" ? "selected" : "")}>UDP</option></select>
                <button>Run →</button>
                """;
        return $"<form method='post' action='/run'><input type='hidden' name='token' value='{token}'>{fields}</form>";
    }

    static string Matrix(FeedCase run, string[][] trace, int cursor)
    {
        string Cell(string leg, int seq)
        {
            string style = "empty", text = "—";
            if (leg == "Released" && seq <= cursor)
                (style, text) = ("good", "Applied");
            else if (leg == "Replay")
            {
                int requests = trace.Count(x => x[2] == seq.ToString() && x[3] == "request");
                bool repaired = trace.Any(x => x[3] == "repaired");
                bool delivered = repaired && run.Rows("release.csv").Any(x => x[0] == seq.ToString() && x[2] == "replay");
                if (delivered)
                    (style, text) = ("recovered", "Replayed");
                else if (requests > 0)
                    (style, text) = trace.Any(x => x[3] == "exhausted") ? ("loss", "Failed") : repaired ? ("copy", "Matched") : ("wait", "Requested");
            }
            else
            {
                var row = trace.LastOrDefault(x => x[1] == leg && x[2] == seq.ToString());
                if (row != null)
                    (style, text) = row[3] switch
                    {
                        "publisher_omission" => ("loss", "Omitted"),
                        "socket_missing" => ("loss", "Lost"),
                        "duplicate" => ("copy", "Duplicate"),
                        "buffered" => ("wait", "Buffered"),
                        "late_duplicate" => ("copy", "Late copy"),
                        "competing_copy" => ("loss", "Conflict"),
                        _ when row[5] == "INCOMPLETE" => ("loss", "Refused"),
                        _ => ("good", "Received")
                    };
            }
            return $"<span class='cell {style}'>{text}</span>";
        }
        string Row(string key, string label) => $"<b>{label}</b>" + string.Concat(Enumerable.Range(16, 4).Select(n => Cell(key, n)));
        return $"""
            <div class="matrix"><small>Sequence</small><b>16</b><b>17</b><b>18</b><b>19</b>
            {Row("feed_a", "Feed A")}{Row("feed_b", "Feed B")}{Row("Replay", "Replay")}{Row("Released", "Ordered")}</div>
            """;
    }

    public static string Render(FeedCase run, string? token, int? at)
    {
        var c = run.Card;
        bool offline = token == null;
        string url = "/runs/" + c.Id;
        var trace = run.Rows("trace.csv");
        int step = at ?? trace.Length;
        Check(step >= 1 && step <= trace.Length, "BAD_STEP");
        var rows = trace.Take(step).ToArray();
        string[] row = rows.Last();
        int cursor = int.Parse(row[4]);
        bool final = step == trace.Length;
        string state = final ? c.State : row[5];
        bool current = state.StartsWith("CURRENT_THROUGH") && final;
        string note = state switch
        {
            "GAPPED" => (row[14].Trim() == "19-19" ? "Event 19 is missing." : "Missing sequences " + row[14].Trim() + ".") + " The positions below cover the continuous prefix only.",
            "CONFLICT" => "The same identity has two digests. Publication is halted. Inspect both observations in gaps.json.",
            "INCOMPLETE" => "Freshness cannot be certified. " + run.Data.GetProperty("reason"),
            "REFERENCE_MISMATCH" => "The total is 100, but the recipient and account positions differ from the reference. Do not publish.",
            _ when current => "The sequence digest and every account agree with the reference through the advertised head.",
            _ => "This is an intermediate observation. Inspect the remaining arrivals before using these positions."
        };
        string Link(int n, string label) => $"<a href='{url}?step={n}'>{label}</a>";
        string controls = offline ? "" : Form(c, token!, false);
        string follow = !offline && c.Mode == "pause" && final ? Form(c, token!, true) : "";
        string parent = c.Parent == null ? "" : offline ? " · From " + c.Parent : $" · <a href='/runs/{c.Parent}'>Parent run ↗</a>";
        string steps = offline ? "" : $"<nav>{(step > 1 ? Link(step - 1, "← Back") : "")}{(!final ? Link(step + 1, "Next →") + Link(trace.Length, "End") : Link(1, "First step"))}</nav>";
        string downloads = offline ? "" : $"<nav><a href='{url}/report'>Offline report ↓</a><a href='{url}/evidence'>Evidence ZIP ↓</a></nav>";
        string Pos(int i) => $"<div><small>Client {(char)('A' + i)}</small><strong>{H(row[6 + i])}</strong><small>FUND</small></div>";
        string Entry(string[] x) => $"""
            <tr class="{(x[0] == step.ToString() ? "selected" : "")}"><td>{(offline ? H(x[0]) : Link(int.Parse(x[0]), x[0]))}</td>
            <td>{H(x[1])}</td><td>{H(x[2])}</td><td>{H(x[3].Replace('_', ' '))}</td><td>{H(x[4])}</td>
            <td>{H(x[9])}</td><td>{H(x[5])}</td><td>{H(x[15])}</td></tr>
            """;
        string Evidence(string file) => offline
            ? $"<details><summary>{H(file)}</summary><pre>{H(run.Text(file))}</pre></details>"
            : $"<a href='{url}/files/{file}'>{H(file)} ↗</a>";
        var g = run.Data;
        return Shell($"""
            <div class="intro"><div><div class="eyebrow">S1 / E1 &nbsp; · &nbsp; {Profile(c.Transport)} &nbsp; · &nbsp; C++20</div>
            <h1>{H(Modes[c.Mode])}</h1><p>{c.Started:dd MMM yyyy · HH:mm:ss} UTC &nbsp; · &nbsp; Checkpoint 15{parent}</p></div>{controls}</div>
            <section class="board">
            <div class="sequence"><div class="line"><h2>Delivery map</h2><small>Step {step} of {trace.Length}</small>{steps}</div>
            {Matrix(run, rows, cursor)}
            <div class="line"><small>Each cell shows the latest observation for that sequence.</small></div></div>
            <article><div class="eyebrow">Receiver decision</div><b class="pill {(current ? "ok" : "")}">{H(state)}</b>
            <div class="count"><strong>{cursor}</strong> applied <span>/</span> <strong>{(row[13] == "-" ? "?" : H(row[13]))}</strong> head</div>
            <p>{H(note)}</p>{follow}</article></section>
            <div class="line"><h2>Positions at {cursor}</h2><small>{(current ? "Verified" : "Provisional")} · {H(row[9])} buffered · {H(row[10])} bytes</small></div>
            <section class="stats">{Pos(0)}{Pos(1)}{Pos(2)}<div><small>Duplicates</small><strong>{H(row[11])}</strong><small>{H(row[12])} late</small></div></section>
            <div class="line" id="trace"><h2>Arrival trace</h2>{downloads}</div>
            <p class="caption">Run totals &nbsp; · &nbsp; {g.GetProperty("omitted")} publisher omissions &nbsp; · &nbsp; {g.GetProperty("socket_missing")} missing datagrams &nbsp; · &nbsp; {g.GetProperty("requests")} replay requests</p>
            <section class="scroll"><table><thead><tr><th>Step</th><th>Source</th><th>Seq</th><th>Action</th><th>Cursor</th><th>Held</th><th>State</th><th>At · µs</th></tr></thead>
            <tbody>{string.Concat(trace.Select(Entry))}</tbody></table></section>
            <small>Elapsed observer time is measured from receiver startup. File retries use a virtual clock. UDP retries use real time.</small>
            <section id="evidence"><h2>Run evidence</h2><p>{c.Id}</p><div class="files">{string.Concat(run.Files.Keys.Order().Select(Evidence))}</div></section>
            """, offline);
    }
}
