using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-23-c81eb: the GitOps commit of a PoC run — gathers the desired state (an act's, or poc-deploy's built
/// revision with one replica), the seal (a render without one is refused: SealPocVariables runs first in every chain that
/// renders) and the render input, and hands them to <see cref="PocGitOpsCommit"/>, which renders
/// the PoC's file &lt;deploy_root&gt;/&lt;name&gt;.yaml from the app template and commits it (2026-12-01-f674; it was a folder). The run holds the PoC's run gate, so no other
/// run of it writes meanwhile.
/// <para>2026-11-23-c81ed: a delete (ContextKeys.PocRolloutAbsent) renders nothing and needs no seal: it goes to
/// <see cref="PocGitOpsDelete"/>, which removes the PoC's file (and its old folder).</para>
/// <para>2026-12-01-ebf3a: commits to the target's GitOps repo (<see cref="PocTargetRepos"/>), no longer the project's first
/// repo; a delete then deletes the PoC's source branch (<see cref="PocSourceBranchDelete"/>), never failing on it.</para>
/// </summary>
public sealed class GitOpsCommitHandler(
    IPocGitOpsStore store, PocsConfigSource config, PocDesiredStates desired, PocRenderInputs inputs, PocGitOpsCommit commit,
    PocGitOpsDelete delete, PocTargetRepos repos, PocSourceBranchDelete branches, ILogger<GitOpsCommitHandler> logger)
    : ICommandHandler<GitOpsCommitContext>
{
    public async Task<CommandResult> ExecuteAsync(GitOpsCommitContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Pipeline.TryGet<string>(ContextKeys.PocActSettled, out var settled) && !string.IsNullOrEmpty(settled))
            return CommandResult.Ok($"Nothing to commit: {settled}."); // 2026-11-23-c81ee
        if (context.Seeds.PocId is not { } pocId || await store.ReadAsync(pocId, cancellationToken) is not { } poc)
            return CommandResult.Fail("A PoC run's GitOps commit needs the PoC it was seeded with; none was found.");
        var all = config.All();
        var pocs = all.Pocs;
        if (pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return CommandResult.Fail($"'{poc.Name}' names the target '{poc.Target}', which pocs.targets no longer holds.");
        var (repo, noRepo) = repos.GitOps(all, target); // 2026-12-01-ebf3a
        if (repo is null) return CommandResult.Fail($"The manifests of '{poc.Name}' are not committed: {noRepo}.");
        if (context.Pipeline.TryGet<bool>(ContextKeys.PocRolloutAbsent, out var absent) && absent)
            return await RemoveAsync(context, poc, (all, target), repo, cancellationToken);
        if (poc.IsGone) return CommandResult.Fail($"'{poc.Name}' is {(poc.State == PocStates.Deleted ? "deleted" : "being deleted")}; nothing is rendered into its deployment file.");
        if (!context.Pipeline.TryGet<PocSealResult>(ContextKeys.PocSeal, out var seal) || seal is null)
            return CommandResult.Fail($"The manifests of '{poc.Name}' are not rendered: the seal step did not run (SealPocVariables comes first).");
        var (state, fromAct, unresolved, note) = await desired.ResolveAsync(context.Pipeline, poc, context.Seeds, cancellationToken);
        if (state is null) return CommandResult.Fail(unresolved!);
        var result = await CommitAsync(context, poc, (state, fromAct), target, seal, repo, pocs.Gitops, cancellationToken);
        return note is not null && result.IsSuccess ? CommandResult.Ok(note + result.Message) : result; // 2026-11-23-c81ee
    }

    // 2026-12-01-ebf3a: the deployment removed, then the PoC's source branch — which never fails the run.
    private async Task<CommandResult> RemoveAsync(
        GitOpsCommitContext context, PocGitOpsSubject poc, (AgentSmithConfig All, PocTargetConfig Target) at, RepoConnection repo,
        CancellationToken ct)
    {
        var removed = await DeleteAsync(context, poc, repo, at.Target, at.All.Pocs.Gitops, ct);
        if (!removed.IsSuccess) return removed;
        var (source, unresolved) = repos.Source(at.All, at.Target);
        var branch = source is null ? $"Its source branch {poc.Branch} stays: {unresolved}."
            : await branches.DeleteAsync(source, poc.Branch, poc.SourceSha, ct);
        return CommandResult.Ok($"{removed.Message} {branch}");
    }

    private async Task<CommandResult> DeleteAsync(
        GitOpsCommitContext context, PocGitOpsSubject poc, RepoConnection repo, PocTargetConfig target, PocGitOpsConfig bounds, CancellationToken ct)
    {
        try
        {
            return await delete.RunAsync(new PocGitOpsDeleteJob(context.Pipeline, poc, repo, PocDeployPaths.Of(target, poc.Name), bounds,
                context.Seeds.Actor, target), ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or MissingCredentialException) // d644b: a push token with no value
        {
            logger.LogWarning(ex, "The delete commit of PoC {PocId} failed", poc.PocId);
            return CommandResult.Fail($"The deployment file of '{poc.Name}' was not removed: {ex.Message}");
        }
    }

    private async Task<CommandResult> CommitAsync(
        GitOpsCommitContext context, PocGitOpsSubject poc, (PocDesiredState State, bool FromAct) desiredState, PocTargetConfig target,
        PocSealResult seal, RepoConnection repo, PocGitOpsConfig bounds, CancellationToken ct)
    {
        try
        {
            var (input, refused) = await inputs.BuildAsync(poc, desiredState.State, target, seal, ct);
            if (input is null) return CommandResult.Fail(refused!);
            return await commit.RunAsync(new PocGitOpsJob(context.Pipeline, poc, desiredState.State, desiredState.FromAct, input, repo,
                PocDeployPaths.Of(target, poc.Name), bounds, context.Seeds.Actor), ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or MissingCredentialException) // d644b: a push token with no value
        {
            logger.LogWarning(ex, "The GitOps commit of PoC {PocId} failed", poc.PocId);
            return CommandResult.Fail($"Revision {desiredState.State.Revision} of '{poc.Name}' was not committed: {ex.Message}");
        }
    }
}
