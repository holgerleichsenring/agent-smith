using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-2e9e: whether the app template lies where the operator's root Argo CD application would apply it — its
/// template_path is deploy_root, lies below it, or deploy_root is empty (the repo root). A root application that recurses
/// into folders then applies the template's placeholder files too, its sync fails, and no PoC's Application is created.
/// A warning only: a read-only Argo token cannot tell which application reads the deploy root, so the recurse and exclude
/// settings are never read.
/// </summary>
public static class PocTemplateSyncScope
{
    /// <summary>The warning sentence, or null when the template folder lies outside the deploy root.</summary>
    public static string? Warning(PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var root = Plain(target.DeployRoot);
        var template = Plain(target.TemplatePath);
        if (template.Length == 0) return null;
        var inside = root.Length == 0 || template == root || template.StartsWith(root + "/", StringComparison.Ordinal);
        if (!inside) return null;
        var where = root.Length == 0 ? "the repository root" : $"'{root}'";
        return $"The template folder '{template}' is below the deploy root {where}; if the Argo CD application that reads the "
            + "deploy root recurses into folders, it applies the template too and its sync fails, so no PoC's Application is "
            + $"created. Set directory.recurse: false or exclude '{template}/**' on that application.";
    }

    private static string Plain(string? path) => (path ?? string.Empty).Trim().Trim('/');
}
