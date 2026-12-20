// The same go/no-go decision guards the simulated and routed rehearsals.
record ChangePolicy(bool Forward, bool Return, bool ConfigMatches, bool[] Recent, long Pending, bool Rollback)
{
    public IEnumerable<string> Blockers()
    {
        if (!Forward)
            yield return "R3 forward path unavailable";
        if (!Return)
            yield return "R3 return path unavailable";
        if (!ConfigMatches)
            yield return "Configuration changed";
        if (Recent.Length < 3 || !Recent.TakeLast(3).All(ok => ok))
            yield return "Three consecutive commits required";
        if (Pending != 0)
            yield return "Unresolved instructions";
        if (!Rollback)
            yield return "Rollback unavailable";
    }
    public string Decision => Blockers().Any() ? "DEFER" : "APPROVE";
    public const int StallLimit = 3;
    public const int AgeLimitMs = 5000;
    public static bool MustRollback(int stalls, double ageMs, bool inconsistent = false) =>
        inconsistent || stalls >= StallLimit || ageMs > AgeLimitMs;
}
