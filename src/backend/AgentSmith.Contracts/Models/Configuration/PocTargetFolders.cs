namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-933da: the three folders of a PoC target — root, deploy_root and template_path. Each must be a relative path
/// of plain segments, and none may lie inside another, because the steps that write them are scoped to their folder.
/// 2026-12-01-ebf3a: root lies in the source repo, deploy_root and template_path in the GitOps repo, so root is held apart
/// from them only when both are one repo. 2026-12-01-f674: deploy_root may be empty (the repo root), and a folder may lie
/// inside deploy_root, because a PoC is one file &lt;deploy_root&gt;/&lt;poc&gt;.yaml directly in it; deploy_root inside
/// root or template_path, or equal to either, stays refused.
/// </summary>
public sealed class PocTargetFolders(PocTargetConfig target)
{
    private const string DeployRootKey = "deploy_root";

    public IEnumerable<string> Problems()
    {
        var folders = new (string Key, string Path)[]
        {
            ("root", target.Root), (DeployRootKey, target.DeployRoot), ("template_path", target.TemplatePath),
        };
        foreach (var (key, path) in folders.Where(f => !IsPlain(f.Path) && !(f.Key == DeployRootKey && string.IsNullOrWhiteSpace(f.Path))))
            yield return $"pocs.targets[].{key} of target '{target.Name}' is '{path}'; it must be a relative path without "
                + "'..', a backslash or an empty segment, because every step is scoped to that folder of its repo";
        foreach (var (inner, outer) in Nested(folders).Where(pair => pair.Outer.Key != DeployRootKey || pair.Inner.Path == pair.Outer.Path)
                     .Where(pair => target.SharesOneRepo() || !Touches(pair, "root")))
            yield return $"pocs.targets[].{inner.Key} of target '{target.Name}' ('{inner.Path}') lies inside "
                + $"{outer.Key} ('{outer.Path}'); keep them apart, because each is written by a different step";
    }

    private static bool Touches(((string Key, string Path) Inner, (string Key, string Path) Outer) pair, string key) =>
        pair.Inner.Key == key || pair.Outer.Key == key;

    private static bool IsPlain(string? path) =>
        !string.IsNullOrEmpty(path) && !path.StartsWith('/') && !path.Contains('\\') && !path.Contains(':')
        && path.Split('/').All(segment => segment.Length > 0 && segment != ".." && segment != ".");

    private static IEnumerable<((string Key, string Path) Inner, (string Key, string Path) Outer)> Nested(
        (string Key, string Path)[] folders) =>
        from inner in folders
        from outer in folders
        where inner.Key != outer.Key && IsPlain(inner.Path) && IsPlain(outer.Path)
              && (inner.Path + "/").StartsWith(outer.Path + "/", StringComparison.Ordinal)
              && (inner.Path != outer.Path || string.CompareOrdinal(inner.Key, outer.Key) > 0)
        select (inner, outer);
}
