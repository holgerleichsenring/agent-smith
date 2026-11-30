using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-30-de1eb: commits and pushes one repository's init branch, and says whether there is a pull request to open.
/// The branch is compared with its base in git, so a resumed run sees what an earlier attempt committed: a branch ahead
/// of its base — init's move of the methodology directory — is pushed and gets its pull request even when only the run
/// record or nothing is staged. A branch level with its base keeps the rule it had: a record-only or empty stage opens
/// nothing (p0322c).
/// </summary>
public sealed class InitBranchCommit(SandboxGitOperations gitOps, ILogger<InitBranchCommit> logger)
{
    private const string CommitMessage = "chore: initialize " + Contracts.Services.ProjectMetaPaths.Root + "/ directory";

    /// <summary>Null when there is nothing to open a pull request for; otherwise whether the branch carries the move.</summary>
    public async Task<InitBranchCommitted?> CommitAsync(
        ISandbox sandbox, string branch, BranchName? target, RepoConnection repo, CancellationToken ct)
    {
        await gitOps.StageAllAsync(sandbox, ct);
        var staged = await gitOps.GetStagedFileNamesAsync(sandbox, ct);
        var ahead = await AheadAsync(sandbox, target is null ? "origin/HEAD" : $"origin/{target.Value}", repo, ct);
        var committed = new InitBranchCommitted(ahead.Contains(MetaDirectoryMove.CommitSubject, StringComparer.Ordinal));
        if (ahead.Count == 0)
        {
            if (staged.Count > 0 && staged.All(RunRecordPaths.IsUnderRunsDir))
            {
                logger.LogInformation("{Repo}: staged diff is run-record only, skipping PR", repo.Name);
                return null;
            }
            await gitOps.CommitAndPushStagedAsync(sandbox, branch, CommitMessage, repo, ct); // throws when empty
            return committed;
        }
        if (staged.Count > 0) await gitOps.CommitAndPushStagedAsync(sandbox, branch, CommitMessage, repo, ct);
        else await gitOps.PushCommittedAsync(sandbox, branch, repo, ct);
        logger.LogInformation("{Repo}: branch is {Ahead} commit(s) ahead of its base, pushed", repo.Name, ahead.Count + (staged.Count > 0 ? 1 : 0));
        return committed;
    }

    // A base git cannot resolve (no origin/HEAD, a rung gone from the remote) must not hide the move: HEAD then answers.
    private async Task<IReadOnlyList<string>> AheadAsync(ISandbox sandbox, string baseRef, RepoConnection repo, CancellationToken ct)
    {
        if (await gitOps.SubjectsAsync(sandbox, $"{baseRef}..HEAD", ct) is { } ahead) return ahead;
        logger.LogWarning("{Repo}: {Base} is unreadable; only HEAD's own commit is compared with the move", repo.Name, baseRef);
        var head = await gitOps.SubjectsAsync(sandbox, "-1", ct) ?? [];
        return [.. head.Where(subject => subject == MetaDirectoryMove.CommitSubject)];
    }
}
