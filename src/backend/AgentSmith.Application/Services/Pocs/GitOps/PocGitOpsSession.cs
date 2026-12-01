using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-d644a: one GitOps job's sparse clone of the GitOps repo's default branch (<see cref="PocGitOpsCheckout"/>).
/// It lists from the branch's tree and reads from the work tree, so a read path must lie inside the paths the clone was
/// narrowed to. <see cref="CommitAsync"/> writes and deletes the planned files, and when anything is staged commits it and
/// pushes plain through <see cref="PocFolderPush"/> (rebased over another commit, up to the attempts given); nothing
/// staged answers null. Disposing it ends the sandbox.
/// </summary>
public sealed class PocGitOpsSession(
    ISandbox sandbox, string branch, PocGit git, ISandboxFileReader files, PocFolderPush push, SandboxGitOperations operations)
    : IPocGitOpsSession
{
    public string Branch => branch;

    public async Task<RepoFileListing> ListFilesUnderAsync(string folder, int maxFiles, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var listed = await git.RunAsync(sandbox, $"Listing '{folder}/'", ["ls-tree", "-r", "--name-only", "HEAD", "--", $"{folder.TrimEnd('/')}/"], ct);
        var paths = listed.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Order(StringComparer.Ordinal).ToList();
        return RepoFileListing.Bounded(paths, maxFiles, hostTruncated: false);
    }

    public Task<string?> TryReadFileAsync(string path, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return files.TryReadAsync(path, ct);
    }

    public async Task<string?> CommitAsync(
        IReadOnlyList<RepoFile> changes, string message, RepoConnection pushTo, int attempts, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(pushTo);
        foreach (var change in changes)
        {
            if (change.Delete)
            {
                await git.RunAsync(sandbox, $"Deleting '{change.Path}'", ["rm", "-q", "--ignore-unmatch", "--", change.Path], ct);
                continue;
            }
            await files.WriteAsync(change.Path, change.Content, ct);
            await git.RunAsync(sandbox, $"Staging '{change.Path}'", ["add", "-f", "--", change.Path], ct);
        }
        if (!await operations.HasStagedChangesAsync(sandbox, ct)) return null;
        return await push.CommitAndPushAsync(sandbox, pushTo, branch, message, ct, attempts);
    }

    public async Task<string?> PushRefusalAsync(RepoConnection pushTo, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pushTo);
        var (exit, said) = await git.ExitAsync(sandbox, ["push", "--dry-run", "--porcelain", "origin", $"HEAD:refs/heads/{branch}"], ct, pushTo);
        return exit == 0 ? null : $"git push --dry-run failed (exit {exit}): {said}";
    }

    public ValueTask DisposeAsync() => sandbox.DisposeAsync();
}
