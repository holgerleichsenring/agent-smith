using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-f674 (replaces c81eb's PocFolderPlan): plans a PoC's one file against what the branch holds — written when
/// it differs, nothing when it is equal — and deletes the PoC's old folder in the same commit (the folder-per-PoC
/// migration). A file at that path that codeably did not write is refused, never overwritten. The sealed documents
/// follow <see cref="PocSealedDocuments"/>.
/// </summary>
public sealed class PocDeployFilePlan(PocDeployFile file, PocSealedDocuments sealedDocuments, PocLegacyDeployFolder legacy)
{
    public async Task<(PocDeployChanges? Plan, string? Refusal)> PlanAsync(
        ISourceProvider provider, BranchName branch, PocDeployPaths paths, PocRendered rendered, PocSealResult seal, int maxFiles,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(rendered);
        var current = await provider.TryReadFileAsync(paths.File, branch, ct);
        if (current is not null && !file.IsOurs(current, paths.Poc)) return (null, Foreign(paths));
        var (old, refused) = await legacy.FindAsync(provider, branch, paths.LegacyFolder, maxFiles, ct);
        if (refused is not null) return (null, refused);
        var (documents, missing) = await sealedDocuments.ResolveAsync(provider, branch, seal, current,
            old.Count > 0 ? paths.LegacyFolder : null, rendered.Placements, ct);
        var content = file.Compose(paths.Poc, rendered.Documents, documents);
        var changes = new List<RepoFile>();
        if (current != content) changes.Add(new RepoFile(paths.File, content));
        changes.AddRange(old.Select(RepoFile.Deletion));
        return (new PocDeployChanges(changes, missing), null);
    }

    private string Foreign(PocDeployPaths paths) =>
        $"{paths.File} is on the branch and was not written by codeably (its first line is not '{file.Header(paths.Poc)}'); "
        + "a PoC's deployment file is codeably's alone, so move or delete that file, or delete this PoC and import it under "
        + "another name";
}
