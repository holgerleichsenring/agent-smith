using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Repairs;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>2026-11-29-c7c2f: the capacity-queue entry a queue repair names, or why there is none to act on.</summary>
internal sealed class QueueEntryLookup(ICapacityQueue queue)
{
    public async Task<(CapacityQueueEntry? Entry, string? Refusal)> FindAsync(
        string kind, RepairTarget target, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(target.Project) || string.IsNullOrWhiteSpace(target.TicketId))
            return (null, $"{kind} names the entry by project and ticket_id, as read_state capacity_queue lists them.");
        return await queue.FindAsync(target.Project, target.TicketId, ct) is { } entry
            ? (entry, null)
            : (null, $"The capacity queue holds no entry for {target.Project}/{target.TicketId}; read_state capacity_queue lists them.");
    }

    public static string Line(CapacityQueueEntry e) =>
        $"entry {e.Project}/{e.TicketId} ({e.Pipeline}) enqueued {e.EnqueuedAt:O}, reserved run {e.ReservedRunId ?? "none"}, "
        + $"start context {(e.InitialContextJson is null ? "none" : "stored")}";
}
