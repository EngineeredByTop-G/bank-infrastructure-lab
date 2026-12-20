using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;

// Exercise the published entry point over HTTP. No browser or external endpoint.
static class DeskTests
{
    public static async Task Go(Run run)
    {
        string app = Path.GetFullPath("register/bin/Release/net10.0/Register.dll");
        Process Launch(params string[] args)
        {
            var psi = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = Path.GetFullPath(run.Dir),
                RedirectStandardOutput = true,
                UseShellExecute = false
            };
            psi.ArgumentList.Add(app);
            foreach (string arg in args)
                psi.ArgumentList.Add(arg);
            return Process.Start(psi)!;
        }
        using var server = Launch("serve", "--port", "0");
        string id;
        string last;
        try
        {
            string address = await server.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(45)) ?? throw new InvalidDataException("No listener");
            var uri = new Uri(address);
            Require(uri.Host == "127.0.0.1" && uri.Scheme == "http", "loopback");
            id = uri.Segments.Last();
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
            async Task<JsonElement> State()
            {
                using var doc = JsonDocument.Parse(await http.GetStringAsync(address + "/state"));
                return doc.RootElement.Clone();
            }
            static string Field(string html, string key)
            {
                var match = Regex.Match(html, $"name='{key}' value='([a-zA-Z0-9]+)'");
                Require(match.Success, "missing " + key);
                return match.Groups[1].Value;
            }
            async Task<string> Submit(string page, string action, string units = "51", string from = "B", string to = "A", string request = "TX19", string unknown = "")
            {
                using var content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["token"] = Field(page, "token"),
                    ["expected"] = Field(page, "expected"),
                    ["action"] = action,
                    ["account"] = "A",
                    ["units"] = units,
                    ["id"] = request,
                    ["from"] = from,
                    ["to"] = to,
                    ["unknown"] = unknown
                });
                using var response = await http.PostAsync(address, content);
                Require(response.StatusCode == HttpStatusCode.SeeOther, $"form {action} {response.StatusCode}");
                return response.Headers.Location!.ToString();
            }
            var page = await http.GetStringAsync(address);
            var initial = await State();
            string first = Field(page, "expected");
            run.Pass("R11 imported snapshot preserved and server bound to loopback",
                page.Contains("HOLD_RECONCILIATION") && initial.GetProperty("journal").GetArrayLength() == 3 &&
                initial.GetProperty("current").GetProperty("comparison").GetProperty("exceptions").GetInt32() == 3);
            using var refused = await http.PostAsync(address, new FormUrlEncodedContent(new Dictionary<string, string> { ["action"] = "repair" }));
            Require(refused.StatusCode == HttpStatusCode.Forbidden, "form protection");
            await Submit(page, "repair");
            string stale = await Submit(page, "post", "3");
            var repaired = await State();
            run.Pass("R12 stale form rejected, original evaluation retained and linked",
                stale.EndsWith("STALE_FORM") && repaired.GetProperty("history").GetArrayLength() == 2 &&
                repaired.GetProperty("current").GetProperty("outcome").GetString() == "HOLD_INSUFFICIENT" &&
                repaired.GetProperty("history")[0].GetProperty("resolved_by").GetString() == repaired.GetProperty("current").GetProperty("id").GetString() &&
                repaired.GetProperty("history")[0].GetProperty("decision").GetProperty("id").GetString() == first);
            async Task<string> Act(string action, string value = "51", string request = "TX19", string unknown = "") =>
                await Submit(await http.GetStringAsync(address), action, value, request: request, unknown: unknown);
            await Act("post", "3");
            var pending = await State();
            await Act("post", "3");
            await Act("repair");
            var ready = await State();
            var steps = ready.GetProperty("history").EnumerateArray().Select(e => e.GetProperty("decision").GetProperty("outcome").GetString()).ToArray();
            run.Pass("R13 official post, identical retry, replay and independent eligibility",
                steps.SequenceEqual(new[] { "HOLD_RECONCILIATION", "HOLD_INSUFFICIENT", "PENDING_SYNC", "PENDING_SYNC", "ELIGIBLE" }) &&
                pending.GetProperty("current").GetProperty("applied").GetInt32() == 18 &&
                ready.GetProperty("journal").GetArrayLength() == 4 && ready.GetProperty("attempts").GetArrayLength() == 2 &&
                ready.GetProperty("mirror").EnumerateArray().Select(b => b.GetProperty("units").GetInt64()).SequenceEqual(new long[] { 51, 29, 20 }));
            await Act("evaluate", unknown: "on");
            Require((await State()).GetProperty("current").GetProperty("outcome").GetString() == "PENDING_SYNC", "unknown head");
            await Act("evaluate", "52");
            Require((await State()).GetProperty("current").GetProperty("shortfall").GetInt64() == 1, "custom eligibility");
            string bad = await Act("post", "1.5", "TX20");
            await Act("post", "500", "TX20");
            await Act("post", "4");
            var end = await State();
            last = end.GetProperty("current").GetProperty("id").GetString()!;
            run.Pass("R14 missing head, invalid quantity, rejected debit and changed retry",
                bad.EndsWith("BAD_INTEGER") && end.GetProperty("journal").GetArrayLength() == 4 &&
                end.GetProperty("attempts")[2].GetProperty("receipt").GetProperty("reason").GetString() == "INSUFFICIENT" &&
                end.GetProperty("current").GetProperty("outcome").GetString() == "HOLD_CONFLICT");
            Require((await http.GetStringAsync(address + "?tab=journal")).Contains("ID_REUSE") &&
                (await http.GetStringAsync(address + "?tab=decisions")).Contains(first), "journal and history");
            var zip = await http.GetByteArrayAsync(address + "/evidence");
            using var archive = new ZipArchive(new MemoryStream(zip));
            string Read(string name)
            {
                using var input = new StreamReader(archive.GetEntry(name)!.Open());
                return input.ReadToEnd();
            }
            using var manifest = JsonDocument.Parse(Read("manifest.json"));
            var files = manifest.RootElement.GetProperty("files").EnumerateObject().ToArray();
            run.Pass("R15 downloadable evidence matches checksums, SQL and golden journal",
                files.Length == 8 && files.All(f => f.Value.GetString() == Entry.Hash(Read(f.Name))) &&
                Read("reconciliation.csv") == File.ReadAllText("fixtures/v1/expected-18.csv") &&
                Read("committed.csv") == File.ReadAllText("fixtures/v1/committed.csv"));
            run.Write("desk-history.json", Read("decisions.json"));
            run.Write("desk-attempts.json", Read("attempts.json"));
            run.Write("desk-reconciliation.csv", Read("reconciliation.csv"));
            var next = new Uri(uri, await Act("new"));
            run.Pass("R16 new case has independent state", next.AbsoluteUri != address &&
                (await http.GetStringAsync(next)).Contains("HOLD_RECONCILIATION") &&
                (await State()).GetProperty("current").GetProperty("id").GetString() == last);
        }
        finally
        {
            if (!server.HasExited)
                server.Kill(true);
            await server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
        using var reader = Launch("show", id);
        string state = await reader.StandardOutput.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(30));
        await reader.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        using var restored = JsonDocument.Parse(state);
        run.Pass("R17 separate CLI process reopens original case after server exit",
            reader.ExitCode == 0 && restored.RootElement.GetProperty("current").GetProperty("id").GetString() == last &&
            restored.RootElement.GetProperty("journal").GetArrayLength() == 4);
    }
}
