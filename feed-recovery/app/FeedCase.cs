using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

record RunCard(string Id, string Mode, string Transport, DateTime Started, string? Parent, string State,
    int Cursor, bool Matches, string Engine, Dictionary<string, string> Inputs, Dictionary<string, string> Files);

record FeedCase(RunCard Card, Dictionary<string, byte[]> Files)
{
    public static string Root { get; set; } = "";
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    public static readonly Dictionary<string, string> Modes = new()
    {
        ["pause"] = "Missing final event",
        ["resume"] = "Replay and late duplicate",
        ["healthy"] = "Both feeds healthy",
        ["reorder"] = "Out-of-order arrival",
        ["single"] = "Feed B fills a gap",
        ["middle"] = "Burst loss at 17–18",
        ["unavailable"] = "Replay unavailable",
        ["no-head"] = "Missing ending manifest",
        ["conflict"] = "Conflicting copy",
        ["overflow"] = "One-slot buffer",
        ["epoch"] = "Foreign epoch",
        ["swap"] = "Wrong recipient",
        ["race"] = "Replay races feed A",
        ["restart"] = "Interrupt and restart"
    };

    const string Fixture = "fixtures/v1/";
    static readonly string[] Inputs = ["opening.csv", "committed.csv", "expected-positions.csv", "head.txt"];
    static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    static string Sha(string path) => Hash(File.ReadAllBytes(path));
    public string Text(string file) => System.Text.Encoding.UTF8.GetString(Files[file]);
    public JsonElement Data => JsonSerializer.Deserialize<JsonElement>(Files["gaps.json"]);
    public string[][] Rows(string file) => Text(file).Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(l => l.Split(',')).ToArray();
    public static void Check(bool ok, string reason)
    {
        if (!ok)
            throw new InvalidDataException(reason);
    }
    static bool IsId(string id) => Regex.IsMatch(id, @"\A[0-9]{8}T[0-9]{9}-[a-f0-9]{8}\z");
    public static IEnumerable<string> Ids() => Directory.Exists(Root) ? Directory.EnumerateDirectories(Root)
        .Where(d => File.Exists(Path.Combine(d, "manifest.json"))).Select(d => Path.GetFileName(d)).Where(IsId).OrderDescending(StringComparer.Ordinal) : [];

    public static FeedCase Load(string id)
    {
        Check(IsId(id), "INVALID_RUN");
        string dir = Path.Combine(Root, id);
        Check(Directory.Exists(dir) && new DirectoryInfo(dir).LinkTarget == null, "MISSING_RUN");
        byte[] Read(string name)
        {
            Check(Regex.IsMatch(name, @"\A[a-z0-9-]+\.(csv|json|log|txt)\z"), "INVALID_FILE");
            var f = new FileInfo(Path.Combine(dir, name));
            Check(f.Exists && f.LinkTarget == null && f.Length < 1024 * 1024, "BAD_EVIDENCE");
            return File.ReadAllBytes(f.FullName);
        }
        var files = new Dictionary<string, byte[]> { ["manifest.json"] = Read("manifest.json") };
        var card = JsonSerializer.Deserialize<RunCard>(files["manifest.json"], Json) ?? throw new InvalidDataException("BAD_MANIFEST");
        Check(card.Id == id && Modes.ContainsKey(card.Mode) && card.Transport is "file" or "udp" &&
            (card.Parent == null || IsId(card.Parent)), "WRONG_RUN");
        foreach (var (name, digest) in card.Files)
        {
            var data = Read(name);
            Check(Hash(data) == digest, "CHECKSUM_MISMATCH");
            files.Add(name, data);
        }
        return new FeedCase(card, files);
    }
    public byte[] Bundle()
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
            foreach (var (name, bytes) in Files)
            {
                using var output = zip.CreateEntry(name).Open();
                output.Write(bytes);
            }
        return buffer.ToArray();
    }

    static string Native(string path)
    {
        if (!OperatingSystem.IsWindows() || path == "-")
            return path;
        string full = Path.GetFullPath(path);
        Check(full.Length > 3 && full[1] == ':', "LOCAL_DRIVE_REQUIRED");
        return "/mnt/" + char.ToLowerInvariant(full[0]) + full[2..].Replace('\\', '/');
    }
    static async Task Worker(string mode, string folder, string journal, string head, string transport, int expected = 0)
    {
        bool windows = OperatingSystem.IsWindows();
        var start = new ProcessStartInfo(windows ? "wsl.exe" : Path.GetFullPath("feed"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (windows)
            foreach (var arg in new[] { "-d", "Ubuntu", "--cd", AppContext.BaseDirectory.TrimEnd('\\'), "--exec", "./feed" })
                start.ArgumentList.Add(arg);
        foreach (var arg in new[] { mode, Native(folder), Native(journal), Native(head) })
            start.ArgumentList.Add(arg);
        if (transport == "udp")
            start.ArgumentList.Add("udp");
        using var child = Process.Start(start) ?? throw new InvalidDataException("RECEIVER_START");
        var stdout = child.StandardOutput.ReadToEndAsync();
        var stderr = child.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try
        {
            await child.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            if (!child.HasExited)
                child.Kill(true);
            throw new InvalidDataException("RECEIVER_TIMEOUT");
        }
        await stdout;
        string error = await stderr;
        if (child.ExitCode != expected)
        {
            Console.Error.WriteLine(error);
            throw new InvalidDataException("RECEIVER_EXIT_" + child.ExitCode);
        }
    }

    public static async Task<FeedCase> Run(string mode, string transport, string? parent = null)
    {
        Check(Modes.ContainsKey(mode) && transport is "file" or "udp", "INVALID_EXPERIMENT");
        FeedCase? prior = parent == null ? null : Load(parent);
        if (prior != null)
        {
            Check(prior.Card.Mode == "pause" && prior.Card.State == "GAPPED" && mode is "resume" or "unavailable" or "conflict", "INVALID_CONTINUATION");
            transport = prior.Card.Transport;
            Check(prior.Card.Inputs.All(k => Inputs.Contains(k.Key) && Sha(Fixture + k.Key) == k.Value) &&
                prior.Card.Engine == Sha("feed"), "CHECKPOINT_CHANGED");
        }
        var started = DateTime.UtcNow;
        string id = started.ToString("yyyyMMddTHHmmssfff") + "-" + Guid.NewGuid().ToString("N")[..8];
        string folder = Path.Combine(Root, id);
        Directory.CreateDirectory(folder);
        string PathOf(string file) => Path.Combine(folder, file);
        void Save(string name, object data) => File.WriteAllText(PathOf(name), JsonSerializer.Serialize(data, Json) + "\n");
        var inputs = Inputs.ToDictionary(k => k, k => Sha(Fixture + k));
        string engine = Sha("feed");
        string journal = Fixture + "committed.csv";
        string head = mode == "no-head" ? "-" : Fixture + "head.txt";
        var golden = File.ReadAllLines(journal);
        if (prior != null)
        {
            var log = prior.Text("replay.log").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Check(log.SequenceEqual(golden.Skip(1).Select(x => "v1," + x)), "REPLAY_SOURCE_CHANGED");
            journal = PathOf("resumed.csv");
            File.WriteAllText(journal, golden[0] + "\n" + string.Concat(log.Select(x => x[3..] + "\n")));
            Save("continuation.json", new
            {
                parent,
                cursor = prior.Card.Cursor,
                replay_digest = prior.Card.Files["replay.log"],
                checkpoint = 15
            });
        }
        if (head != "-")
        {
            File.Copy(head, PathOf("head.txt"));
            head = PathOf("head.txt");
        }
        if (mode == "restart")
        {
            await Worker("interrupt", folder, journal, head, transport, 74);
            Check(!File.Exists(PathOf("ordered.csv")) && File.ReadLines(PathOf("trace.csv")).Last().Contains("interrupt_before_apply,18,GAPPED"), "INTERRUPT_POINT");
            foreach (var name in new[] { "trace.csv", "release.csv", "replay-requests.csv" })
                File.Move(PathOf(name), PathOf("interrupted-" + name));
            journal = PathOf("replay.log");
        }
        await Worker(mode, folder, journal, head, transport);
        var data = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(PathOf("gaps.json")));
        int cursor = data.GetProperty("cursor").GetInt32();
        string receiver = data.GetProperty("state").GetString()!;
        var ordered = File.ReadAllLines(PathOf("ordered.csv"));
        var actual = data.GetProperty("positions").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var reference = File.ReadLines(Fixture + "expected-positions.csv").Skip(1).Select(x => x.Split(',').Select(int.Parse).ToArray()).Single(v => v[0] == cursor);
        var wire = string.Concat(ordered.Skip(1).Select(x => "v1," + x + "\n"));
        Check(cursor is >= 15 and <= 19 && ordered.Length == cursor - 14 &&
            data.GetProperty("sequence_sha256").GetString() == Hash(System.Text.Encoding.UTF8.GetBytes(wire)), "BAD_SEQUENCE_DIGEST");
        bool sameJournal = ordered.SequenceEqual(golden.Take(cursor - 14));
        bool sameAccounts = actual.SequenceEqual(reference[1..4]);
        bool matches = sameJournal && sameAccounts;
        string state = matches ? receiver : "REFERENCE_MISMATCH";
        Save("comparison.json", new
        {
            receiver,
            state,
            cursor,
            actual,
            expected = reference[1..4],
            sameAccounts,
            sameJournal,
            conserved = actual.Sum() == reference[4],
            observedUtc = DateTime.UtcNow
        });
        Check(engine == Sha("feed") && inputs.All(k => k.Value == Sha(Fixture + k.Key)), "INPUT_CHANGED");
        var files = Directory.EnumerateFiles(folder).Order().ToDictionary(path => Path.GetFileName(path), Sha);
        var card = new RunCard(id, mode, transport, started, parent, state, cursor, matches, engine, inputs, files);
        Save("manifest.partial", card);
        File.Move(PathOf("manifest.partial"), PathOf("manifest.json"));
        return Load(id);
    }
}
