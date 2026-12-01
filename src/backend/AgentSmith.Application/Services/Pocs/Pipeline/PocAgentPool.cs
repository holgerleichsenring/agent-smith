using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>
/// 2026-12-01-86a1: where a target's build jobs run, as each host's YAML says it — the host's own ubuntu-latest when no
/// pool is named, else the pool (Azure DevOps 'pool: name:') or runner label (GitHub 'runs-on:'), single-quoted. A name
/// outside the pool-name pattern is refused here as well as at load, because it lands in YAML.
/// </summary>
public static class PocAgentPool
{
    public const string HostedImage = "ubuntu-latest";

    /// <summary>The body of an Azure DevOps job's 'pool:' mapping.</summary>
    public static string Azure(string? pool) => pool is null ? $"vmImage: {HostedImage}" : $"name: '{Checked(pool)}'";

    /// <summary>A GitHub job's 'runs-on:' value.</summary>
    public static string GitHub(string? pool) => pool is null ? HostedImage : $"'{Checked(pool)}'";

    private static string Checked(string pool) => PocTargetConfig.IsAgentPoolName(pool) ? pool
        : throw new ArgumentException($"pocs.targets[].agent_pool '{pool}' is no pool name (letters, digits, spaces, '-', '_' "
            + "and '.'), so the pipeline is not rendered", nameof(pool));
}
