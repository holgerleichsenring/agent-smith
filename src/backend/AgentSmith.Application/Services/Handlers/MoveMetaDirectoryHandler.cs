using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-30-de1eb: init's first step after the checkout — re-running init is the migration from the retired
/// methodology directory. Every repository is read before any is moved, so a repository carrying both directories
/// fails the run with nothing written; one carrying only the retired directory gets the move as its own commit, which
/// the init commit pushes with the rest. One carrying the current directory, or neither, is left as it is.
/// </summary>
public sealed class MoveMetaDirectoryHandler(
    MetaDirectoryMove move, SandboxTargets sandboxTargets, ILogger<MoveMetaDirectoryHandler> logger)
    : ICommandHandler<MoveMetaDirectoryContext>
{
    public async Task<CommandResult> ExecuteAsync(MoveMetaDirectoryContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var states = new List<(RepoConnection Repo, ISandbox Sandbox, MetaRootPresence Presence)>();
        foreach (var (repo, sandbox) in Sandboxes(context.Pipeline))
            states.Add((repo, sandbox, await move.ReadAsync(sandbox, cancellationToken)));
        if (states.FirstOrDefault(s => s.Presence == MetaRootPresence.Both) is { Repo: not null } both)
            return CommandResult.Fail(MetaRootTexts.Both(both.Repo.Name));
        var moved = new List<string>();
        foreach (var (repo, sandbox, _) in states.Where(s => s.Presence == MetaRootPresence.RetiredOnly))
        {
            await move.MoveAsync(sandbox, cancellationToken);
            logger.LogInformation("{Repo}: moved {From}/ to {To}/ in its own commit",
                repo.Name, ProjectMetaPaths.RetiredRoot, ProjectMetaPaths.Root);
            moved.Add(repo.Name);
        }
        return CommandResult.Ok(moved.Count == 0
            ? $"No repository carries {ProjectMetaPaths.RetiredRoot}/ — nothing to move."
            : $"Moved {ProjectMetaPaths.RetiredRoot}/ to {ProjectMetaPaths.Root}/ in [{string.Join(", ", moved)}].");
    }

    // One move per repository, in the tree init commits from — every key of a repository shares that tree.
    private IEnumerable<(RepoConnection Repo, ISandbox Sandbox)> Sandboxes(PipelineContext pipeline)
    {
        var repos = pipeline.TryGet<IReadOnlyList<RepoConnection>>(ContextKeys.Repos, out var r) && r is not null ? r : [];
        foreach (var repo in repos)
        {
            var matches = sandboxTargets.SandboxesForRepo(pipeline, repo);
            if (matches.Count == 0) logger.LogWarning("{Repo}: no sandbox — its methodology directory is not read", repo.Name);
            else yield return (repo, matches[0].Value);
        }
    }
}
