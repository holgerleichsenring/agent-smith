namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-c81eb: two targets on one repo must keep their folders apart — a folder of one equal to or inside the
/// other's root would let one target's commit replace or delete the other's files, and a shared template_path would give
/// both one app template the install writes once. 2026-12-01-ebf3a: each folder is compared on its own repo — root on the
/// source repo, deploy_root and template_path on the GitOps repo. 2026-12-01-f674: a PoC is one file directly in
/// deploy_root, so a folder inside another target's deploy_root is no longer in its way; two deploy_roots on one GitOps
/// repo still may neither be equal (two empty ones included: both the repo root) nor nest, because one target's PoC files
/// and its old-folder deletions would reach the other's.
/// </summary>
public sealed class PocSharedRepoFolders(IReadOnlyList<PocTargetConfig> targets)
{
    public IEnumerable<string> Problems()
    {
        var pairs = from a in targets from b in targets where !ReferenceEquals(a, b) select (a, b);
        foreach (var (a, b) in pairs)
        {
            foreach (var (repo, key, path) in Folders(a))
                if (SameRepo(b.SourceRepo, repo) && Inside(path, b.Root))
                    yield return $"pocs.targets[].{key} of target '{a.Name}' ('{path}') lies in root of target '{b.Name}' "
                        + $"('{b.Root}') on the shared repo '{b.SourceRepo}'; keep them apart, because one target's commits "
                        + "would replace or delete the other's files";
            if (SameRepo(a.GitOpsRepoRef(), b.GitOpsRepoRef()) && SharesDeployRoot(a, b))
                yield return $"pocs.targets[].deploy_root of target '{a.Name}' ('{a.DeployRoot}') is or lies in deploy_root of "
                    + $"target '{b.Name}' ('{b.DeployRoot}') on the shared GitOps repo '{a.GitOpsRepoRef()}'; give each its own "
                    + "folder, because one target's PoC files and old-folder deletions would reach the other's";
            if (string.CompareOrdinal(a.Name, b.Name) < 0 && SameRepo(a.GitOpsRepoRef(), b.GitOpsRepoRef()) && Same(a.TemplatePath, b.TemplatePath))
                yield return $"pocs.targets[].template_path of targets '{a.Name}' and '{b.Name}' is '{a.TemplatePath}' on the "
                    + $"shared GitOps repo '{a.GitOpsRepoRef()}'; give each its own, because each target's install writes its app template";
        }
    }

    private static (string Repo, string Key, string Path)[] Folders(PocTargetConfig target) =>
        [(target.SourceRepo, "root", target.Root), (target.GitOpsRepoRef(), "deploy_root", target.DeployRoot),
            (target.GitOpsRepoRef(), "template_path", target.TemplatePath)];

    // Equal (both empty included) is reported once, by the pair in name order; nesting by the inner one.
    private static bool SharesDeployRoot(PocTargetConfig a, PocTargetConfig b)
    {
        var (inner, outer) = (Root(a.DeployRoot), Root(b.DeployRoot));
        if (inner == outer) return string.CompareOrdinal(a.Name, b.Name) < 0;
        return Inside(inner, outer);
    }

    private static string Root(string? path) => (path ?? string.Empty).Trim().Trim('/');

    private static bool SameRepo(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool Inside(string path, string outer) =>
        !string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(outer)
        && (path.TrimEnd('/') + "/").StartsWith(outer.TrimEnd('/') + "/", StringComparison.Ordinal);

    private static bool Same(string a, string b) => string.Equals(a.TrimEnd('/'), b.TrimEnd('/'), StringComparison.Ordinal);
}
