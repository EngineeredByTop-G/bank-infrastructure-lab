using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;

static class ChangeTests
{
    public static async Task Go(Run run)
    {
        var yes = new ChangePolicy(true, true, true, [true, true, true], 0, true);
        ChangePolicy[] blocked = [yes with { Forward = false }, yes with { Return = false },
            yes with { ConfigMatches = false }, yes with { Recent = [true, true] },
            yes with { Recent = [true, false, true] }, yes with { Pending = 1 }, yes with { Rollback = false }];
        run.Json("blockers.json", blocked.Select(gate => new { gate, reasons = gate.Blockers() }));
        run.Pass("N09 each failed precondition stops the change",
            yes.Decision == "APPROVE" && blocked.All(b => b.Decision == "DEFER" && b.Blockers().Count() == 1));
        run.Pass("N10 rollback thresholds and inconsistent receipt",
            !ChangePolicy.MustRollback(2, 5000) && ChangePolicy.MustRollback(3, 3000)
            && ChangePolicy.MustRollback(1, 5000.01) && ChangePolicy.MustRollback(0, 0, true));
        var root = Directory.CreateDirectory("runs/change-check-" + run.Id).FullName;
        Process Launch(params string[] args)
        {
            var psi = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, UseShellExecute = false };
            psi.ArgumentList.Add(Path.GetFullPath("change-lab/bin/Release/net10.0/ChangeLab.dll"));
            foreach (var arg in args)
                psi.ArgumentList.Add(arg);
            return Process.Start(psi)!;
        }
        using var server = Launch("serve", "--port", "0");
        string id;
        try
        {
            string address = await server.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(90))
                ?? throw new InvalidDataException("Missing listener");
            var uri = new Uri(address);
            id = uri.Segments.Last();
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
            {
                BaseAddress = uri,
                Timeout = TimeSpan.FromSeconds(60)
            };
            var page = await http.GetStringAsync(uri);
            var token = Regex.Match(page, "name=\"token\" value=\"([0-9A-F]+)\"").Groups[1].Value;
            async Task<HttpResponseMessage> Submit(string experiment, string key) =>
                await http.PostAsync("/run", new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["token"] = key,
                    ["experiment"] = experiment
                }));
            using var bad = await Submit("all", "invalid");
            using var invalid = await Submit("lab-up", token);
            using var foreign = new HttpRequestMessage(HttpMethod.Get, "/") { Headers = { Host = "example.invalid" } };
            using var rejected = await http.SendAsync(foreign);
            run.Pass("N11 HTTP limited to local simulations with valid host and token",
                uri.Host == "127.0.0.1" && page.Contains("8 scenarios verified") && token.Length == 48 &&
                bad.StatusCode == HttpStatusCode.Forbidden && invalid.StatusCode == HttpStatusCode.BadRequest &&
                rejected.StatusCode == HttpStatusCode.BadRequest);
            string[] outcomes = ["APPROVE", "VERIFIED", "DEFER", "ISOLATED", "ROLLBACK", "COMMITTED", "VERIFIED", "RESTORED"];
            for (int i = 1; i <= 8; i++)
            {
                string tab = await http.GetStringAsync(address + "?stage=N0" + i);
                Require(tab.Contains("N0" + i + " event timeline") && tab.Contains(">" + outcomes[i - 1] + "<"), "stage " + i);
            }
            var zip = await http.GetByteArrayAsync(address + "/evidence");
            var report = await http.GetStringAsync(address + "/report");
            Require(report.Contains("id=\"N08\"") && report.Contains("id='timeline.csv'") &&
                !report.Contains("<script") && !report.Contains("href=\"/") && !report.Contains(token), "offline report");
            using var archive = new ZipArchive(new MemoryStream(zip));
            string Text(string name)
            {
                using var reader = new StreamReader(archive.GetEntry(name)!.Open());
                return reader.ReadToEnd();
            }
            JsonElement Json(string file) => JsonSerializer.Deserialize<JsonElement>(Text(file));
            var hashes = Json("manifest.json").GetProperty("files").EnumerateObject().ToArray();
            run.Pass("N12 eight scenario views and complete checksummed evidence download",
                hashes.Length > 20 && hashes.Length + 1 == archive.Entries.Count &&
                hashes.All(h => Entry.Hash(Text(h.Name)) == h.Value.GetString()) &&
                archive.Entries.All(e => !e.Name.Contains(".db") && !e.Name.Contains("state")));
            var timeline = Text("timeline.csv").Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(x => x.Split(',')).ToArray();
            int approval = Array.FindIndex(timeline, x => x[8] == "preflight" && x[9] == "APPROVE");
            int withdrawal = Array.FindIndex(timeline, x => x[1] == "N02" && x[9] == "link_down");
            var samples = Json("http-control.json").GetProperty("samples").EnumerateArray().ToArray();
            var ages = samples.Select(s => s.GetProperty("oldest_pending_ms").GetDouble()).ToArray();
            var snapshot = Json("settlement.json");
            run.Pass("N13 prediction precedes withdrawal, timed stall and one TX19 event",
                approval > 0 && withdrawal > approval && timeline[approval][10] == Entry.Hash(Text("prediction.json")) &&
                timeline.All(x => x.Length == 13 && double.Parse(x[7], System.Globalization.CultureInfo.InvariantCulture) >= double.Parse(x[6], System.Globalization.CultureInfo.InvariantCulture)) &&
                ages.Length == 3 && ages[0] < ages[1] && ages[1] < ages[2] &&
                snapshot.GetProperty("journal").GetArrayLength() == 4 &&
                snapshot.GetProperty("positions").EnumerateArray().Select(x => x.GetProperty("units").GetInt32()).SequenceEqual(new[] { 51, 29, 20 }));
            foreach (var file in new[] { "settlement.json", "metrics.json", "http-control.json", "timeline.csv", "prediction.json" })
                run.Write(file, Text(file));
            var seen = new HashSet<string> { id };
            foreach (var mode in new[] { "preflight", "switch", "defer", "outage", "stall", "retry", "all" })
            {
                using var submitted = await Submit(mode, token);
                Require(submitted.StatusCode == HttpStatusCode.SeeOther, "experiment " + mode);
                string path = submitted.Headers.Location!.ToString();
                string child = path.Split('/').Last();
                var m = JsonSerializer.Deserialize<JsonElement>(await http.GetStringAsync(path + "/files/manifest.json"));
                Require(seen.Add(child) && m.GetProperty("outcome").GetString() == "PASS" &&
                    m.GetProperty("command").GetString() == "ChangeLab run " + mode && (await http.GetStringAsync(path)).Contains("event timeline"), mode);
                if (mode == "defer")
                {
                    var trace = await http.GetStringAsync(path + "/files/timeline.csv");
                    Require(!trace.Contains("primary,link_down") && trace.Contains("preflight,DEFER"), "defer stopped");
                }
                if (mode == "preflight")
                    Require(!(await http.GetStringAsync(path + "/files/timeline.csv")).Contains(",N02,"), "preflight only");
                if (mode == "stall")
                {
                    string trace = await http.GetStringAsync(path + "/files/timeline.csv");
                    Require(trace.Contains("uncertain,lookup_before_retry,HT16") && trace.Contains("verified,HT16,") &&
                        trace.Split("verified,HT16,").Length == 2, "commit despite lost recovery acknowledgement");
                    run.Write("lost-recovery.csv", trace);
                }
            }
            string history = await http.GetStringAsync("/history");
            run.Pass("N14 seven experiments have independent runs and history", seen.Count == 8 && seen.All(history.Contains)
                && await http.GetStringAsync(address + "/files/settlement.json") == Text("settlement.json"));
            string db = Path.Combine(root, "runs", "change-lab", id);
            string altered = id[..^8] + (id.EndsWith("00000000") ? "11111111" : "00000000");
            string copy = Directory.CreateDirectory(Path.Combine(root, "runs", "change-lab", altered)).FullName;
            foreach (var item in archive.Entries)
                File.WriteAllText(Path.Combine(copy, item.Name), item.Name == "manifest.json" ? Text(item.Name).Replace(id, altered) : Text(item.Name));
            File.AppendAllText(Path.Combine(copy, "metrics.json"), " ");
            using var corrupt = await http.GetAsync("/runs/" + altered + "/evidence");
            using var hidden = await http.GetAsync(address + "/files/service.db");
            run.Pass("N15 altered copy refused and raw database excluded", corrupt.StatusCode == HttpStatusCode.BadRequest &&
                hidden.StatusCode == HttpStatusCode.NotFound && File.Exists(Path.Combine(db, "service.db")));
        }
        finally
        {
            if (!server.HasExited)
                server.Kill(true);
            await server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
        using var reader = Launch("show", id);
        var state = await reader.StandardOutput.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(45));
        await reader.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        var manifest = JsonSerializer.Deserialize<JsonElement>(state);
        run.Pass("N16 separate CLI reopens verified simulation after server exit",
            reader.ExitCode == 0 && manifest.GetProperty("run_id").GetString() == id && manifest.GetProperty("outcome").GetString() == "PASS");
    }
}
