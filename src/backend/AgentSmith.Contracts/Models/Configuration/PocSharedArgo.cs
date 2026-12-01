namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-c81ec: two targets on one Argo CD would both claim the Application poc-&lt;name&gt;, because PoC names are
/// unique only per target. 2026-12-01-f674: with the ApplicationSet's namespace and destination_server retired nothing
/// keeps their Applications apart, so two targets on one argo.url are a blocking finding naming both.
/// </summary>
public sealed class PocSharedArgo(IReadOnlyList<PocTargetConfig> targets)
{
    public IEnumerable<string> Problems()
    {
        var argos = targets.Where(t => t.Argo is { Url.Length: > 0 }).ToList();
        foreach (var a in argos)
        foreach (var b in argos.Where(b => string.CompareOrdinal(a.Name, b.Name) < 0 && SameUrl(a.Argo!.Url, b.Argo!.Url)))
            yield return $"{PocArgoConfig.Key}.url of targets '{a.Name}' and '{b.Name}' is the one Argo CD '{a.Argo!.Url}'; give "
                + "each target its own Argo CD, because both would follow the Application poc-<name>, and PoC names are unique "
                + "only per target";
    }

    private static bool SameUrl(string a, string b) =>
        string.Equals(a.Trim().TrimEnd('/'), b.Trim().TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
}
