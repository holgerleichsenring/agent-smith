using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models.Admin;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Server.Services.Admin.Read;

/// <summary>
/// 2026-11-29-c7c2d: why a ticket does not start — the capacity queue in arrival order, each entry with why it waits,
/// whether its start context is stored (the pump waits on a head without one), its reserved run and that run's status
/// (the pump drops a head whose run is cancelled or finished) and its footprint; beside it the model places held and
/// the runs waiting for one.
/// </summary>
public sealed class AdminQueueReader(ICapacityQueue queue, AgentSmithDbContext db)
{
    public async Task<AdminQueueView> ReadAsync(CancellationToken cancellationToken)
    {
        var entries = await queue.ListAsync(cancellationToken);
        var runIds = entries.Select(e => e.ReservedRunId).OfType<string>().ToList();
        var statuses = await db.Runs.AsNoTracking().Where(r => runIds.Contains(r.Id))
            .Select(r => new { r.Id, r.Status }).ToDictionaryAsync(r => r.Id, r => r.Status, cancellationToken);
        var footprints = await db.Set<RunCapacity>().AsNoTracking().Where(c => runIds.Contains(c.RunId))
            .Select(c => new AdminFootprintView(c.RunId, c.TotalCpuNanos, c.TotalMemBytes, c.Reserved))
            .ToListAsync(cancellationToken);
        var places = await db.Set<ModelRunSlot>().AsNoTracking().OrderBy(s => s.Key).ThenBy(s => s.Slot)
            .Select(s => new AdminModelPlaceView(s.Key, s.Slot, s.RunId, s.AcquiredAt)).ToListAsync(cancellationToken);
        var waits = await db.Set<ModelRunWait>().AsNoTracking().OrderBy(w => w.Id)
            .Select(w => new AdminModelWaitView(w.RunId, w.Key, w.WaitingSince, w.WaitedMs)).ToListAsync(cancellationToken);
        return new AdminQueueView(
            [.. entries.Select((e, i) => Entry(i + 1, e, statuses, footprints))], places, waits);
    }

    private static AdminQueueEntryView Entry(int position, CapacityQueueEntry e,
        IReadOnlyDictionary<string, string> statuses, IReadOnlyList<AdminFootprintView> footprints) => new(
        position, e.Project, e.TicketId, e.Pipeline, e.Reason, e.EnqueuedAt, e.InitialContextJson is not null, e.IsResume,
        e.ReservedRunId, e.ReservedRunId is { } id ? statuses.GetValueOrDefault(id) : null,
        footprints.FirstOrDefault(f => f.RunId == e.ReservedRunId));
}
