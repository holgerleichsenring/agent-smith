using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: puts the default app template into &lt;template_path&gt;/app/ of the target's GitOps repo in one
/// checkout-free write; once written the files are the operator's. 2026-11-30-6917: only into an EMPTY folder — the
/// render fills every file there, so topping up an operator's own template with the defaults it replaced would deploy
/// them beside it. A folder holding anything → nothing written, and that is said. 2026-12-01-ebf3c: the starter is the
/// Gateway API set, so an empty folder needs the target's gateway name and namespace; Install asks
/// <see cref="StarterRefusalAsync"/> before it writes anything.
/// </summary>
public sealed class PocAppTemplateWrite(ISourceProviderFactory sources, PocAppTemplateDefaults defaults)
{
    public async Task<(bool Written, string Sentence)> WriteAsync(RepoConnection repo, PocTargetConfig target, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        var provider = sources.Create(repo);
        var branch = await provider.GetDefaultBranchAsync(ct);
        var folder = PocTemplateRead.Folder(target);
        if ((await provider.ListFilesUnderAsync(folder, branch, maxFiles, ct)).Files.Count > 0)
            return (true, $"{repo.Name}:{folder}/ already holds the app template; nothing was written.");
        if (!target.Gateway.IsSet) return (false, NoGateway(repo, target, folder));
        var absent = defaults.Render(target).Select(f => new RepoFile($"{folder}/{f.Name}", f.Text)).ToList();
        var written = await provider.WriteFilesToBranchAsync(branch, absent, $"poc app template for target {target.Name}", ct);
        return written.Written
            ? (true, $"The app template of target '{target.Name}' is commit {written.CommitSha} in {repo.Name}:{folder}/ ({absent.Count} file(s)).")
            : (false, $"The app template of target '{target.Name}' could not be written to {repo.Name}: {written.Error}");
    }

    /// <summary>2026-12-01-ebf3c: why Install may not write the starter — the folder is empty and the target names no
    /// gateway; null when the folder holds a template or the gateway is set.</summary>
    public async Task<string?> StarterRefusalAsync(RepoConnection repo, PocTargetConfig target, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Gateway.IsSet) return null;
        var provider = sources.Create(repo);
        var folder = PocTemplateRead.Folder(target);
        var listing = await provider.ListFilesUnderAsync(folder, await provider.GetDefaultBranchAsync(ct), maxFiles, ct);
        return listing.Files.Count > 0 ? null : NoGateway(repo, target, folder);
    }

    private static string NoGateway(RepoConnection repo, PocTargetConfig target, string folder) =>
        $"{repo.Name}:{folder}/ is empty, so Install would write the Gateway API starter, but {PocGatewayConfig.Key}.name and "
        + $"namespace of target '{target.Name}' are not both set; set them, or put your own template there first.";
}
