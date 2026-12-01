using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>2026-11-23-933dd: a target's repos as the repositories they name — a repos-catalog name, or connection/name of
/// a configured connection, built as a project's exact connection reference is, stamped with pocs.machine.
/// 2026-12-01-ebf3a: two of them — the source repo (code, one branch per PoC, the build pipeline) and the GitOps repo
/// (app template, deploy folders), which is the source repo when gitops_repo is empty.</summary>
public sealed class PocTargetRepos(IConnectionRepoUrlBuilder urls)
{
    public (RepoConnection? Repo, string? Problem) Source(AgentSmithConfig config, PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return Resolve(config, target.SourceRepo, $"pocs.targets[].source_repo of target '{target.Name}'");
    }

    public (RepoConnection? Repo, string? Problem) GitOps(AgentSmithConfig config, PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var key = string.IsNullOrWhiteSpace(target.GitopsRepo) ? "source_repo" : "gitops_repo";
        return Resolve(config, target.GitOpsRepoRef(), $"pocs.targets[].{key} of target '{target.Name}'");
    }

    private (RepoConnection? Repo, string? Problem) Resolve(AgentSmithConfig config, string reference, string key)
    {
        ArgumentNullException.ThrowIfNull(config);
        // 2026-11-25-0873: the repository acts under pocs.machine.
        if (config.Repos.FirstOrDefault(r => ConfigNames.Comparer.Equals(r.Key, reference)).Value is { } catalogued)
            return (PocMachine.Stamp(config.Pocs, catalogued), null);
        var slash = reference.IndexOf('/');
        if (slash > 0 && config.Connections.FirstOrDefault(c => ConfigNames.Comparer.Equals(c.Key, reference[..slash])).Value is { } connection)
            return (PocMachine.Stamp(config.Pocs, urls.Build(connection, reference[(slash + 1)..], null)), null);
        return (null, $"{key} names '{reference}', which is neither a repos-catalog name nor connection/name of a configured "
            + "connection");
    }
}
