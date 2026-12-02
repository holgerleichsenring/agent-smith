namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-02-d5ff: how the PoC's running revision (Poc.Revision) rolled out — its PocRolloutStates value and the
/// address that answered the check after a follow without Argo CD (scheme://host), null when none answered.</summary>
public sealed record PocRunningRollout(string? RolloutState, string? LiveUrl)
{
    /// <summary>The PoC's link: the address that answered, else https://&lt;host&gt;; null without a host.</summary>
    public static string? UrlOf(string? host, PocRunningRollout? running) =>
        running?.LiveUrl ?? (string.IsNullOrWhiteSpace(host) ? null : $"https://{host}");
}
