using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models.Admin;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Server.Services.Admin.Read;

/// <summary>
/// 2026-11-29-c7c2d: the single-run leases — one ActiveRun row per ticket in flight — with how long ago each lease's
/// heartbeat beat and the status of the run it names. The set is one row per ticket in flight, so the age is computed in
/// memory, where sqlite's DateTimeOffset needs no translation.
/// </summary>
public sealed class AdminLeaseReader(AgentSmithDbContext db, TimeProvider clock)
{
    public async Task<IReadOnlyList<AdminLeaseView>> ReadAsync(CancellationToken cancellationToken)
    {
        var leases = await db.Set<ActiveRun>().AsNoTracking().OrderBy(a => a.Id).ToListAsync(cancellationToken);
        var runIds = leases.Select(a => a.RunId).OfType<string>().ToList();
        var statuses = await db.Runs.AsNoTracking().Where(r => runIds.Contains(r.Id))
            .Select(r => new { r.Id, r.Status }).ToDictionaryAsync(r => r.Id, r => r.Status, cancellationToken);
        var now = clock.GetUtcNow();
        return [.. leases.Select(a => new AdminLeaseView(
            a.Project, a.TicketId, a.RunId, a.RunId is { } id ? statuses.GetValueOrDefault(id) : null, a.JobId,
            a.ClaimedAt, a.HeartbeatAt, (long)(now - a.HeartbeatAt).TotalSeconds))];
    }
}
