using System.Text.RegularExpressions;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-01-86a1: the agent pool a target's build pipeline runs on — a self-hosted pool reaches a registry that only
/// admits the operator's network. Empty runs on Microsoft-hosted ubuntu-latest.
/// </summary>
public sealed partial class PocTargetConfig
{
    /// <summary>The self-hosted pool (Azure DevOps) or runner label (GitHub) every build job runs on; empty is the host's
    /// own ubuntu-latest. Its agents need Docker.</summary>
    public string? AgentPool { get; set; }

    /// <summary>The pool name trimmed, or null when none is set.</summary>
    public string? AgentPoolInUse() => string.IsNullOrWhiteSpace(AgentPool) ? null : AgentPool.Trim();

    /// <summary>Whether <paramref name="name"/> is a pool name: letters, digits, space, '-', '_' and '.' — it is written
    /// into the pipeline's YAML.</summary>
    public static bool IsAgentPoolName(string name) => PoolName().IsMatch(name);

    private IEnumerable<string> AgentPoolProblems()
    {
        if (AgentPoolInUse() is { } pool && !IsAgentPoolName(pool))
            yield return $"{Key("agent_pool")} is '{AgentPool}'; it must be a pool name of letters, digits, spaces, '-', '_' "
                + "and '.', because it is written into the build pipeline";
    }

    [GeneratedRegex("^[A-Za-z0-9._ -]+$")]
    private static partial Regex PoolName();
}
