using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-11-23-c81ee: the PoCs as their lifetime is read — their rows (2026-12-02-765fc: the 'expired' entry and the purged
/// upload no longer decide anything). No query compares a DateTimeOffset (SQLite cannot translate it): every expiry is
/// computed in memory by the caller. The two writes are an extension and the owner's seen reminder.
/// </summary>
public sealed class PocLifetimeRepository(IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<PocLifetimeSubject>> LiveAsync(CancellationToken ct) =>
        await SubjectsAsync(unitOfWork.Set<Poc>().AsNoTracking()
            .Where(p => p.State != PocStates.Refused).OrderBy(p => p.Id), ct);

    public async Task<PocLifetimeSubject?> ReadAsync(long pocId, CancellationToken ct) =>
        (await SubjectsAsync(unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId), ct)).FirstOrDefault();

    public Task ExtendAsync(long pocId, long expiresAtTicks, CancellationToken ct) =>
        unitOfWork.Set<Poc>().Where(p => p.Id == pocId).ExecuteUpdateAsync(set => set
            .SetProperty(p => p.Extensions, p => p.Extensions + 1).SetProperty(p => p.ExpiresAtTicks, expiresAtTicks), ct);

    public Task RecordReminderSeenAsync(long pocId, long seenAtTicks, CancellationToken ct) =>
        unitOfWork.Set<Poc>().Where(p => p.Id == pocId).ExecuteUpdateAsync(set => set.SetProperty(p => p.ReminderSeenAtTicks, seenAtTicks), ct);

    private async Task<IReadOnlyList<PocLifetimeSubject>> SubjectsAsync(IQueryable<Poc> query, CancellationToken ct)
    {
        var rows = await query.Select(p => new
        {
            p.Id, p.Name, p.Target, p.State, p.Replicas, p.Revision, p.CreatedAt, p.ExpiresAtTicks, p.ReminderSeenAtTicks,
            p.Extensions, p.LastRunId,
        }).ToListAsync(ct);
        return [.. rows.Select(r => new PocLifetimeSubject(r.Id, r.Name, r.Target, r.State, r.Replicas, r.Revision,
            new PocLifetimeFacts(r.CreatedAt, r.ExpiresAtTicks, r.ReminderSeenAtTicks, r.Extensions), r.LastRunId))];
    }
}
