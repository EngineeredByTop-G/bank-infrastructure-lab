using System.IO.Compression;
using System.Text;
static class Bench
{
    public static void Recompute(Run r, string source)
    {
        var manifest = Evidence.Validate(source);
        Require(manifest.GetProperty("command").GetString() == "make bench", "expected benchmark");
        foreach (var name in new[] { "trace.csv", "trials.csv", "replay-requests.csv" })
        {
            if (File.Exists(source + "/" + name))
                File.Copy(source + "/" + name, r.PathOf(name));
            else
            {
                using var input = new GZipStream(File.OpenRead(source + "/" + name + ".gz"), CompressionMode.Decompress);
                using var output = File.Create(r.PathOf(name));
                input.CopyTo(output);
            }
        }
        Call(".build/feed", "summarize", r.Dir);
        r.Write("source-run.txt", manifest.GetProperty("run_id").GetString() + "\n");
        r.Pass("raw recomputation byte-identical", Sha(r.PathOf("results.csv")) == Sha(source + "/results.csv"));
        Charts(r);
    }
    public static void Charts(Run r)
    {
        var rows = File.ReadLines(r.PathOf("results.csv")).Skip(1).Select(x => x.Split(',')).ToArray();
        static int N(string[] a, int col) => int.Parse(a[col]);
        Require(rows.Length == 108 && rows.All(a => N(a, 6) == N(a, 7) + N(a, 8) && N(a, 11) + N(a, 13) == N(a, 6) * (a[2] == "single" ? 1 : 2)), "event and copy reconciliation");
        var trials = rows.Where(x => x[3] == "burst" && x[4] == "6000" && x[2] != "single").ToArray();
        string Open(string title, int height) => $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 900 {height}' role='img' aria-label='{title}'><rect width='100%' height='100%' fill='#faf8f1'/><g fill='#103036' font-family='monospace' font-size='15'><text x='25' y='34' font-size='20'>{title}</text><text x='25' y='60'>UDP loopback · {r.Id}</text>";
        const string close = "</g></svg>";
        var plot = new StringBuilder(Open("Useful p99 (ms) · correlated burst · 6000 slots", 555));
        plot.Append("<text x='25' y='92'>Trial   events/s    mode                  Delay                     Released</text>");
        int y = 122;
        double max = trials.Where(a => a[20] != "NA").Select(a => double.Parse(a[20])).DefaultIfEmpty(1).Max();
        foreach (var a in trials)
        {
            var ms = a[20] == "NA" ? 0 : double.Parse(a[20]) / 1e6;
            var color = a[2] == "replay" ? "#08796e" : "#ba5525";
            plot.Append($"<a href='results.csv'><text x='25' y='{y}'>#{a[0]}</text><text x='105' y='{y}'>{a[1]}</text><text x='204' y='{y}'>{a[2]}</text><rect x='285' y='{y - 13}' width='{ms * 300000000 / max:F2}' height='13' fill='{color}'/><text x='601' y='{y}'>{(a[20] == "NA" ? "NA" : ms.ToString("F3"))}</text><text x='712' y='{y}'>{a[7]}/{a[6]}</text></a>");
            y += 34;
        }
        plot.Append("<text x='25' y='537'>Percentiles exclude unresolved events. Each row links to the trial table.</text>");
        r.Write("delay.svg", plot.Append(close).ToString());
        var pick = trials.Last(a => a[2] == "replay" && N(a, 15) > 0);
        var records = File.ReadLines(r.PathOf("trace.csv")).Where(x => x.StartsWith(pick[0] + ",")).Take(300).Select(x => x.Split(',').Select(long.Parse).ToArray()).ToList();
        var gap = records.First(x => x[8] >= 0 && x[9] >= 0 && x[10] >= 0);
        var burst = new StringBuilder(Open($"First recovered gap · trial {pick[0]} · sequence {gap[1]}", 290));
        double origin = gap[2], end = gap[10];
        y = 105;
        foreach (var (label, col) in new[] { ("Scheduled", 2), ("Detected", 8), ("Replay", 9), ("Released", 10) })
        {
            double x = 160 + 535 * (gap[col] - origin) / (end - origin);
            burst.Append($"<a href='replay-requests.csv'><text x='25' y='{y}'>{label}</text><path d='M160 {y - 5} H695' stroke='#bec7c2'/><circle cx='{x:F2}' cy='{y - 5}' r='7' fill='#08796e'/><text x='734' y='{y}'>{(gap[col] - origin) / 1e6:F4} ms</text></a>");
            y += 40;
        }
        r.Write("burst.svg", burst.Append("<text x='25' y='267'>From scheduled publication · one steady clock · click to inspect requests</text>").Append(close).ToString());
        var text = new StringBuilder("# Useful in-order delivery · UDP loopback\n\n" + r.Id + " · Release, GCC, -O3 -DNDEBUG. One sender thread and a single ordering thread on the same shared host. No affinity. Other activity can affect every repeat. Rates represent scheduled unique events per second.\n\n[Raw trial statistics](results.csv) · [Replay intervals](replay-requests.csv) · [Useful delay](delay.svg) · [First gap](burst.svg)\n\n|Rate|Slots|Fault|Mode|Released / offered across three trials|Range of trial p99 (ms)|\n|---:|---:|---|---|---:|---:|\n");
        foreach (var g in rows.GroupBy(a => (a[1], a[4], a[3], a[2])))
        {
            var ms = g.Where(a => a[20] != "NA").Select(a => long.Parse(a[20]) / 1e6).ToArray();
            Require(g.Count() == 3, "repeat count");
            text.AppendLine($"|{g.Key.Item1}|{g.Key.Item2}|{g.Key.Item3}|{g.Key.Item4}|{g.Sum(a => N(a, 7))} / {g.Sum(a => N(a, 6))}|{(ms.Length == 0 ? "NA" : $"{ms.Min():F3}–{ms.Max():F3}")}|");
        }
        text.AppendLine("\nOnly released records enter the nearest-rank percentiles. Count stalled and missing events before comparing delay. Original trace.csv has -1 for missing timestamps. See feed-recovery/README.md for the loss schedule, warm-up and drain.");
        r.Write("benchmark.md", text.ToString());
        r.Json("gaps.json", rows.Where(a => a[8] != "0").Select(a => new { trial = a[0], unresolved = N(a, 8), buffered = N(a, 10), never_seen = N(a, 9), reason = a[30] }));
        r.Pass("108 trials · 36 groups of three");
    }
}
