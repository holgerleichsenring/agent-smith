using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-23-c81ec: the last step of a PoC run — follows the rollout the GitOps commit started on the target's Argo CD
/// (<see cref="PocRolloutWatch"/>) until the live Deployment carries this render and Argo reports it Synced and Healthy,
/// or it fails, or its budget (<see cref="PocRolloutDeadline"/>) ends; then <see cref="PocRolloutRecord"/> writes the
/// revision's rollout state and the PoC state. 2026-12-02-d5ff: Argo CD is optional — a target whose argo is not
/// connected (no url or no token_secret), and a follow Argo CD refuses (401/403, no usable token), end through
/// <see cref="PocNotFollowedRecord"/>: deployed, not failed; refused is said as a warning. A refused delete of the deployment
/// still fails (2026-12-01-7adec); 2026-12-02-7754: a refused remove goes on to delete the PoC, its prune not confirmed. Any
/// other Argo CD error fails the run and records nothing: a retry reads again.
/// </summary>
public sealed class PocRolloutFollowHandler(
    IPocGitOpsStore pocs, IPocRolloutStore store, PocsConfigSource config, IArgoCdClientFactory argos, PocRolloutExpectation expectation,
    PocRolloutDeadline deadlines, PocRolloutWatch watch, PocRolloutRecord record, PocNotFollowedRecord notFollowed,
    ILogger<PocRolloutFollowHandler> logger)
    : ICommandHandler<PocRolloutFollowContext>
{
    private const string NotSet = PocArgoConfig.Key + " is not set";
    private const string NoToken = PocArgoConfig.Key + ".token_secret is empty";

    public async Task<CommandResult> ExecuteAsync(PocRolloutFollowContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Pipeline.TryGet<string>(ContextKeys.PocActSettled, out var settled) && !string.IsNullOrEmpty(settled))
            return CommandResult.Ok($"Nothing to follow: {settled}."); // 2026-11-23-c81ee
        if (context.Seeds.PocId is not { } pocId || await pocs.ReadAsync(pocId, cancellationToken) is not { } poc)
            return CommandResult.Fail("A PoC run's rollout follow needs the PoC it was seeded with; none was found.");
        var all = config.Current();
        if (all.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return CommandResult.Fail($"'{poc.Name}' names the target '{poc.Target}', which pocs.targets no longer holds.");
        var (expected, refused) = expectation.Of(context.Pipeline, poc, target);
        if (expected is null) return CommandResult.Fail($"The rollout of '{poc.Name}' cannot be followed: {refused}.");
        // 2026-12-01-7adec: a delete whose GitOps step found the file already gone committed nothing — no sha — so the
        // app-of-apps holds nothing of the PoC for Argo CD to prune; the delete ends here without reading Argo CD.
        var committed = context.Pipeline.TryGet<string>(ContextKeys.PocCommitSha, out var sha) && !string.IsNullOrEmpty(sha);
        if (expected.Absent && !committed) return await record.NothingToPruneAsync(poc.PocId, poc.Name, ActOf(context), cancellationToken);
        if (!expected.Absent && committed) await store.RecordCommitAsync(poc.PocId, poc.Revision!.Value, sha!, cancellationToken);
        return await FollowOrNotAsync(context, poc, target, all, expected, cancellationToken);
    }

    private async Task<CommandResult> FollowOrNotAsync(
        PocRolloutFollowContext context, PocGitOpsSubject poc, PocTargetConfig target, PocsConfig all, PocRolloutExpected expected,
        CancellationToken ct)
    {
        var budget = await deadlines.OfAsync(context.Pipeline, all, ct);
        var act = ActOf(context); // 2026-11-23-c81ed
        var end = new PocNotFollowed(poc.PocId, poc.Name, poc.Revision ?? 0, target.HostOf(poc.Address), poc.ReadinessPath, expected, act,
            PocRolloutStates.Unfollowed, target.Argo is null ? NotSet : NoToken);
        if (target.Argo is not { IsConnected: true } argo) return await notFollowed.EndAsync(context.Pipeline, end, all.Rollout, budget, ct);
        try
        {
            var (reading, _) = await watch.WatchAsync(context.Pipeline, argos.Create(argo), expected, budget, all.Rollout.PollSeconds, ct);
            return await record.EndAsync(new PocRolloutEnd(poc.PocId, poc.Name, poc.Revision ?? 0, end.Host, expected, reading, budget, act), ct);
        }
        // 2026-12-02-7754: Delete PoC's deletion commit is done, so a refusal lets it go on — the prune is not confirmed.
        catch (ArgoCdException ex) when (ex.IsRefusal && (!expected.Absent || act == PocActKinds.Remove))
        {
            logger.LogWarning(ex, "The rollout follow of PoC {PocId} was refused by Argo CD; it ends not followed", poc.PocId);
            return await notFollowed.EndAsync(context.Pipeline, end with { RolloutState = PocRolloutStates.Refused, Why = ex.Message }, all.Rollout, budget, ct);
        }
        catch (ArgoCdException ex)
        {
            logger.LogWarning(ex, "The rollout follow of PoC {PocId} was refused by Argo CD", poc.PocId);
            return CommandResult.Fail($"The rollout of '{poc.Name}' could not be followed: {ex.Message}. Nothing was recorded; a retry reads again.");
        }
    }

    private static string? ActOf(PocRolloutFollowContext context) =>
        context.Pipeline.TryGet<string>(ContextKeys.PocAct, out var carried) ? carried : null;
}
