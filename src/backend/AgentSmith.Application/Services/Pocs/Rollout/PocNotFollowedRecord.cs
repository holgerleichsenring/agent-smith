using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.Rollout;

/// <summary>
/// 2026-12-02-d5ff: how a follow without Argo CD ends — never a failure. The deployment commit is done, so the PoC takes
/// the state it asked for (ready, or stopped for 0 replicas); poc-deploy and rollback write the revision's rollout state
/// unfollowed (Argo CD not connected) or refused (Argo CD refused, a warning); stop, start and apply leave it, as a settled
/// act does. A ready PoC's address is checked first (<see cref="PocAddressWatch"/>), and the outcome is written once,
/// with the address that answered (a stop clears it). A delete without Argo CD ends the deployment (2026-11-30-c7d6;
/// 2026-12-02-765fb: undeployed, and nothing for a remove, through <see cref="PocRolloutRecord"/>).
/// </summary>
public sealed class PocNotFollowedRecord(IPocRolloutStore store, PocAddressWatch address, PocRolloutRecord record, TimeProvider clock)
{
    public async Task<CommandResult> EndAsync(
        PipelineContext pipeline, PocNotFollowed end, PocRolloutConfig rollout, PocRolloutBudget budget, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(end);
        if (end.Expected.Absent) return await DeletedAsync(end, ct);
        var ready = end.Expected.Replicas > 0;
        var check = ready && end.Host is { } host ? await address.WatchAsync(pipeline, host, end.ReadinessPath, rollout, budget, ct) : null;
        var state = ready ? PocStates.Ready : PocStates.Stopped;
        var written = end.Act is null || end.Act == PocActKinds.Rollback ? end.RolloutState : null;
        await store.RecordOutcomeAsync(new PocRolloutOutcome(end.PocId, end.Revision, written, clock.GetUtcNow(), state)
        {
            LiveUrl = check?.LiveUrl, WritesLiveUrl = true,
        }, ct);
        return CommandResult.Ok(Sentence(end, state, check));
    }

    private async Task<CommandResult> DeletedAsync(PocNotFollowed end, CancellationToken ct)
    {
        var said = await record.UndeployAsync(end.PocId, end.Act, ct);
        var argo = end.RolloutState == PocRolloutStates.Refused // 2026-12-02-7754: a remove goes on after a refusal
            ? $"Argo CD refused to show the prune ({end.Why}), so it is not confirmed"
            : $"the rollout is not followed: {end.Why}";
        return CommandResult.Ok($"The deployment file of '{end.Name}' is removed; {argo}. {said}");
    }

    private static string Sentence(PocNotFollowed end, string state, PocAddressCheck? check)
    {
        var what = end.Act is null ? $"Revision {end.Revision} of '{end.Name}'" : $"The {end.Act} of '{end.Name}'";
        var argo = end.RolloutState == PocRolloutStates.Refused
            ? $"Argo CD refused to show the rollout: {end.Why}"
            : $"Argo CD is not connected ({end.Why})";
        var seen = check is null ? string.Empty : $" {check.Sentence}.";
        var maybe = end.RolloutState == PocRolloutStates.Refused && check is { Confirmed: null }
            ? " It may not be running: fix the token or the root application in Argo CD, then retry." : string.Empty;
        return $"{what} is committed to the GitOps repo; {argo}, so codeably does not follow the rollout.{seen} The PoC is {state} as "
            + $"committed.{maybe}";
    }

}
