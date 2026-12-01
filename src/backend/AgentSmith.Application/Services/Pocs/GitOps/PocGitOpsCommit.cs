using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: commits a PoC's planned deployment (2026-12-01-f674: its one file, and its old folder deleted) straight
/// onto the GitOps repo's default branch (2026-12-01-d644a: planned from a sparse clone and committed with a plain push,
/// rebased over another commit up to pocs.gitops.commit_attempts pushes — no host API), then — and only then — records the
/// desired state and the seal fingerprint on the row. A file that already holds the render commits nothing and only
/// records, so a retried run ends the same. A sealed document an unchanged seal keeps but the branch lost clears the
/// fingerprint and fails naming it, so the retry seals again. poc-deploy publishes PocDeployedEvent on every good end;
/// 2026-11-23-c81ed: a lifecycle act publishes PocActedEvent instead. 2026-11-30-c7d6: a render that placed no variables checksum is said, and
/// ContextKeys.PocChecksumPlaced tells the follow.
/// </summary>
public sealed class PocGitOpsCommit(
    IPocGitOpsCheckout checkout, PocGitOpsPlanner planner, IPocGitOpsStore store, PocDeployedPublisher deployed, PocActedPublisher acted)
{
    public async Task<CommandResult> RunAsync(PocGitOpsJob job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        var target = job.Input.Target;
        await using var tree = await checkout.OpenAsync(job.Repo, target, [PocTemplateRead.Pattern(target), .. job.Paths.Patterns()], ct);
        var (plan, skipped, placed, refused) = await planner.PlanAsync(tree, job.Input, job.Paths, job.Bounds.MaxFolderFiles, ct);
        if (plan is null) return CommandResult.Fail($"The deployment file of '{job.Poc.Name}' was not rendered: {refused}.");
        if (await LostAsync(job, plan) is { } lost) return CommandResult.Fail(lost);
        var sha = plan.IsEmpty ? null
            : await tree.CommitAsync(plan.Changes, $"poc {job.Poc.Name}: revision {job.Desired.Revision}", PocTargetRepos.PushAs(job.Repo, target),
                job.Bounds.CommitAttempts, ct); // 2026-12-01-d644b: pushed with the target's GitOps push token
        await store.RecordDeployedAsync(job.Poc.PocId, job.Desired, job.Input.Seal.SealFingerprint, ct);
        if (sha is not null) job.Pipeline.Set(ContextKeys.PocCommitSha, sha);
        job.Pipeline.Set(ContextKeys.PocChecksumPlaced, placed);
        await PublishAsync(job, sha, ct);
        return CommandResult.Ok(Said(job, plan, sha, skipped) + (placed ? string.Empty : NoChecksum));
    }

    private async Task PublishAsync(PocGitOpsJob job, string? sha, CancellationToken ct)
    {
        if (!job.FromAct) await deployed.PublishAsync(job.Pipeline, job.Poc.PocId, job.Desired, sha, job.Actor, ct);
        else if (job.Pipeline.TryGet<string>(ContextKeys.PocAct, out var act) && act is not null)
            await acted.PublishAsync(job.Pipeline, job.Poc.PocId, act, job.Desired.Revision, sha, job.Actor, ct);
    }

    private async Task<string?> LostAsync(PocGitOpsJob job, PocDeployChanges plan)
    {
        if (plan.Missing.Count == 0) return null;
        await store.ClearSealFingerprintAsync(job.Poc.PocId, CancellationToken.None);
        return $"{job.Paths.File} holds no sealed {plan.Missing[0]} although the seal is unchanged (a template edit that moves "
            + $"{PocPlaceholders.SealedVariables} or switches between it and {PocSecretNames.Secrets} does this once); the seal "
            + $"fingerprint of '{job.Poc.Name}' is cleared, so a retry seals it again.";
    }

    /// <summary>2026-11-30-c7d6: said when the render placed no variables checksum.</summary>
    private const string NoChecksum = " Variable changes do not restart the pods: the template carries no {variables_checksum}.";

    private static string Said(PocGitOpsJob job, PocDeployChanges plan, string? sha, IReadOnlyList<string> skipped)
    {
        var done = sha is null
            ? $"the file {job.Paths.File} already holds revision {job.Desired.Revision} of '{job.Poc.Name}'; nothing was committed"
            : $"revision {job.Desired.Revision} of '{job.Poc.Name}' is commit {sha} in {job.Repo.Name}:{job.Paths.File} "
              + $"({plan.Changes.Count(c => !c.Delete)} written, {plan.Changes.Count(c => c.Delete)} deleted)";
        var notes = skipped.Count == 0 ? string.Empty : $" The app template's {string.Join(", ", skipped)} is not YAML and was skipped.";
        return $"{char.ToUpperInvariant(done[0])}{done[1..]}, {job.Desired.Replicas} replica(s).{notes}";
    }
}
