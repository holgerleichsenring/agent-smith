using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: copies a PoC's committed folder into a folder on a branch of another repo as one commit. A sparse,
/// blob-less clone of the destination holds only that folder on its branch (cut from the default branch when new); the
/// folder is emptied, the source commit fetched by sha at depth 1 from the source repo with ITS credential, and its
/// folder's tree read into place (git moves the bytes, so binaries and modes stay intact); a plain push follows.
/// Nothing staged answers the branch head, so a repeated copy of the same commit writes nothing. The folder is read
/// back for the conversation before the sandbox goes.
/// </summary>
public sealed class PocTransferCopy(
    PocGitSandbox sandboxes, PocSparseCheckout checkout, PocGit git, PocFolderPush push, SandboxGitOperations operations,
    PocTransferFiles files)
{
    public async Task<(string Sha, PocTransferRead Read)> CopyAsync(
        ResolvedProject project, PocTransferSource source, RepoConnection target, PocSourceSpot spot, string message,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(spot);
        await using var sandbox = await sandboxes.OpenAsync(project, ct);
        var (_, existed) = await checkout.OpenAsync(sandbox, target, spot, ct);
        await git.RunAsync(sandbox, $"Emptying '{spot.Folder}'", ["rm", "-r", "-q", "--ignore-unmatch", "--", spot.Folder], ct);
        await git.RunAsync(sandbox, $"Fetching commit {source.CommitSha} of '{source.Repo.Name}'",
            ["fetch", "-q", "--depth", "1", "--no-tags", source.Repo.Url!, source.CommitSha], ct, source.Repo);
        await git.RunAsync(sandbox, $"Copying '{source.Folder}' into '{spot.Folder}'",
            ["read-tree", $"--prefix={spot.Folder}/", "-u", $"{source.CommitSha}:{source.Folder}"], ct);
        var sha = await operations.HasStagedChangesAsync(sandbox, ct) ? await push.CommitAndPushAsync(sandbox, target, spot.Branch, message, ct)
            : existed ? await operations.GetHeadCommitAsync(sandbox, ct)
            : await push.PushBranchAsync(sandbox, target, spot.Branch, ct);
        return (sha, await files.ReadAsync(sandbox, spot.Folder, ct));
    }
}
