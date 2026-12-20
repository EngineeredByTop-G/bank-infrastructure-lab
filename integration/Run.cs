global using System.Text.Json;
global using System.Diagnostics;
global using static Check;
using System.Security.Cryptography;
using System.Reflection;

static class Check
{
    public static void Require(bool ok, string name)
    {
        if (!ok)
            throw new InvalidDataException(name);
    }
    public static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    public static string Sha(string file)
    {
        using var f = File.OpenRead(file);
        return Convert.ToHexStringLower(SHA256.HashData(f));
    }
    public static string App => Assembly.GetExecutingAssembly().Location;
    public static Process Start(string exe, params string[] args)
    {
        var p = new ProcessStartInfo(exe) { UseShellExecute = false };
        foreach (var a in args)
            p.ArgumentList.Add(a);
        return Process.Start(p)!;
    }
    public static int Wait(Process p, int seconds = 60)
    {
        using (p)
        {
            if (!p.WaitForExit(seconds * 1000))
            {
                p.Kill(true);
                throw new TimeoutException("DEADLINE");
            }
            return p.ExitCode;
        }
    }
    public static void Call(string exe, params string[] args) => Require(Wait(Start(exe, args), exe == "bash" ? 240 : 90) == 0, exe + " failed");
    public static string Query(string script)
    {
        var psi = new ProcessStartInfo("bash") { RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add(script);
        using var p = Process.Start(psi)!;
        string s = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return s.Trim();
    }
}
sealed class Run
{
    public string Id { get; } = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + "-" + Guid.NewGuid().ToString("N")[..8];
    public readonly string Command, Profile;
    readonly string? root;
    public bool Standalone => root != null;
    public string Dir => Path.Combine(root ?? "runs", Id);
    public string PathOf(string s) => Dir + "/" + s;
    public readonly List<string> Tests = [];
    readonly string source;
    readonly DateTime utc = DateTime.UtcNow;
    readonly long origin = Stopwatch.GetTimestamp();
    public Run(string command, string profile, string? outputRoot = null)
    {
        root = outputRoot;
        source = Source();
        Command = command;
        Profile = profile;
        Directory.CreateDirectory(Dir);
        if (!Standalone)
            Console.WriteLine($"{command} {profile} {Dir}");
    }
    string Source() => Standalone ? Sha(App) : Query("bash tools/source.sh");
    public void Pass(string name, bool ok = true)
    {
        Require(ok, name);
        Tests.Add(name);
        if (!Standalone)
            Console.WriteLine("PASS " + name);
    }
    public void Write(string name, string data) => File.WriteAllText(PathOf(name), data);
    public void Json(string name, object data) => Write(name, JsonSerializer.Serialize(data, Pretty) + "\n");
    public void End(string status, string? error = null)
    {
        Json("result.json", new
        {
            status,
            error,
            assertions = Tests
        });
        Write("summary.md", $"# {Command} · {status} · {Profile}\n\n{(Profile is "FILE" or "UDP_LOOPBACK" ? "Local journal" : "Four-member fixture")} · {Id}\n\n{error}\n\n" + string.Join("\n", Tests.Select(x => "- " + x)) + "\n");
        var files = Directory.GetFiles(Dir, "*", SearchOption.AllDirectories).Where(f => !Path.GetFileName(f).Contains(".db") && !f.EndsWith(".pid")).Order().ToDictionary(f => Path.GetRelativePath(Dir, f).Replace('\\', '/'), Sha);
        var inputs = Directory.GetFiles("fixtures/v1").Concat(Standalone ? new[] { "register/sql/schema.sql", "docs/change-review.md" } : Directory.GetFiles("contracts/v1")).Order().ToDictionary(f => f.Replace('\\', '/'), Sha);
        var endSource = Source();
        Json("manifest.partial", new
        {
            run_id = Id,
            command = (Standalone ? "ChangeLab run " : "make ") + Command,
            start_utc = utc,
            monotonic_origin = origin,
            ticks_per_second = Stopwatch.Frequency,
            elapsed_ms = Stopwatch.GetElapsedTime(origin).TotalMilliseconds,
            profile = Profile,
            ledger = Profile == "FILE" || Profile == "UDP_LOOPBACK" ? "N/A" : "FOUR_MEMBER_FIXTURE",
            outcome = status,
            assertions = Tests,
            error,
            source,
            endSource,
            tree = Standalone ? "packaged assembly" : Query("git rev-parse --git-dir >/dev/null || { echo export; exit; }; if test -n \"$(git status --porcelain)\"; then echo dirty; else echo clean; fi"),
            versions = Standalone ? ".NET " + Environment.Version : Query("dotnet --version; sqlite3 --version | cut -d' ' -f1; g++ --version | head -1; cmake --version | head -1; terraform version 2>/dev/null | head -1; dpkg-query -W frr 2>/dev/null"),
            host = Standalone ? Environment.OSVersion.ToString() : Query("uname -smr; nproc; grep MemTotal /proc/meminfo; grep -m1 'model name' /proc/cpuinfo; cat /sys/fs/cgroup/{cpu.max,memory.max} 2>/dev/null"),
            seed = 1901,
            inputs,
            files
        });
        File.Move(PathOf("manifest.partial"), PathOf("manifest.json"));
        if (!Standalone)
            Console.WriteLine($"{status} {Dir}/manifest.json");
    }
}
