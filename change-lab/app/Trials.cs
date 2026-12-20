using System.IO.Compression;
using System.Text.RegularExpressions;

record Trial(string Id, string Command, DateTime Started, string Profile, string Outcome, string[] Checks,
    JsonElement Metrics, Dictionary<string, string> Files)
{
    public bool Routed => Profile == "ROUTED_FIXTURE";
    public string Mode => Routed ? "reference" : Command.Split(' ').Last();
    public string Campaign => Trials.Options[Mode];
    public string Text(string name) => Files[name];
    public JsonElement Read(string name) => JsonSerializer.Deserialize<JsonElement>(Text(name));
    public byte[] Bundle()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            foreach (var pair in Files)
            {
                using var writer = new StreamWriter(zip.CreateEntry(pair.Key).Open());
                writer.Write(pair.Value);
            }
        return stream.ToArray();
    }
}

static class Trials
{
    public static readonly Dictionary<string, string> Options = new()
    {
        ["all"] = "Full rehearsal",
        ["preflight"] = "Check standby readiness",
        ["switch"] = "Withdraw the primary",
        ["defer"] = "Disable the standby",
        ["outage"] = "Stop listener and isolate routes",
        ["stall"] = "Split the voters and recover",
        ["retry"] = "Drop the TX19 reply",
        ["reference"] = "Recorded FRRouting rehearsal"
    };
    public static string Root { get; set; } = "";
    static string Reference => Path.Combine(AppContext.BaseDirectory, "reference");
    public static bool HasReference => File.Exists(Path.Combine(Reference, "manifest.json"));
    static bool IsId(string id) => Regex.IsMatch(id, @"\A[0-9]{8}T[0-9]{9}-[a-f0-9]{8}\z");
    public static IEnumerable<string> Ids() =>
        Directory.Exists(Root) ? Directory.EnumerateDirectories(Root)
            .Where(d => File.Exists(d + "/manifest.json"))
            .Select(d => Path.GetFileName(d)).Where(IsId).OrderDescending(StringComparer.Ordinal) : [];
    public static Trial Open(string id)
    {
        bool reference = id == "reference" && HasReference;
        Require(reference || IsId(id), "BAD_RUN");
        string dir = reference ? Reference : Path.Combine(Root, id);
        Require(Directory.Exists(dir) && new DirectoryInfo(dir).LinkTarget == null, "RUN_MISSING");
        string Read(string name)
        {
            Require(Regex.IsMatch(name, @"\A[a-zA-Z0-9_-]+\.(csv|txt|md|json)\z"), "BAD_FILENAME");
            var file = new FileInfo(Path.Combine(dir, name));
            Require(file.Exists && file.LinkTarget == null && file.Length <= 2_000_000, "BAD_FILE");
            return File.ReadAllText(file.FullName);
        }
        var files = new Dictionary<string, string> { ["manifest.json"] = Read("manifest.json") };
        var m = JsonSerializer.Deserialize<JsonElement>(files["manifest.json"]);
        string Value(string key) => m.GetProperty(key).GetString()!;
        Require(IsId(Value("run_id")) && (reference ? Value("profile") == "ROUTED_FIXTURE" && Value("command") == "make lab-test"
            : Value("run_id") == id && Value("profile") == "SIMULATED") && Value("source") == Value("end_source"), "WRONG_RUN");
        foreach (var item in m.GetProperty("files").EnumerateObject())
        {
            string text = Read(item.Name);
            Require(Entry.Hash(text) == item.Value.GetString(), "CHECKSUM_MISMATCH");
            files.Add(item.Name, text);
        }
        return new Trial(id, Value("command"), m.GetProperty("start_utc").GetDateTime(), Value("profile"), Value("outcome"),
            m.GetProperty("assertions").Deserialize<string[]>()!, files.TryGetValue("metrics.json", out var data)
                ? JsonSerializer.Deserialize<JsonElement>(data) : JsonSerializer.Deserialize<JsonElement>("{}"), files);
    }

    public static Trial Execute(string action)
    {
        Require(Options.ContainsKey(action) && action != "reference", "INVALID_EXPERIMENT");
        var run = new Run(action, "SIMULATED", Root);
        try
        {
            using var lab = new Lab(run);
            switch (action)
            {
                case "all":
                    lab.Preflight();
                    lab.LostReply();
                    lab.Failures();
                    break;
                case "preflight":
                    lab.Preflight(false);
                    break;
                case "switch":
                    lab.Preflight();
                    lab.Recovery();
                    break;
                case "defer":
                    lab.StartServer();
                    lab.Degraded();
                    break;
                case "outage":
                    lab.StartServer();
                    lab.Outage();
                    lab.Recovery();
                    break;
                case "stall":
                    lab.StartServer();
                    lab.Stall(dropRecoveryReply: true);
                    lab.Recovery();
                    break;
                case "retry":
                    lab.StartServer();
                    lab.LostReply();
                    break;
            }
            using var books = new Books(lab.Db);
            var end = lab.Status();
            run.Pass("No unresolved work or broken journal references",
                end is { Pending: 0 } && books.One("PRAGMA integrity_check") as string == "ok" && books.One("PRAGMA foreign_key_check") == null);
            run.Json("settlement.json", new
            {
                end,
                journal = books.Journal(),
                positions = books.Positions()
            });
        }
        catch (Exception ex)
        {
            var reason = ex is InvalidDataException && !ex.Message.Contains('\\') && !ex.Message.Contains('/') ? ex.Message : ex.GetType().Name;
            run.End("FAIL", reason);
            return Open(run.Id);
        }
        run.End("PASS");
        return Open(run.Id);
    }
}
