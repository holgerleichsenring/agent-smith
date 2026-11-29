using AgentSmith.Application.Services.Series;
using AgentSmith.Contracts.Repairs;
using AgentSmith.Contracts.Series;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>2026-11-29-c7c2f: stops an active series through <see cref="SeriesStop"/>, the master's stop_series path.</summary>
public sealed class SeriesStopRepair(ISeriesRunStore store, TimeProvider clock) : IRepairKind
{
    public string Kind => RepairKinds.SeriesStop;

    public async Task<RepairPlan> PlanAsync(RepairTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (record, refusal) = await new SeriesLookup(store).FindAsync(Kind, target, ct);
        if (record is null) return RepairPlan.Refused(refusal!);
        if (!record.IsActive) return RepairPlan.Refused($"Series {record.Id} is {record.State} already.");
        return RepairPlan.Of(
            [$"stop series {record.Id} ({record.State} -> {SeriesRunStates.Stopped}); its tickets keep running on their own"],
            [SeriesLookup.Line(record)]);
    }

    public async Task<string?> ActAsync(RepairRequest request, RepairPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var stopped = await new SeriesStop(store).StopAsync(request.Target.SeriesId!, clock.GetUtcNow(), ct);
        return stopped is null ? null : $"Stopped series {stopped.Id}.";
    }
}
