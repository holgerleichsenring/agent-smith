using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-f674: a PoC's folder of the folder-per-PoC model, which its next commit deletes. The folder counts as
/// codeably's only when its direct child configmap.yaml is the ConfigMap poc-config every render wrote there; anything
/// else (no folder, an empty deploy_root, an operator's folder of that name) is left alone. A truncated listing is
/// refused naming pocs.gitops.max_folder_files.
/// </summary>
public sealed class PocLegacyDeployFolder(PocDeployFile file)
{
    public async Task<(IReadOnlyList<string> Files, string? Refusal)> FindAsync(
        ISourceProvider provider, BranchName branch, string? folder, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(provider);
        if (folder is null) return ([], null);
        var listing = await provider.ListFilesUnderAsync(folder, branch, maxFiles, ct);
        if (listing.Truncated)
            return ([], $"the old deploy folder {folder}/ holds more than {maxFiles} files (pocs.gitops.max_folder_files); it "
                + "held a handful of rendered manifests, so files someone else put there are not planned for deletion");
        var marker = $"{folder}/{PocManifestNames.ConfigMapFile}";
        if (!listing.Files.Contains(marker, StringComparer.Ordinal)) return ([], null);
        var text = await provider.TryReadFileAsync(marker, branch, ct);
        return text is not null && file.Documents(text).Any(file.IsConfig)
            ? ([.. listing.Files.Order(StringComparer.Ordinal)], null)
            : ([], null);
    }
}
