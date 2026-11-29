using AgentSmith.Contracts.Repairs;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>2026-11-29-c7c2f: moves a capacity-queue entry behind every other entry, keeping its reserved run.</summary>
public sealed class QueueRequeueRepair(ICapacityQueue queue) : IRepairKind
{
    public string Kind => RepairKinds.QueueRequeue;

    public async Task<RepairPlan> PlanAsync(RepairTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (entry, refusal) = await new QueueEntryLookup(queue).FindAsync(Kind, target, ct);
        if (entry is null) return RepairPlan.Refused(refusal!);
        var all = await queue.ListAsync(ct);
        var position = 1 + all.ToList().FindIndex(e => e.Project == entry.Project && e.TicketId == entry.TicketId);
        if (position == all.Count)
            return RepairPlan.Refused($"{entry.Project}/{entry.TicketId} is the last of {all.Count} entries already; nothing is behind it.");
        return RepairPlan.Of(
            [$"move {entry.Project}/{entry.TicketId} from position {position} to {all.Count}, keeping its reserved run {entry.ReservedRunId ?? "(none)"}"],
            [.. all.Select((e, i) => $"{i + 1}: {QueueEntryLookup.Line(e)}")]);
    }

    public async Task<string?> ActAsync(RepairRequest request, RepairPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        await queue.RequeueAsync(request.Target.Project!, request.Target.TicketId!, ct);
        return $"Moved {request.Target.Project}/{request.Target.TicketId} behind every other capacity-queue entry.";
    }
}
