using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;

static class FeedTests
{
    public static async Task Go(Run r)
    {
        string dir = Directory.CreateDirectory("runs/feed-check-" + r.Id).FullName;
        string binary = Path.GetFullPath("feed-recovery/app/bin/Release/net10.0/FeedRecovery.dll");
        Process StartApp(params string[] args)
        {
            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = dir,
                UseShellExecute = false,
                RedirectStandardOutput = true
            };
            start.ArgumentList.Add(binary);
            foreach (var arg in args)
                start.ArgumentList.Add(arg);
            return Process.Start(start)!;
        }

        using var server = StartApp("serve", "--port", "0");
        string saved;
        try
        {
            string address = await server.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60)) ?? throw new InvalidDataException("listener");
            var uri = new Uri(address);
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
            {
                BaseAddress = uri,
                Timeout = TimeSpan.FromSeconds(55)
            };
            var page = await http.GetStringAsync(address);
            string token = Regex.Match(page, "name='token' value='([A-F0-9]+)'").Groups[1].Value;
            string parent = uri.Segments.Last();
            string PathFor(string id) => "/runs/" + id;
            async Task<string> Read(string id, string file) => await http.GetStringAsync(PathFor(id) + "/files/" + file);
            async Task<JsonElement> Json(string id, string file) => JsonSerializer.Deserialize<JsonElement>(await Read(id, file));
            async Task<HttpResponseMessage> Post(string mode, string leg, string key, string? prior = null)
            {
                var fields = new Dictionary<string, string> { ["mode"] = mode, ["transport"] = leg, ["token"] = key };
                if (prior != null)
                    fields.Add("parent", prior);
                using var content = new FormUrlEncodedContent(fields);
                return await http.PostAsync("/run", content);
            }
            async Task<string> Experiment(string mode, string leg, string? prior = null)
            {
                using var result = await Post(mode, leg, token, prior);
                Require(result.StatusCode == HttpStatusCode.SeeOther, mode + " HTTP " + result.StatusCode);
                return result.Headers.Location!.ToString().Split('/').Last();
            }

            var gap = await Json(parent, "gaps.json");
            r.Pass("F13 real loopback UI opens on a known final gap",
                uri.Host == "127.0.0.1" && token.Length == 48 && page.Contains("GAPPED") &&
                gap.GetProperty("cursor").GetInt32() == 18 && gap.GetProperty("head").GetInt32() == 19 &&
                gap.GetProperty("ranges").GetRawText() == "[[19,19]]" && gap.GetProperty("positions").GetRawText() == "[48,32,20]");
            using var blocked = await Post("resume", "udp", "wrong");
            using var invalid = await Post("../bench", "file", token);
            using var badStep = await http.GetAsync(address + "?step=10000");
            using var host = new HttpRequestMessage(HttpMethod.Get, "/") { Headers = { Host = "example.invalid" } };
            using var denied = await http.SendAsync(host);
            r.Pass("F14 form token, host, step and mode validation",
                blocked.StatusCode == HttpStatusCode.Forbidden && invalid.StatusCode == HttpStatusCode.BadRequest &&
                denied.StatusCode == HttpStatusCode.BadRequest && badStep.StatusCode == HttpStatusCode.BadRequest);
            saved = await Experiment("resume", "udp", parent);
            var copy = await Experiment("conflict", "file", parent);
            var lost = await Experiment("unavailable", "file", parent);
            var resumed = await Json(saved, "manifest.json");
            var conflict = await Json(copy, "gaps.json");
            r.Pass("F15 three continuations preserve the original log, transport and cursor",
                resumed.GetProperty("parent").GetString() == parent && resumed.GetProperty("transport").GetString() == "file" &&
                await Read(saved, "replay.log") == await Read(parent, "replay.log") &&
                (await Json(parent, "manifest.json")).GetProperty("cursor").GetInt32() == 18 &&
                conflict.GetProperty("state").GetString() == "CONFLICT" && conflict.GetProperty("original").GetString() != conflict.GetProperty("competing").GetString() &&
                (await Json(lost, "gaps.json")).GetProperty("requests").GetInt32() == 2 &&
                (await Json(saved, "gaps.json")).GetProperty("late").GetInt32() == 1);
            foreach (var (name, id) in new[] { ("paused", parent), ("resumed", saved), ("conflict", copy), ("unavailable", lost) })
                r.Write(name + ".json", await Read(id, "gaps.json"));
            r.Write("continuation.json", await Read(saved, "continuation.json"));
            const string current = "CURRENT_THROUGH(19)";
            var expected = new Dictionary<string, (string State, int Cursor)>
            {
                ["healthy"] = (current, 19),
                ["reorder"] = (current, 19),
                ["single"] = (current, 19),
                ["middle"] = (current, 19),
                ["pause"] = ("GAPPED", 18),
                ["resume"] = (current, 19),
                ["unavailable"] = ("INCOMPLETE", 18),
                ["no-head"] = ("INCOMPLETE", 19),
                ["conflict"] = ("CONFLICT", 19),
                ["overflow"] = ("INCOMPLETE", 15),
                ["epoch"] = ("INCOMPLETE", 15),
                ["swap"] = ("REFERENCE_MISMATCH", 19),
                ["race"] = (current, 19),
                ["restart"] = (current, 19)
            };
            var verified = new Dictionary<string, string>();
            var matrix = new List<object>();
            var ids = new HashSet<string> { parent, saved, copy, lost };
            foreach (string transport in new[] { "file", "udp" })
                foreach (var (mode, want) in expected)
                {
                    string id = await Experiment(mode, transport);
                    var m = await Json(id, "manifest.json");
                    var g = await Json(id, "gaps.json");
                    var ordered = await Read(id, "ordered.csv");
                    var delivered = await Read(id, "release.csv");
                    var replay = await Read(id, "replay-requests.csv");
                    var trace = await Read(id, "trace.csv");
                    var view = await http.GetStringAsync(PathFor(id));
                    var state = m.GetProperty("state").GetString();
                    int cursor = m.GetProperty("cursor").GetInt32();
                    Require(ids.Add(id) && m.GetProperty("engine").GetString() == Sha(".build/feed") &&
                        state == want.State && cursor == want.Cursor && view.Contains(want.State) &&
                        g.GetProperty("transport").GetString() == transport && g.GetProperty("socket_missing").GetInt32() == 0, mode + "/" + transport);
                    if (mode == "healthy")
                        Require(g.GetProperty("copies").GetInt32() == 8 && g.GetProperty("duplicates").GetInt32() == 4, "healthy");
                    if (mode == "middle")
                    {
                        Require(trace.Contains("feed_a,19,buffered,16") && replay.EndsWith("1,17,18,2\n") &&
                            delivered.Contains("19,EV19,feed_a,replay,19,51,29,20"), "coalesced gap");
                        r.Write(transport + "-burst.csv", trace);
                    }
                    if (mode == "swap")
                    {
                        var comparison = await Json(id, "comparison.json");
                        Require(!comparison.GetProperty("same_accounts").GetBoolean() && comparison.GetProperty("conserved").GetBoolean(), "recipient");
                        r.Write("recipient.json", await Read(id, "comparison.json"));
                    }
                    else
                        Require(ordered == string.Join('\n', File.ReadLines("fixtures/v1/committed.csv").Take(cursor - 14)) + "\n", "journal " + mode);
                    if (mode == "restart")
                        Require((await Read(id, "interrupted-trace.csv")).Contains("interrupt_before_apply,18,GAPPED") && replay.EndsWith("1,16,19,4\n"), "interruption");
                    if (mode == "race")
                        Require(trace.Contains("during_replay") && g.GetProperty("duplicates").GetInt32() == 1, "replay race");
                    var fingerprint = Entry.Hash(ordered + delivered + replay + g.GetProperty("positions").GetRawText());
                    if (transport == "file")
                        verified.Add(mode, fingerprint);
                    else
                        Require(verified[mode] == fingerprint, "transport parity " + mode);
                    matrix.Add(new
                    {
                        mode,
                        transport,
                        id,
                        state,
                        cursor,
                        fingerprint
                    });
                }
            r.Json("experiments.json", matrix);
            r.Pass("F16 fourteen schedules on file and two UDP legs with matching journals and releases", matrix.Count == 28);
            r.Pass("F17 wrong recipient blocked, interruption rebuilt, race and burst reconciled", ids.Count == 32);
            string priorView = await http.GetStringAsync(PathFor(saved) + "?step=9");
            string report = await http.GetStringAsync(PathFor(saved) + "/report");
            string history = await http.GetStringAsync("/history");
            r.Pass("F18 timeline navigation, independent history and self-contained HTML",
                priorView.Contains(">GAPPED<") && ids.All(history.Contains) && report.Contains("CURRENT_THROUGH(19)") &&
                report.Contains("<style>") && !report.Contains("<form") && !report.Contains(token) && !report.Contains("href='/"));
            var download = await http.GetByteArrayAsync(PathFor(saved) + "/evidence");
            using var archive = new ZipArchive(new MemoryStream(download));
            string Text(string file)
            {
                using var reader = new StreamReader(archive.GetEntry(file)!.Open());
                return reader.ReadToEnd();
            }
            var checksums = resumed.GetProperty("files").EnumerateObject().ToArray();
            string bad = parent[..^8] + (parent.EndsWith("00000000") ? "11111111" : "00000000");
            string folder = Directory.CreateDirectory(Path.Combine(dir, "runs", "feed-recovery", bad)).FullName;
            foreach (var item in archive.Entries)
                File.WriteAllText(Path.Combine(folder, item.Name), item.Name == "manifest.json" ? Text(item.Name).Replace(saved, bad) : Text(item.Name));
            File.AppendAllText(Path.Combine(folder, "ordered.csv"), " ");
            using var damaged = await http.GetAsync(PathFor(bad) + "/evidence");
            r.Pass("F19 ZIP checksums and rejection of a modified evidence copy", damaged.StatusCode == HttpStatusCode.BadRequest &&
                archive.Entries.Count == checksums.Length + 1 && checksums.All(p => Entry.Hash(Text(p.Name)) == p.Value.GetString()));
            r.Write("release.csv", Text("release.csv"));
            r.Write("trace.csv", Text("trace.csv"));
        }
        finally
        {
            if (!server.HasExited)
                server.Kill(true);
            await server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
        }
        using var reader = StartApp("show", saved);
        string json = await reader.StandardOutput.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(30));
        await reader.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        var card = JsonSerializer.Deserialize<JsonElement>(json);
        r.Pass("F20 CLI reopens the same verified run after server exit", reader.ExitCode == 0 &&
            card.GetProperty("id").GetString() == saved && card.GetProperty("state").GetString() == "CURRENT_THROUGH(19)");
    }
}
