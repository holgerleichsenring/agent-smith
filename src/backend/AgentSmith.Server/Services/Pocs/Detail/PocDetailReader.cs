using AgentSmith.Contracts.Models.Configuration;
using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Acts;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Acts;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Detail;

/// <summary>
/// 2026-11-23-c81ed: a PoC's detail page and its revisions. The routes already admitted the caller to the PoC (2026-12-01-9351b: PocRouteAccess);
/// which acts are offered is <see cref="PocActPlan"/>'s table for the row, and none for a caller who may not act on it
/// (<see cref="PocActAccess"/>). A revision may be rolled back to when the plan would admit that rollback.
/// </summary>
internal sealed class PocDetailReader(
    PocRepository pocs, PocAuditRepository audit, PocActAccess access, PocActPlan plan, TicketProjects projects,
    Lifetime.PocExpiry expiry, Lifetime.PocLifetimeViews lifetimes, PocRunGate gate, PocLifetimeRunRepository runs,
    Revisions.PocRetryRule retry, PocActHistory history, Revisions.PocScanFactsReader scans)
{
    public async Task<PocDetailAnswer?> ReadAsync(ClaimsPrincipal user, long pocId, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc) return null;
        var config = projects.Config().Pocs;
        var host = config.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))
            ?.HostOf(poc.Address); // 2026-12-01-b518d
        var subject = expiry.Subject(poc);
        var mayAct = access.MayAct(user, poc);
        var mayManage = access.MayManage(user, poc); // 2026-12-01-9351b
        var entries = await audit.ListAsync(poc.Id, ct);
        var last = poc.LastRunId is { } runId && (await runs.RunsAsync([runId], ct)).TryGetValue(runId, out var run) ? run : null;
        var running = (await pocs.RunningRolloutsAsync([poc.Id], ct)).GetValueOrDefault(poc.Id); // 2026-12-02-d5ff
        var liveRunId = await gate.LiveRunAsync(poc, ct);
        var caller = SpecDialog.SpecDialogOwnership.PrincipalOf(user);
        return new PocDetailAnswer(poc.Id, poc.Name, poc.Project, poc.Target, host,
            poc.State == PocStates.Ready ? PocRunningRollout.UrlOf(host, running) : null, PocStates.Shown(poc.State, last, running),
            poc.OwnerName, poc.LastRunId,
            new PocDesiredView(poc.Replicas, poc.Revision, poc.ImageDigest, poc.ReadinessPath), subject.IsDeletePending, mayAct,
            Acts(subject, mayAct, mayManage), config.ReadinessPathMaxChars,
            [.. entries.Select(PocAuditView.Of)])
        {
            Lifetime = lifetimes.Of(user, poc, config), LiveRunId = liveRunId, // 2026-12-01-7cfbc
            LastFailure = Models.PocLastFailureView.Map(last), // 2026-12-01-b518b
            ImageVersion = poc.ImageSetId, // 2026-12-01-b518c
            Title = poc.Title, Address = poc.Address, // 2026-12-01-b518d
            Makers = Makers.PocMakersView.Of(poc, mayManage, access.IsAdmin(user), caller), // 9351b
            RetryRevision = mayAct && PocStates.IsLive(poc.State) && !subject.IsDeletePending ? await RetryAsync(poc, last, ct) : null,
            MayTransfer = access.IsAdmin(user), // 2026-12-01-bfd2a
            Transfers = PocTransferView.Of(entries, caller),
            ActRuns = await history.OfAsync(poc, entries, liveRunId, caller, ct), // 2026-12-02-8d8d
        };
    }

    // 2026-12-01-7adeb: the latest revision, when the retry rule admits it — the same rule the retry route reads.
    private async Task<int?> RetryAsync(Poc poc, PocLastRun? last, CancellationToken ct)
    {
        if (last is not { HasFailed: true } || await pocs.RevisionsAsync(poc.Id, ct) is not [var latest, ..]) return null;
        return await retry.WhyNotAsync(poc, latest, latest.Number, last, ct) is null ? latest.Number : null;
    }

    public async Task<PocRevisionsAnswer?> RevisionsAsync(ClaimsPrincipal user, long pocId, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc) return null;
        var subject = expiry.Subject(poc);
        var mayAct = access.MayAct(user, poc);
        var max = projects.Config().Pocs.ReadinessPathMaxChars;
        var rows = await pocs.RevisionsAsync(poc.Id, ct);
        var facts = await scans.OfAsync(rows, ct); // 2026-12-02-765fe
        var changes = PocRevisionChanges.Of(rows); // 2026-12-02-29a3b
        return new PocRevisionsAnswer([.. rows.Select(r => new PocRevisionRow(
            r.Number, r.State, r.Digest, r.RolloutState, r.RolloutAtTicks is { } at ? new DateTimeOffset(at, TimeSpan.Zero) : null,
            r.RunId, r.CommitSha, mayAct && MayRollBack(subject, r, max), r.Number == poc.Revision, r.CreatedAt, r.BlockedStage)
            {
                LiveUrl = r.LiveUrl, Scans = facts[r.Number],
                By = ByOf(poc, r.Actor), ChangedFiles = changes[r.Number].ChangedFiles, FirstImport = changes[r.Number].FirstImport,
            })]);
    }

    /// <summary>2026-12-02-29a3b: who imported a revision, by the name the PoC knows them by; a principal it no longer knows
    /// (a former co-maker, the owner before a transfer) shows as stored.</summary>
    internal static string ByOf(Poc poc, string actor) =>
        actor == poc.Owner ? poc.OwnerName : poc.Makers.FirstOrDefault(m => m.Principal == actor)?.Name ?? actor;

    private bool MayRollBack(PocActSubject poc, PocRevision revision, int max) =>
        plan.Decide(new PocActOrder(PocActKinds.Rollback, revision.Number), poc,
            new PocActRevision(revision.Number, revision.Digest, revision.CommitSha, revision.RolloutState), max).Refusal is null;

    // 2026-12-01-9351b: a co-maker does everything the owner does but delete (2026-12-02-765fb: either delete).
    private PocActsView Acts(PocActSubject poc, bool mayAct, bool mayManage) => new(
        mayAct && plan.WhyNot(PocActKinds.Stop, poc) is null, mayAct && plan.WhyNot(PocActKinds.Start, poc) is null,
        mayAct && plan.WhyNot(PocActKinds.Rollback, poc) is null, mayAct && plan.WhyNot(PocActKinds.Apply, poc) is null,
        mayManage && plan.WhyNot(PocActKinds.Delete, poc) is null, mayManage && plan.WhyNot(PocActKinds.Remove, poc) is null);
}
