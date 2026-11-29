using AgentSmith.Contracts.Repairs;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: drops a capacity-queue entry the pump would wait on or drop itself — its reserved run missing,
/// finished or cancelled, or no start context stored — through the pump's own drop. An entry whose run still queues is
/// control_run cancel's, the act that owns a queued run.
/// </summary>
public sealed class QueueDropRepair(
    ICapacityQueue queue, ICapacityQueueDrop drop, IRunOutcomeReader outcomes, IRunCancelStateReader cancels) : IRepairKind
{
    public string Kind => RepairKinds.QueueDrop;

    public async Task<RepairPlan> PlanAsync(RepairTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (entry, refusal) = await new QueueEntryLookup(queue).FindAsync(Kind, target, ct);
        if (entry is null) return RepairPlan.Refused(refusal!);
        var runId = entry.ReservedRunId;
        var run = runId is null ? null : await outcomes.ReadAsync(runId, ct);
        var ended = runId is not null && run is not null && await cancels.IsStartRefusedAsync(runId, ct);
        var runLine = runId is null ? "no reserved run" : run is null ? $"reserved run {runId} missing"
            : $"reserved run {runId} {run.Status}{(ended ? ", cancelled or finished" : string.Empty)}";
        if (run is not null && !ended && entry.InitialContextJson is not null)
            return RepairPlan.Refused($"The entry's reserved run {runId} still queues ({run.Status}); control_run cancel on the "
                + "operator server ends it, the act that owns a queued run.");
        return RepairPlan.Of(
            [$"drop {entry.Project}/{entry.TicketId} from the capacity queue, ending its reserved run {runId ?? "(none)"} cancelled"],
            [QueueEntryLookup.Line(entry), runLine]);
    }

    public async Task<string?> ActAsync(RepairRequest request, RepairPlan plan, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await queue.FindAsync(request.Target.Project!, request.Target.TicketId!, ct) is not { } entry) return null;
        await drop.DropAsync(entry, $"admin repair by {request.Person}: {request.Reason}", ct);
        return $"Dropped {entry.Project}/{entry.TicketId} from the capacity queue.";
    }
}
