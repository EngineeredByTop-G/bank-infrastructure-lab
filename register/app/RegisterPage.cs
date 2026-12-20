using System.Net;

static class RegisterPage
{
    static string H(object? value) => WebUtility.HtmlEncode(value?.ToString() ?? "—");
    static string Options(string selected) => string.Concat(new[] { "A", "B", "C" }.Select(a =>
        $"<option value='{a}' {(selected == a ? "selected" : "")}>Client {a}</option>"));
    static string Label(string outcome) => outcome switch
    {
        "HOLD_RECONCILIATION" => "Allocation mismatch",
        "HOLD_INSUFFICIENT" => "Insufficient units",
        "PENDING_SYNC" => "Waiting for sync",
        "HOLD_CONFLICT" => "Identity conflict",
        "ELIGIBLE" => "Eligible",
        _ => "Invalid request"
    };
    static string Summary(Decision d) => d.Outcome switch
    {
        "HOLD_RECONCILIATION" when d.Comparison?.Exceptions > 0 => $"The mirror disagrees with the official book on {d.Comparison.Exceptions} holdings. Resolve the allocation before release.",
        "HOLD_RECONCILIATION" => "The requested holding is missing from the official book.",
        "HOLD_INSUFFICIENT" => $"The books agree. Client {H(d.Account)} needs {d.Shortfall} more units to qualify.",
        "PENDING_SYNC" when d.Head == null => "The source head is unknown. A fresh check needs a trusted ending signal.",
        "PENDING_SYNC" => $"The mirror is at {d.Applied}. Replay the missing journal entries through {d.Head}.",
        "HOLD_CONFLICT" => "A changed instruction reused an identity. Posting and replay are frozen. Inspect the attempt in the journal.",
        "ELIGIBLE" => "Both books agree at the latest cutoff. This check has no debit or settlement effect.",
        _ => "Choose an existing client and a positive whole number of units."
    };
    static string Pill(Decision d) => $"<span class='pill {(d.Outcome == "ELIGIBLE" ? "good" : d.Outcome == "PENDING_SYNC" ? "wait" : "hold")}'>{H(d.Outcome)}</span>";
    static string Quantity(long? units) => units?.ToString("N0") ?? "—";
    static string Flash(DeskState s, string? code)
    {
        var a = s.Attempts.LastOrDefault();
        string? text = code switch
        {
            "repair" => $"Mirror rebuilt through event {s.Current.Applied}. Previous decisions are preserved.",
            "post" when a != null => $"{H(a.Id)} · {H(a.Receipt.State)} · {H(a.Receipt.EventId ?? a.Receipt.Reason)}. Journal entries are unique by instruction.",
            "evaluate" => "A new decision was recorded. No units moved.",
            "STALE_FORM" => "This case has changed since the page opened. No action was taken. Review the latest figures.",
            "SELF_TRANSFER" => "Choose different clients for the transfer.",
            "QUARANTINED" => "This case is quarantined. Open a new case to continue.",
            "REBUILD_FIRST" => "Rebuild the mirror before posting.",
            "BAD_ID" => "Use letters, numbers, underscores or hyphens for the instruction ID.",
            null => null,
            _ => "Check the client and use positive whole units within the 64-bit limit."
        };
        return text == null ? "" : $"<p class='flash' role='status'>{text}</p>";
    }
    static string Holdings(DeskState s, string fields)
    {
        var d = s.Current;
        string Row(Break b)
        {
            var delta = b.Delta?.ToString("+#,0;-#,0;0") ?? "—";
            return $"<tr><th scope='row'><span class='avatar'>{H(b.Account)}</span>Client {H(b.Account)}</th><td>{Quantity(b.Official)}</td><td>{Quantity(b.Mirror)}</td><td class='{(b.Delta is null or 0 ? "" : "diff")}'>{delta}</td></tr>";
        }
        var rows = d.Rows.Length > 0 ? d.Rows : s.Mirror.Select(m =>
        {
            // Show unmatched snapshots side by side. SQL deltas require a common cut.
            return new Break(m.Asset, m.Account, s.Official.Single(x => x.Asset == m.Asset && x.Account == m.Account).Units, m.Units, null, "STALE");
        }).ToArray();
        string button = s.Imported ? "Rebuild mirror" : $"Replay through {d.Cut}";
        string sync = d.Conflict == null && (s.Imported || d.Applied != d.Cut)
            ? $"<form method='post'>{fields}<button name='action' value='repair'>{button} <span aria-hidden='true'>→</span></button></form>" : "";
        var controls = s.Imported ? "<p class='small'>Rebuild the imported mirror to enable transfers. The original snapshot stays in the audit record.</p>" :
            d.Conflict != null ? "<p>Posting suspended. Inspect the journal for the conflict.</p>" : $$"""
            <form method="post" class="stack">{{fields}}
              <label>Instruction ID<input name="id" value="{{s.NextId}}" maxlength="64" pattern="[A-Za-z0-9_\-]+" required></label>
              <div class="pair"><label>From<select name="from">{{Options("B")}}</select></label><label>To<select name="to">{{Options("A")}}</select></label></div>
              <label>Transfer units<input name="units" type="text" inputmode="numeric" pattern="[1-9][0-9]*" maxlength="19" value="3" required></label>
              <button class="outline" name="action" value="post">Post to official book</button>
            </form>
            """;
        return $$"""
        <div class="columns">
          <div class="stack">
            <section class="panel decision">
              <div class="flex">{{Pill(d)}}<span class="number">Event {{d.Cut}}</span></div>
              <h2>{{Label(d.Outcome)}}</h2><p>{{Summary(d)}}</p>
              <div class="metrics"><div>Client {{H(d.Account)}} requests<b>{{Quantity(d.Requested)}}</b></div><div>Official holding<b>{{Quantity(d.Held)}}</b></div><div>Shortfall<b>{{Quantity(d.Shortfall)}}</b></div></div>
              {{sync}}
            </section>
            <section class="panel ledger">
              <div class="flex"><h2>Client holdings</h2><span class="tag">{{(d.Comparison == null ? "Different cutoffs" : $"{d.Comparison.Exceptions} breaks")}}</span></div>
              <div class="scroll"><table><thead><tr><th>Account</th><th>Official · {{d.Cut}}</th><th>Mirror · {{d.Applied}}</th><th>Delta</th></tr></thead>
              <tbody>{{string.Concat(rows.Select(Row))}}</tbody>
              <tfoot><tr><th>Total</th><td>{{Quantity(d.Comparison?.Official.Units)}}</td><td>{{Quantity(d.Comparison?.Mirror.Units)}}</td><td>{{(d.Comparison == null ? "—" : Quantity(d.Comparison.Mirror.Units - d.Comparison.Official.Units))}}</td></tr></tfoot></table></div>
              <p class="small">{{(d.Comparison == null ? "Totals and differences are withheld until both cutoffs align." : "Delta = mirror minus official, in whole FUND units.")}}</p>
            </section>
          </div>
          <aside class="stack">
            <section class="panel"><h2>Check eligibility</h2><p class="small">Records a decision without moving units.</p>
              <form method="post" class="stack">{{fields}}
                <label>Account<select name="account">{{Options(d.Account)}}</select></label>
                <label>Requested units<input name="units" value="{{d.Requested}}" type="text" inputmode="numeric" pattern="[1-9][0-9]*" maxlength="19" required></label>
                <label class="check"><input type="checkbox" name="unknown"> Withhold source head for this check</label>
                <button name="action" value="evaluate">Run check</button>
              </form>
            </section>
            <section class="panel"><h2>New transfer</h2>{{controls}}</section>
          </aside>
        </div>
        """;
    }
    static string Journal(DeskState s)
    {
        var rows = s.Journal.Reverse().Select(e => $"<tr><th>{e.Seq}</th><td>{H(e.EventId)}</td><td>{H(e.InstructionId)}</td><td>{H(e.From)} → {H(e.To)}</td><td>{e.Units}</td><td>{(s.Imported ? "Imported" : e.Seq <= s.Current.Applied ? "Applied" : "Pending")}</td></tr>");
        var attempts = s.Attempts.Reverse().Select(x => $"<tr><th>{H(x.Id)}</th><td>{x.At:HH:mm:ss}</td><td>{H(x.From)} → {H(x.To)}</td><td>{x.Units}</td><td>{H(x.Receipt.State)}</td><td>{H(x.Receipt.Reason ?? x.Receipt.EventId)}</td></tr>");
        return $$"""
        <div class="stack">
        <section class="panel"><h2>Committed events</h2><p>Opening checkpoint 15 · A 50 / B 30 / C 20</p>
        <div class="scroll"><table><thead><tr><th>Sequence</th><th>Event</th><th>Instruction</th><th>Transfer</th><th>Units</th><th>Mirror</th></tr></thead><tbody>{{string.Concat(rows)}}</tbody></table></div></section>
        <section class="panel"><h2>Transfer attempts</h2><p>Each submission after the opening incident is recorded, including retries.</p>
        {{(s.Attempts.Length == 0 ? "<p class='small'>No new submissions in this case.</p>" : $"<div class='scroll'><table><thead><tr><th>Instruction</th><th>UTC</th><th>Transfer</th><th>Units</th><th>Receipt</th><th>Reference</th></tr></thead><tbody>{string.Concat(attempts)}</tbody></table></div>")}}
        </section></div>
        """;
    }
    static string History(DeskState s)
    {
        string Details(Evaluation item)
        {
            var d = item.Decision;
            var breaks = string.Concat(d.Rows.Where(x => x.Status != "MATCH").Select(x => $"<li>{H(x.Account)} · {H(x.Status)} · {x.Official} official / {x.Mirror} mirror</li>"));
            return $$"""
            <details><summary>{{Pill(d)}} <b>{{H(d.Account)}} · {{d.Requested}} units</b> <span>{{d.At:HH:mm:ss}} UTC</span></summary>
            <p>Official {{d.Cut}} · Mirror {{d.Applied}} ({{item.Source}}) · Source head {{H(d.Head)}} · Shortfall {{H(d.Shortfall)}}</p>
            <p>{{H(string.Join(" · ", d.Flags))}}</p><ul>{{breaks}}</ul>
            <p class="number">Evaluation {{d.Id}}<br>Official snapshot {{d.OfficialSnapshot}}<br>Mirror snapshot {{d.MirrorSnapshot}}</p>
            {{(item.ResolvedBy == null ? "" : $"<p>Allocation corrected by evaluation {item.ResolvedBy}</p>")}}
            {{(d.Conflict == null ? "" : $"<p>Quarantine record · {H(d.Conflict)}</p>")}}
            </details>
            """;
        }
        return $"<section class='panel'><h2>Decision history</h2><p>Newest first. Expand a decision to inspect its original cutoff and references.</p>{string.Concat(s.History.Reverse().Select(Details))}</section>";
    }

    public static string Render(DeskState s, string token, string tab, string? notice)
    {
        var d = s.Current;
        string url = "/case/" + s.Session;
        string fields = $"<input type='hidden' name='token' value='{token}'><input type='hidden' name='expected' value='{d.Id}'>";
        string Link(string id, string name) => $"<a href='{url}?tab={id}' {(tab == id ? "aria-current='page'" : "")}>{name}</a>";
        string cases = string.Concat(Desk.Sessions().Select(id => $"<a href='/case/{id}'>{id[9..]}{(id == s.Session ? " · current" : "")}</a>"));
        return $$"""
        <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>Register · {{H(d.Outcome)}} · FUND</title><link rel="stylesheet" href="/register.css"></head>
        <body><header><div class="wrap bar">
        <a class="brand" href="{{url}}"><i aria-hidden="true"></i>Register</a>
        <nav aria-label="Register">{{Link("holdings", "Holdings")}}{{Link("journal", "Journal")}}{{Link("decisions", $"Decisions ({s.History.Length})")}}</nav>
        <div class="actions"><details><summary>Cases</summary><div>{{cases}}</div></details><form method="post">{{fields}}<button name="action" value="new">+ New case</button></form></div></div></header>
        <main class="wrap">
        <div class="heading"><div><small>FUND &nbsp; / &nbsp; S1 · E1 &nbsp; / &nbsp; SYNTHETIC LAB</small>
        <h1>{{(tab == "journal" ? "Transfer journal" : tab == "decisions" ? "Eligibility decisions" : "Ownership reconciliation")}}</h1></div>
        <a class="download" href="{{url}}/evidence" download>↓ &nbsp; Export evidence</a></div>
        <div class="status"><span>Source head <b>{{(d.Head?.ToString() ?? "Unknown")}}</b></span><span>Official <b>{{d.Cut}}</b></span><span>Mirror <b>{{d.Applied}}</b> · {{(s.Imported ? "Imported" : "Derived")}}</span></div>
        {{Flash(s, notice)}}
        {{(tab == "journal" ? Journal(s) : tab == "decisions" ? History(s) : Holdings(s, fields))}}
        </main><footer class="wrap">Local simulation · No real assets <span>{{s.Session}}</span></footer></body></html>
        """;
    }
}
