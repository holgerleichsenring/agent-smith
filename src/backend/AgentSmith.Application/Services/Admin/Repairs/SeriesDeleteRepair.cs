using AgentSmith.Contracts.Repairs;
using AgentSmith.Contracts.Series;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>2026-11-29-c7c2f: deletes a stopped or finished series' record; its tickets keep their runs.</summary>
public sealed class SeriesDeleteRepair(ISeriesRunStore store) : IRepairKind
{
    public string Kind => RepairKinds.SeriesDelete;

    public async Task<RepairPlan> PlanAsync(RepairTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (record, refusal) = await new SeriesLookup(store).FindAsync(Kind, target, ct);
        if (record is null) return RepairPlan.Refused(refusal!);
        if (record.IsActive)
            return RepairPlan.Refused($"Series {record.Id} is {record.State}; stop it first with repair series_stop, then delete it.");
        return RepairPlan.Of(
            [$"delete the record of series {record.Id}; its {record.Tickets.Count} ticket(s) keep their runs"],
            [SeriesLookup.Line(record)]);
    }

    public async Task<string?> ActAsync(RepairRequest request, RepairPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await store.DeleteAsync(request.Target.SeriesId!, ct) ? $"Deleted the record of series {request.Target.SeriesId}." : null;
    }
}
