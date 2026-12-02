using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81ed: the GitOps commit of a delete — renders nothing and removes the PoC in one commit. 2026-12-01-f674: its
/// one file, and its old folder of the folder-per-PoC model (<see cref="PocDeployRemovalPlan"/>); the operator's
/// app-of-apps then drops what the file held and prunes it. Once the commit landed, or nothing was left, the row's
/// Revision, ImageDigest and seal fingerprint are nulled, so a pending or failed follow can never re-render the file.
/// 2026-12-02-765fb: the source branch stays (poc-remove's PocRemove step deletes it), and a remove publishes no acted
/// event — its run deletes the PoC's audit with its row. 2026-12-01-d644a: planned from a sparse
/// clone of the GitOps repo and committed with a plain push (rebased over another commit), no host API; nothing left to
/// remove commits nothing and sets no PocCommitSha, so the follow skips Argo CD (7adec).
/// </summary>
public sealed class PocGitOpsDelete(IPocGitOpsCheckout checkout, PocDeployRemovalPlan planner, IPocGitOpsStore store, PocActedPublisher acted)
{
    public async Task<CommandResult> RunAsync(PocGitOpsDeleteJob job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        await using var tree = await checkout.OpenAsync(job.Repo, job.Target, job.Paths.Patterns(), ct);
        var (plan, refused, kept) = await planner.PlanAsync(tree, job.Paths, job.Bounds.MaxFolderFiles, ct);
        if (plan is null) return CommandResult.Fail($"The deployment file of '{job.Poc.Name}' was not removed: {refused}.");
        var sha = plan.IsEmpty ? null
            : await tree.CommitAsync(plan.Changes, $"poc {job.Poc.Name}: delete", PocTargetRepos.PushAs(job.Repo, job.Target), job.Bounds.CommitAttempts, ct);
        await store.RecordAbsentAsync(job.Poc.PocId, ct);
        if (sha is not null) job.Pipeline.Set(ContextKeys.PocCommitSha, sha);
        var act = job.Pipeline.TryGet<string>(ContextKeys.PocAct, out var carried) && carried is not null ? carried : PocActKinds.Delete;
        if (act != PocActKinds.Remove) await acted.PublishAsync(job.Pipeline, job.Poc.PocId, act, null, sha, job.Actor, ct);
        var said = sha is null
            ? $"The deployment file {job.Paths.File} of '{job.Poc.Name}' is already gone; nothing was committed."
            : $"The deployment file {job.Paths.File} of '{job.Poc.Name}' is removed in commit {sha} ({plan.Changes.Count} file(s) deleted); "
              + "Argo CD prunes the PoC once the app-of-apps drops it.";
        return CommandResult.Ok(kept is null ? said : $"{said} {kept}");
    }
}
