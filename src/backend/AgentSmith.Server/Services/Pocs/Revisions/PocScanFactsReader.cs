using AgentSmith.Contracts.Commands;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>2026-12-02-765fe: the scan facts of a PoC's revisions — their rows, one step query over all their runs and one
/// read of whether those runs ended, put through <see cref="PocScanFactRule"/>.</summary>
internal sealed class PocScanFactsReader(PocScanStepRepository steps, PocLifetimeRunRepository runs, PocScanFactRule rule)
{
    public async Task<IReadOnlyDictionary<int, PocScanFacts>> OfAsync(IReadOnlyList<PocRevision> rows, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var runIds = rows.Select(r => r.RunId).OfType<string>().Distinct().ToList();
        var statuses = await steps.StatusesAsync(runIds, ct);
        var ends = await runs.RunsAsync(runIds, ct);
        PocScanStep? Step(string? runId, string command) =>
            runId is not null && statuses.TryGetValue((runId, command), out var status)
                ? new PocScanStep(status, ends.TryGetValue(runId, out var run) && run.FinishedAt is not null) : null;
        return rows.ToDictionary(r => r.Number,
            r => rule.Of(r, Step(r.RunId, CommandNames.PocCodeScan), Step(r.RunId, CommandNames.PocPipelineBuild)));
    }
}
