using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: puts the default app template into &lt;template_path&gt;/app/ of the target's GitOps repo in one
/// commit; once written the files are the operator's. 2026-11-30-6917: only into an EMPTY folder — the render fills every
/// file there, so topping up an operator's own template with the defaults it replaced would deploy them beside it. A
/// folder holding anything → nothing written, and that is said. 2026-12-01-ebf3c: the starter is the Gateway API set, so
/// an empty folder needs the target's gateway name and namespace; Install asks <see cref="StarterRefusalAsync"/> before it
/// writes anything. 2026-12-01-d644a: the folder is read from a sparse clone of the GitOps repo and the starter committed
/// with a plain push (<see cref="IPocGitOpsSession"/>), no host API; a refused push is said, not thrown. 2026-12-01-d644b: pushed
/// with the target's gitops_push_secret, which <see cref="RefusalAsync"/> proves with a dry-run push first.
/// </summary>
public sealed class PocAppTemplateWrite(IPocGitOpsCheckout checkout, PocAppTemplateDefaults defaults)
{
    public async Task<(bool Written, string Sentence)> WriteAsync(
        RepoConnection repo, PocTargetConfig target, PocGitOpsConfig bounds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(bounds);
        var folder = PocTemplateRead.Folder(target);
        await using var tree = await checkout.OpenAsync(repo, target, [PocTemplateRead.Pattern(target)], ct);
        if ((await tree.ListFilesUnderAsync(folder, bounds.MaxFolderFiles, ct)).Files.Count > 0)
            return (true, $"{repo.Name}:{folder}/ already holds the app template; nothing was written.");
        if (!target.Gateway.IsSet) return (false, NoGateway(repo, target, folder));
        var files = defaults.Render(target).Select(f => new RepoFile($"{folder}/{f.Name}", f.Text)).ToList();
        try
        {
            var sha = await tree.CommitAsync(files, $"poc app template for target {target.Name}", PocTargetRepos.PushAs(repo, target), bounds.CommitAttempts, ct);
            return (true, $"The app template of target '{target.Name}' is commit {sha} in {repo.Name}:{folder}/ ({files.Count} file(s)).");
        }
        catch (Exception refused) when (refused is InvalidOperationException or MissingCredentialException)
        {
            return (false, $"The app template of target '{target.Name}' could not be written to {repo.Name}: {refused.Message}");
        }
    }

    /// <summary>Why Install may write nothing, asked before it writes anything; null when it may. 2026-12-01-d644b: the GitOps
    /// push credential cannot push (a dry-run push, naming which credential failed). 2026-12-01-ebf3c: the folder is empty
    /// and the target names no gateway.</summary>
    public async Task<string?> RefusalAsync(RepoConnection repo, PocTargetConfig target, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        var folder = PocTemplateRead.Folder(target);
        await using var tree = await checkout.OpenAsync(repo, target, [PocTemplateRead.Pattern(target)], ct);
        if (await PushRefusalAsync(tree, repo, target, ct) is { } refused) return refused;
        if (target.Gateway.IsSet) return null;
        var listing = await tree.ListFilesUnderAsync(folder, maxFiles, ct);
        return listing.Files.Count > 0 ? null : NoGateway(repo, target, folder);
    }

    private static async Task<string?> PushRefusalAsync(IPocGitOpsSession tree, RepoConnection repo, PocTargetConfig target, CancellationToken ct)
    {
        try
        {
            return await tree.PushRefusalAsync(PocTargetRepos.PushAs(repo, target), ct) is { } said ? Refused(repo, target, said) : null;
        }
        catch (MissingCredentialException missing)
        {
            return Refused(repo, target, missing.Message);
        }
    }

    private static string Refused(RepoConnection repo, PocTargetConfig target, string why) =>
        $"{PocTargetRepos.PushCredential(repo, target)} cannot push to {repo.Name}, so no PoC of target '{target.Name}' could be "
        + $"deployed; it needs write access to that repository (GitLab: write_repository). {why}";

    private static string NoGateway(RepoConnection repo, PocTargetConfig target, string folder) =>
        $"{repo.Name}:{folder}/ is empty, so Install would write the Gateway API starter, but {PocGatewayConfig.Key}.name and "
        + $"namespace of target '{target.Name}' are not both set; set them, or put your own template there first.";
}
