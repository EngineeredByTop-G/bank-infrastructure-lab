using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;

record Entry(string Stream, string Epoch, long Seq, string EventId, string InstructionId, string Asset, string From, string To, long Units)
{
    public const string Header = "stream_id,epoch,seq,event_id,instruction_id,asset,from_account,to_account,units";
    public string Wire() => FormattableString.Invariant($"v1,{Stream},{Epoch},{Seq},{EventId},{InstructionId},{Asset},{From},{To},{Units}\n");
    public string Digest() => Hash(Wire());
    public static string Hash(string data) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(data)));
    public static bool Token(string? s) => s != null && Regex.IsMatch(s, @"\A[A-Za-z0-9_-]{1,64}\z", RegexOptions.CultureInvariant);
    public string? Invalid() =>
        !new[] { Stream, Epoch, EventId, InstructionId, Asset, From, To }.All(Token) ? "BAD_ID" :
        Seq <= 0 ? "BAD_SEQUENCE" : Units <= 0 ? "BAD_UNITS" : From == To ? "SELF_TRANSFER" : null;
    public static long Number(string s) => long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out long n)
        && n.ToString(CultureInfo.InvariantCulture) == s ? n : throw new InvalidDataException("BAD_INTEGER");
    public static Entry Parse(string line)
    {
        string[] f = line.Split(',');
        if (f.Length != 10 || f[0] != "v1")
            throw new InvalidDataException("SCHEMA");
        var e = new Entry(f[1], f[2], Number(f[3]), f[4], f[5], f[6], f[7], f[8], Number(f[9]));
        if (e.Invalid() is string why)
            throw new InvalidDataException(why);
        return e;
    }
    public static string[] Csv(string file, string header)
    {
        var input = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(file));
        if (!input.EndsWith('\n') || input.Contains('\r') || !input.StartsWith(header + "\n", StringComparison.Ordinal))
            throw new InvalidDataException("SCHEMA_OR_ENCODING");
        return input[..^1].Split('\n').Skip(1).ToArray();
    }
    public static Entry[] Journal(string path = "fixtures/v1/committed.csv") => Csv(path, Header).Select(l => Parse("v1," + l)).ToArray();
}

record Balance(string Asset, string Account, long? Units);
record Break(string Asset, string Account, long? Official, long? Mirror, long? Delta, string Status);
record Receipt(string State, string? Reason, string? Digest = null, string? EventId = null, long? Seq = null);
record BookTotal(int Known, int Missing, int Unknown, long? Units, bool Overflow)
{
    public static BookTotal Count(Break[] rows, bool official)
    {
        int known = 0, missing = 0, unknown = 0;
        long sum = 0;
        bool overflow = false;
        foreach (var row in rows)
        {
            var units = official ? row.Official : row.Mirror;
            if (units is long n)
            {
                known++;
                if (n > long.MaxValue - sum)
                    overflow = true;
                else
                    sum += n;
            }
            else if (row.Status == "MISSING_BOTH" || row.Status == (official ? "MISSING_OFFICIAL" : "MISSING_MIRROR"))
                missing++;
            else
                unknown++;
        }
        return new(known, missing, unknown, known > 0 && missing + unknown == 0 && !overflow ? sum : null, overflow);
    }
}
record Comparison(string Asset, int Keys, int Exceptions, BookTotal Official, BookTotal Mirror);
record Decision(string Id, string Outcome, string Account, string Asset, long Requested, long? Held, long? Shortfall, long Cut, long Applied, long? Head, string[] Flags, Break[] Rows, DateTime At, string OfficialSnapshot, string MirrorSnapshot, string? Conflict)
{
    // Only compare like assets at the same cutoff. A missing total stays unknown.
    public Comparison? Comparison
    {
        get
        {
            var rows = Rows.Where(row => row.Asset == Asset).ToArray();
            return rows.Length == 0 ? null : new(Asset, rows.Length, rows.Count(row => row.Status != "MATCH"), BookTotal.Count(rows, true), BookTotal.Count(rows, false));
        }
    }
}
