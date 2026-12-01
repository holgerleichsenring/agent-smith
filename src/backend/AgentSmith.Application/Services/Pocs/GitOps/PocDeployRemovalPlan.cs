using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-f674 (replaces c81ed's PocAbsentPlan): a delete's plan — the PoC's file when codeably wrote it, and its old
/// folder of the folder-per-PoC model (<see cref="PocLegacyDeployFolder"/>). A file at that path codeably did not write is
/// left and said. Nothing found plans nothing; a truncated old-folder listing is refused.
/// </summary>
public sealed class PocDeployRemovalPlan(PocDeployFile file, PocLegacyDeployFolder legacy)
{
    public async Task<(PocDeployChanges? Plan, string? Refusal, string? Kept)> PlanAsync(
        ISourceProvider provider, BranchName branch, PocDeployPaths paths, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(paths);
        var (old, refused) = await legacy.FindAsync(provider, branch, paths.LegacyFolder, maxFiles, ct);
        if (refused is not null) return (null, refused, null);
        var changes = new List<RepoFile>();
        string? kept = null;
        if (await provider.TryReadFileAsync(paths.File, branch, ct) is { } current)
        {
            if (file.IsOurs(current, paths.Poc)) changes.Add(RepoFile.Deletion(paths.File));
            else kept = $"{paths.File} was not written by codeably and is left as it is.";
        }
        changes.AddRange(old.Select(RepoFile.Deletion));
        return (new PocDeployChanges(changes, []), null, kept);
    }
}
