using AgentSmith.Contracts.Providers;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-01-f674 (was PocFolderChanges, c81eb): what one GitOps commit changes for a PoC — its file written,
/// its old folder deleted — and the sealed files an unchanged seal keeps but the branch lost.</summary>
public sealed record PocDeployChanges(IReadOnlyList<RepoFile> Changes, IReadOnlyList<string> Missing)
{
    public bool IsEmpty => Changes.Count == 0;
}
