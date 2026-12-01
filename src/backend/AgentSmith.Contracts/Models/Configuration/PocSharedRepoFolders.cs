namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-c81eb: two targets on one repo must keep their folders apart — a folder of one equal to or inside the
/// other's root or deploy_root would let one target's commit replace or delete the other's files, and a shared
/// template_path would give both one app template the install writes once. 2026-12-01-ebf3a: each folder is compared on
/// its own repo — root on the source repo, deploy_root and template_path on the GitOps repo — so two targets that share
/// only one of the two repos are compared there alone.
/// </summary>
public sealed class PocSharedRepoFolders(IReadOnlyList<PocTargetConfig> targets)
{
    public IEnumerable<string> Problems()
    {
        var pairs = from a in targets from b in targets where !ReferenceEquals(a, b) select (a, b);
        foreach (var (a, b) in pairs)
        {
            foreach (var (repo, key, path) in Folders(a))
            foreach (var (outerRepo, outerKey, outer) in Outers(b).Where(o => SameRepo(o.Repo, repo) && Inside(path, o.Path)))
                yield return $"pocs.targets[].{key} of target '{a.Name}' ('{path}') lies in {outerKey} of target '{b.Name}' "
                    + $"('{outer}') on the shared repo '{outerRepo}'; keep them apart, because one target's commits "
                    + "would replace or delete the other's files";
            if (string.CompareOrdinal(a.Name, b.Name) < 0 && SameRepo(a.GitOpsRepoRef(), b.GitOpsRepoRef()) && Same(a.TemplatePath, b.TemplatePath))
                yield return $"pocs.targets[].template_path of targets '{a.Name}' and '{b.Name}' is '{a.TemplatePath}' on the "
                    + $"shared GitOps repo '{a.GitOpsRepoRef()}'; give each its own, because each target's install writes its app template";
        }
    }

    private static (string Repo, string Key, string Path)[] Folders(PocTargetConfig target) =>
        [(target.SourceRepo, "root", target.Root), (target.GitOpsRepoRef(), "deploy_root", target.DeployRoot),
            (target.GitOpsRepoRef(), "template_path", target.TemplatePath)];

    private static (string Repo, string Key, string Path)[] Outers(PocTargetConfig target) =>
        [(target.SourceRepo, "root", target.Root), (target.GitOpsRepoRef(), "deploy_root", target.DeployRoot)];

    private static bool SameRepo(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool Inside(string path, string outer) =>
        !string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(outer)
        && (path.TrimEnd('/') + "/").StartsWith(outer.TrimEnd('/') + "/", StringComparison.Ordinal);

    private static bool Same(string a, string b) => string.Equals(a.TrimEnd('/'), b.TrimEnd('/'), StringComparison.Ordinal);
}
