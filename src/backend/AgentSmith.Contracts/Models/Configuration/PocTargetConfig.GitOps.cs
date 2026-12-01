namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// The GitOps repo of a PoC target as a target names it: its ref (2026-12-01-ebf3a) and, 2026-12-01-d644b, the token its
/// writes push with — the GitOps repo is read with the connection's token and written with this one.
/// </summary>
public sealed partial class PocTargetConfig
{
    /// <summary>2026-12-01-d644b: the secrets-catalog entry holding the token the GitOps writes (deploy file, delete,
    /// Install's template) push with — on GitLab write_repository on that one project. The connection's own token stays
    /// the read credential (clone, template reads, Check template). Empty pushes with the connection's token.</summary>
    public string? GitopsPushSecret { get; set; }

    /// <summary>2026-12-01-ebf3a: the GitOps repo's ref — gitops_repo, or the source repo when it is empty.</summary>
    public string GitOpsRepoRef() => string.IsNullOrWhiteSpace(GitopsRepo) ? SourceRepo : GitopsRepo.Trim();

    /// <summary>2026-12-01-ebf3a: whether the source and the GitOps repo are one ref (compared as written).</summary>
    public bool SharesOneRepo() => string.Equals(SourceRepo.Trim(), GitOpsRepoRef(), StringComparison.OrdinalIgnoreCase);
}
