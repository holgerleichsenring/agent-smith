using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Commit;

/// <summary>
/// 2026-12-01-ebf3a: deletes a deleted PoC's source branch, so a later PoC of the same name in the same project starts
/// clean. It never fails the delete run — the deploy folder is already gone: an absent branch, a host that deletes no
/// branches, a refusal (a protected branch, a tip that moved since codeably's last commit) or an error is said, and the
/// branch stays.
/// </summary>
public sealed class PocSourceBranchDelete(ISourceProviderFactory sources, ILogger<PocSourceBranchDelete> logger)
{
    public async Task<string> DeleteAsync(RepoConnection repo, string branch, string? tip, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);
        try
        {
            var provider = sources.Create(repo);
            if (provider is not IWorkBranchCleanup host)
                return $"Its source branch {branch} stays: a {repo.Type} repository's branches are not deleted by codeably.";
            if (!await provider.BranchExistsAsync(new BranchName(branch), ct))
                return $"Its source branch {branch} is already gone.";
            return await host.DeleteBranchAsync(new WorkBranchTip(branch, tip ?? string.Empty), ct)
                ? $"Its source branch {branch} is deleted in {repo.Name}."
                : $"Its source branch {branch} stays: {repo.Name} refused the delete (protected, or moved since codeably's last commit).";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The source branch {Branch} of {Repo} was not deleted", branch, repo.Name);
            return $"Its source branch {branch} stays: {ex.Message}";
        }
    }
}
