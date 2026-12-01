using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>2026-11-23-933dd: a target's repos as the repositories they name — a repos-catalog name, or connection/name of
/// a configured connection, built as a project's exact connection reference is, stamped with pocs.machine.
/// 2026-12-01-ebf3a: two of them — the source repo (code, one branch per PoC, the build pipeline) and the GitOps repo
/// (app template, deploy folders), which is the source repo when gitops_repo is empty.
/// 2026-12-01-b518a: every repo it answers carries no DefaultBranch (a Local repo excepted, which has no host to ask), so
/// each PoC step works on the repo's own default branch — ISourceProvider.GetDefaultBranchAsync asks the host, a clone
/// takes the remote HEAD. A configured default_branch is the working branch of ordinary projects, never a PoC's.</summary>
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

    /// <summary>2026-12-01-d644b: the GitOps repo as its pushes authenticate — with the target's gitops_push_secret as its
    /// auth (the machine identity dropped, so that secret answers), or as it is when the field is empty. Only the push and
    /// its rebase fetch use it; the clone and every read keep the connection's credential.</summary>
    public static RepoConnection PushAs(RepoConnection gitops, PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(gitops);
        ArgumentNullException.ThrowIfNull(target);
        return target.GitopsPushSecret?.Trim() is { Length: > 0 } secret ? gitops with { Auth = secret, Machine = null } : gitops;
    }

    /// <summary>2026-12-01-d644b: which credential a GitOps push of <paramref name="target"/> goes as, for sentences.</summary>
    public static string PushCredential(RepoConnection gitops, PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(gitops);
        ArgumentNullException.ThrowIfNull(target);
        return target.GitopsPushSecret?.Trim() is { Length: > 0 } secret
            ? $"pocs.targets[].gitops_push_secret '{secret}' of target '{target.Name}'"
            : $"the credential of repository '{gitops.Name}' (pocs.targets[].gitops_push_secret of target '{target.Name}' is empty)";
    }

    private (RepoConnection? Repo, string? Problem) Resolve(AgentSmithConfig config, string reference, string key)
    {
        ArgumentNullException.ThrowIfNull(config);
        // 2026-11-25-0873: the repository acts under pocs.machine.
        if (config.Repos.FirstOrDefault(r => ConfigNames.Comparer.Equals(r.Key, reference)).Value is { } catalogued)
            return (OwnBranch(PocMachine.Stamp(config.Pocs, catalogued)), null);
        var slash = reference.IndexOf('/');
        if (slash > 0 && config.Connections.FirstOrDefault(c => ConfigNames.Comparer.Equals(c.Key, reference[..slash])).Value is { } connection)
            return (OwnBranch(PocMachine.Stamp(config.Pocs, urls.Build(connection, reference[(slash + 1)..], null))), null);
        return (null, $"{key} names '{reference}', which is neither a repos-catalog name nor connection/name of a configured "
            + "connection");
    }

    private static RepoConnection OwnBranch(RepoConnection repo) =>
        repo.Type == RepoType.Local ? repo : repo with { DefaultBranch = null };
}
