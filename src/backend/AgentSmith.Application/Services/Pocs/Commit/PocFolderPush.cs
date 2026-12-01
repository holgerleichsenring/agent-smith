using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Pocs.Commit;

/// <summary>
/// 2026-11-23-933dc: the folder's one commit onto the shared branch with a PLAIN push — never forced, never with a lease
/// that a refetch would turn into an overwrite. A rejected push fetches the branch, rebases the one commit onto the new
/// head (another folder's commit is kept) and pushes plain once more (2026-12-01-d644a: up to the attempts given); the last rejection or a rebase conflict fails with
/// git's message, a protected branch's reason included.
/// </summary>
public sealed class PocFolderPush(SandboxGitOperations operations, GitBranchPusher pusher, PocGit git, IGitTokenResolver credentials)
{
    /// <param name="attempts">2026-12-01-d644a: how many pushes in all (a GitOps write passes pocs.gitops.commit_attempts);
    /// two — one rebase retry — for a source folder.</param>
    public async Task<string> CommitAndPushAsync(
        ISandbox sandbox, RepoConnection repo, string branch, string message, CancellationToken ct, int attempts = 2)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempts, 1);
        try
        {
            await operations.CommitAndPushStagedAsync(sandbox, branch, message, repo, ct, plain: true);
        }
        catch (InvalidOperationException rejected) when (Refused(rejected) && attempts > 1)
        {
            await RebaseAndPushAsync(sandbox, repo, branch, rejected.Message, attempts - 1, ct);
        }
        return await operations.GetHeadCommitAsync(sandbox, ct);
    }

    private async Task RebaseAndPushAsync(ISandbox sandbox, RepoConnection repo, string branch, string refused, int left, CancellationToken ct)
    {
        for (; ; left--)
        {
            await git.RunAsync(sandbox, $"Fetching '{branch}' after the push was refused ({refused})", ["fetch", "origin", branch], ct, repo);
            await git.RunAsync(sandbox, "Rebasing the PoC commit onto the new head", ["rebase", "FETCH_HEAD"], ct, repo);
            try
            {
                await pusher.PushPlainAsync(sandbox, branch, GitStepCredentials.Helper, credentials.For(repo), ct);
                return;
            }
            catch (InvalidOperationException again) when (Refused(again) && left > 1)
            {
                refused = again.Message;
            }
        }
    }

    private static bool Refused(InvalidOperationException ex) => ex.Message.StartsWith("git push failed", StringComparison.Ordinal);

    /// <summary>2026-12-01-ebf3a: a new PoC branch whose folder already matched the default branch — pushed as it was cut,
    /// so the build finds its ref; answers its head.</summary>
    public async Task<string> PushBranchAsync(ISandbox sandbox, RepoConnection repo, string branch, CancellationToken ct)
    {
        await pusher.PushPlainAsync(sandbox, branch, GitStepCredentials.Helper, credentials.For(repo), ct);
        return await operations.GetHeadCommitAsync(sandbox, ct);
    }
}
