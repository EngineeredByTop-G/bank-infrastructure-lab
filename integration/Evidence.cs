using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
static class Evidence
{
    public static JsonElement Read(string path) => JsonDocument.Parse(File.ReadAllText(path)).RootElement.Clone();
    static string Local(string root, string name)
    {
        var path = Path.GetFullPath(Path.Combine(root, name));
        Require(path.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathRooted(name), "outside bundle");
        return path;
    }
    public static JsonElement Validate(string dir)
    {
        var m = Read(dir + "/manifest.json");
        Require(m.GetProperty("outcome").GetString() == "PASS" && m.GetProperty("source").GetString()?.Length == 64, "not passing");
        foreach (var input in m.GetProperty("inputs").EnumerateObject())
            Require(Sha(Local(".", input.Name)) == input.Value.GetString(), "fixture " + input.Name);
        foreach (var item in m.GetProperty("files").EnumerateObject())
        {
            string f = Local(dir, item.Name);
            string hash;
            if (File.Exists(f))
                hash = Sha(f);
            else
            {
                using var stream = new GZipStream(File.OpenRead(f + ".gz"), CompressionMode.Decompress);
                hash = Convert.ToHexStringLower(SHA256.HashData(stream));
            }
            Require(hash == item.Value.GetString(), "checksum " + item.Name);
        }
        return m;
    }
    public static Dictionary<string, string> Discover(bool onlyExamples = false)
    {
        var found = new Dictionary<string, string>();
        foreach (string root in onlyExamples ? new[] { "evidence/examples" } : new[] { "evidence/examples", "runs" })
        {
            if (!Directory.Exists(root))
                continue;
            foreach (var dir in Directory.GetDirectories(root).Order(StringComparer.Ordinal))
            {
                if (!File.Exists(dir + "/manifest.json"))
                    continue;
                var m = Read(dir + "/manifest.json");
                if (m.GetProperty("outcome").GetString() != "PASS")
                    continue;
                var cmd = m.GetProperty("command").GetString()![5..];
                if (cmd is "report" or "verify" or "examples" or "check")
                    continue;
                found[cmd] = dir;
            }
        }
        return found;
    }
    public static void Export(Run r)
    {
        foreach (var (cmd, dir) in Discover())
        {
            if (!dir.StartsWith("runs/") || cmd is "lab-up" or "lab-down" or "lab-plan" or "recompute")
                continue;
            var m = Validate(dir);
            Require(m.GetProperty("source").GetString() == m.GetProperty("end_source").GetString(), "source changed during " + cmd);
            var dest = "evidence/examples/" + m.GetProperty("run_id").GetString();
            if (Directory.Exists(dest))
            {
                Validate(dest);
                continue;
            }
            Directory.CreateDirectory(dest);
            foreach (var f in m.GetProperty("files").EnumerateObject().Select(p => p.Name).Append("manifest.json"))
            {
                var path = Local(dest, f);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (f == "trace.csv" && cmd == "bench")
                {
                    using var zip = new GZipStream(File.Create(path + ".gz"), CompressionLevel.SmallestSize);
                    using var input = File.OpenRead(dir + "/" + f);
                    input.CopyTo(zip);
                }
                else
                {
                    var data = File.ReadAllText(dir + "/" + f);
                    Require(!Regex.IsMatch(data, @"(/mnt/[a-z]/|/home/|[A-Z]:\\Users|PRIVATE KEY|Bearer |password=|\.tfstate|/tmp/)"), "sensitive path in " + f);
                    File.Copy(dir + "/" + f, path);
                }
            }
            Validate(dest);
            r.Pass("bundle " + cmd);
        }
    }
    public static void Links(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".html") || f.EndsWith(".md") || f.EndsWith(".svg")))
        {
            foreach (Match match in Regex.Matches(File.ReadAllText(file), """(?:href=['"]|src=['"]|\]\()([^'")#]+)"""))
            {
                var link = match.Groups[1].Value;
                if (link.StartsWith("https://"))
                    continue;
                var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, link));
                Require(path.StartsWith(Environment.CurrentDirectory + "/", StringComparison.Ordinal) && File.Exists(path), "missing link " + file + " -> " + link);
            }
        }
    }
    public static void Verify(Run r)
    {
        var runs = Discover();
        foreach (string cmd in new[] { "register-demo", "register-check", "test", "change-demo", "change-check", "feed-demo", "feed-udp", "feed-check", "story", "story-unavailable", "story-conflict", "story-no-head" })
        {
            string dir = runs[cmd];
            var m = Validate(dir);
            Require(dir.StartsWith("runs/") && m.GetProperty("source").GetString() == Query("bash tools/source.sh") &&
                m.GetProperty("source").GetString() == m.GetProperty("end_source").GetString(), "stale " + cmd);
            Links(dir);
            r.Pass(cmd + " verified " + dir);
        }
        foreach (var dir in Directory.GetDirectories("evidence/examples").Concat(Directory.GetDirectories("evidence/rebuild")))
            Validate(dir);
        Links("site");
        Links("evidence/examples");
        Links("docs");
        r.Pass("release checksums and local links");
        r.Json("checked.json", runs);
    }
}
