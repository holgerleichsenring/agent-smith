using AgentSmith.Application.Services.Deployment;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81ed: the GitOps commit of a delete — renders nothing and removes the PoC in one commit (re-planned from
/// the new head when another commit landed first). 2026-12-01-f674: its one file, and its old folder of the
/// folder-per-PoC model (<see cref="PocDeployRemovalPlan"/>); the operator's app-of-apps then drops what the file held and
/// prunes it. Once the commit landed, or nothing was left, the row's Revision, ImageDigest and seal fingerprint are
/// nulled, so a pending or failed follow can never re-render the file. 2026-12-01-ebf3a: the GitOps commit step then
/// deletes the PoC's source branch.
/// </summary>
public sealed class PocGitOpsDelete(ISourceProviderFactory sources, PocDeployRemovalPlan planner, GitOpsDelivery delivery, IPocGitOpsStore store, PocActedPublisher acted)
{
    public async Task<CommandResult> RunAsync(PocGitOpsDeleteJob job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        var provider = sources.Create(job.Repo);
        var branch = await provider.GetDefaultBranchAsync(ct);
        var (plan, refused, kept) = await planner.PlanAsync(provider, branch, job.Paths, job.Bounds.MaxFolderFiles, ct);
        if (plan is null) return CommandResult.Fail($"The deployment file of '{job.Poc.Name}' was not removed: {refused}.");
        string? sha = null;
        if (!plan.IsEmpty)
        {
            var (committed, commitSha, sentence) = await delivery.CommitAsync(Order(job, plan), next => ReplanAsync(job, provider, branch, next),
                job.Bounds.CommitAttempts, ct);
            if (!committed) return CommandResult.Fail($"The deployment file of '{job.Poc.Name}' was not removed: {sentence}.");
            sha = commitSha;
        }
        await store.RecordAbsentAsync(job.Poc.PocId, ct);
        if (sha is not null) job.Pipeline.Set(ContextKeys.PocCommitSha, sha);
        await acted.PublishAsync(job.Pipeline, job.Poc.PocId, PocActKinds.Delete, null, sha, job.Actor, ct);
        var said = sha is null
            ? $"The deployment file {job.Paths.File} of '{job.Poc.Name}' is already gone; nothing was committed."
            : $"The deployment file {job.Paths.File} of '{job.Poc.Name}' is removed in commit {sha} ({plan.Changes.Count} file(s) deleted); "
              + "Argo CD prunes the PoC once the app-of-apps drops it.";
        return CommandResult.Ok(kept is null ? said : $"{said} {kept}");
    }

    private async Task<GitOpsCommitOrder?> ReplanAsync(PocGitOpsDeleteJob job, ISourceProvider provider, BranchName branch, CancellationToken ct)
    {
        var (plan, refused, _) = await planner.PlanAsync(provider, branch, job.Paths, job.Bounds.MaxFolderFiles, ct);
        if (plan is null) throw new InvalidOperationException($"the re-plan at the new head failed: {refused}");
        return plan.IsEmpty ? null : Order(job, plan);
    }

    private static GitOpsCommitOrder Order(PocGitOpsDeleteJob job, PocDeployChanges plan) =>
        new(job.Repo, plan.Changes, $"poc {job.Poc.Name}: delete");
}
