using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Runs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.Pocs.Detail;

/// <summary>
/// 2026-12-02-8d8d: a PoC's cluster-act runs, newest first. A run carries no PoC id, so they are found the way the PoC
/// run-steps route admits a run: through the audit entries' run ids and LastRunId — a run that failed before its commit
/// wrote no entry and is listed only while LastRunId names it. A run counts by its preset (stop, start, rollback, apply;
/// 2026-12-02-765fb: and delete, the deployment's delete; 2026-12-02-7754: and remove, Delete PoC, which writes no audit
/// entry and is listed while LastRunId names it);
/// it is running while it is the live run, done when it delivered, else failed (an unfinished run that is not live too).
/// </summary>
internal sealed class PocActHistory(PocLifetimeRunRepository runs)
{
    private static readonly HashSet<string> ClusterActs =
        [PocActKinds.Stop, PocActKinds.Start, PocActKinds.Rollback, PocActKinds.Apply, PocActKinds.Delete, PocActKinds.Remove];

    public async Task<IReadOnlyList<PocActRunView>> OfAsync(
        Poc poc, IReadOnlyList<PocAuditEntry> entries, string? liveRunId, string caller, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(entries);
        var byRun = entries.Where(e => e.RunId is not null).GroupBy(e => e.RunId!).ToDictionary(g => g.Key, g => g.First());
        var ids = byRun.Keys.Append(poc.LastRunId).OfType<string>().Distinct().ToList();
        var found = await runs.RunsAsync(ids, ct);
        return [.. found.Values.Where(r => PocActKinds.OfPreset(r.Pipeline) is { } act && ClusterActs.Contains(act))
            .OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id, StringComparer.Ordinal)
            .Select(r => View(r, byRun.GetValueOrDefault(r.Id), liveRunId, caller))];
    }

    private static PocActRunView View(PocLastRun run, PocAuditEntry? entry, string? liveRunId, string caller)
    {
        var outcome = OutcomeOf(run, liveRunId);
        return new PocActRunView(run.Id, PocActKinds.OfPreset(run.Pipeline)!, entry?.Actor,
            entry is not null && string.Equals(entry.Actor, caller, StringComparison.Ordinal), run.StartedAt, run.FinishedAt, outcome,
            outcome == PocActRunView.Failed ? run.Summary : null, entry?.Act == PocActs.Expired);
    }

    private static string OutcomeOf(PocLastRun run, string? liveRunId)
    {
        if (run.FinishedAt is null) return run.Id == liveRunId ? PocActRunView.Running : PocActRunView.Failed;
        return RunStatuses.IsDelivered(run.Status) ? PocActRunView.Done : PocActRunView.Failed;
    }
}
