namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>2026-12-01-b518d: the one place a PoC's host is made.</summary>
public static class PocTargetHosts
{
    /// <summary>The host a PoC at <paramref name="address"/> is reached at — the target's domain_pattern with its {app}
    /// replaced by the address (not the technical key); null while the target names no pattern.</summary>
    public static string? HostOf(this PocTargetConfig target, string address)
    {
        ArgumentNullException.ThrowIfNull(target);
        return string.IsNullOrWhiteSpace(target.DomainPattern)
            ? null : target.DomainPattern.Replace("{app}", address, StringComparison.Ordinal);
    }
}
