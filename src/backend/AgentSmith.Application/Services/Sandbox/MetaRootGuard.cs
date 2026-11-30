using AgentSmith.Application.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Sandbox;

/// <summary>
/// 2026-11-30-de1eb: a write onto a repository's branch outside a run — filing and amending a ticket's approved set —
/// asks the same host listing a run's preflight asks, so it never creates the current methodology directory beside the
/// retired one. A repository the host cannot list is not refused here; the run that claims the ticket asks again.
/// </summary>
public sealed class MetaRootGuard(ISandboxLanguageResolver contexts, ILogger<MetaRootGuard> logger)
{
    /// <summary>The refusal for the first of <paramref name="repos"/> still on the retired directory, or null.</summary>
    public async Task<string?> RefusalAsync(IEnumerable<RepoConnection> repos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repos);
        foreach (var repo in repos)
        {
            var presence = await PresenceAsync(repo, cancellationToken);
            if (MetaRootTexts.For(presence, repo.Name) is { } refusal)
                return presence == MetaRootPresence.RetiredOnly ? $"repo '{repo.Name}': {refusal}" : refusal;
        }
        return null;
    }

    private async Task<MetaRootPresence> PresenceAsync(RepoConnection repo, CancellationToken ct)
    {
        try
        {
            return (await contexts.ListContextsAsync(repo, ContextReadBranches.None, ct)).Presence;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "{Repo}: the host listing failed; the write is not refused on it", repo.Name);
            return MetaRootPresence.Current;
        }
    }
}
