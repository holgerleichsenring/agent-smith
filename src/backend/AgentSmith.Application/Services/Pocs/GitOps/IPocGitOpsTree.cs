using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-d644a: the GitOps repo's default branch as one GitOps job reads it — a folder's files listed (bounded, a
/// truncated listing said), a file read (null when the branch holds none). The planners read this, never the host's API;
/// <see cref="PocGitOpsSession"/> answers it from a sparse clone.
/// </summary>
public interface IPocGitOpsTree
{
    /// <summary>The branch the tree is (for sentences).</summary>
    string Branch { get; }

    Task<RepoFileListing> ListFilesUnderAsync(string folder, int maxFiles, CancellationToken ct);

    Task<string?> TryReadFileAsync(string path, CancellationToken ct);
}

/// <summary>2026-12-01-d644a: a GitOps job's open tree that also commits — see <see cref="PocGitOpsSession"/>.</summary>
public interface IPocGitOpsSession : IPocGitOpsTree, IAsyncDisposable
{
    /// <summary>The commit's sha, or null when the changes leave the branch as it is. <paramref name="pushTo"/> is the repo
    /// the push and its rebase fetch authenticate as.</summary>
    Task<string?> CommitAsync(IReadOnlyList<RepoFile> changes, string message, RepoConnection pushTo, int attempts, CancellationToken ct);

    /// <summary>2026-12-01-d644b: whether <paramref name="pushTo"/>'s credential may push to the branch — a dry-run push of
    /// the head, which the host authorises as a push; git's refusal, or null when it may. A branch protection the host
    /// checks only on a real update is not seen.</summary>
    Task<string?> PushRefusalAsync(RepoConnection pushTo, CancellationToken ct);
}

/// <summary>2026-12-01-d644a: opens a PoC target's GitOps repo for one job — see <see cref="PocGitOpsCheckout"/>.</summary>
public interface IPocGitOpsCheckout
{
    /// <summary>The default branch narrowed to <paramref name="paths"/> (a folder ends with '/').</summary>
    Task<IPocGitOpsSession> OpenAsync(RepoConnection repo, PocTargetConfig target, IReadOnlyList<string> paths, CancellationToken ct);
}
