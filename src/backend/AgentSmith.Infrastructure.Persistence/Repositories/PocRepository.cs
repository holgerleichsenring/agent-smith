using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-11-23-933da: the PoC rows, read for the list within the caller's projects and one by id. No write path here:
/// 933db's admission writes the first rows.
/// </summary>
public sealed class PocRepository(IUnitOfWork unitOfWork)
{
    /// <summary>The PoCs of the scope's projects (hidden projects left out), newest first.</summary>
    public async Task<IReadOnlyList<Poc>> ListAsync(ProjectScope scope, CancellationToken ct) =>
        await Rows().Within(scope).OrderByDescending(p => p.Id).ToListAsync(ct);

    /// <summary>2026-12-01-9351b: the PoCs this principal owns or co-makes, newest first.</summary>
    public async Task<IReadOnlyList<Poc>> ListOfMakerAsync(string principal, CancellationToken ct) =>
        await Rows().Where(p => p.Owner == principal || p.Makers.Any(m => m.Principal == principal))
            .OrderByDescending(p => p.Id).ToListAsync(ct);

    /// <summary>2026-12-01-9351b: whether a run belongs to this PoC — a revision, an audit entry or its last run names it.</summary>
    public Task<bool> NamesRunAsync(long pocId, string runId, CancellationToken ct) =>
        unitOfWork.Set<Poc>().AsNoTracking().AnyAsync(p => p.Id == pocId && (p.LastRunId == runId
            || unitOfWork.Set<PocRevision>().Any(r => r.PocId == pocId && r.RunId == runId)
            || unitOfWork.Set<PocAuditEntry>().Any(e => e.PocId == pocId && e.RunId == runId)), ct);

    /// <summary>2026-11-23-933dc: each listed PoC's latest revision number, for the link to its revision page.</summary>
    public async Task<IReadOnlyDictionary<long, int>> LatestRevisionsAsync(IReadOnlyList<long> pocIds, CancellationToken ct) =>
        await unitOfWork.Set<PocRevision>().AsNoTracking().Where(r => pocIds.Contains(r.PocId)).GroupBy(r => r.PocId)
            .Select(g => new { PocId = g.Key, Latest = g.Max(r => r.Number) }).ToDictionaryAsync(x => x.PocId, x => x.Latest, ct);

    /// <summary>2026-11-23-c81ed: a PoC's revisions, newest first, for its detail page.</summary>
    public async Task<IReadOnlyList<PocRevision>> RevisionsAsync(long pocId, CancellationToken ct) =>
        await unitOfWork.Set<PocRevision>().AsNoTracking().Where(r => r.PocId == pocId).OrderByDescending(r => r.Number).ToListAsync(ct);

    /// <summary>2026-12-02-d5ff: how each PoC's running revision (Poc.Revision) rolled out — what the state a person is
    /// shown and the PoC's link read (PocStates.Shown, PocRunningRollout.UrlOf).</summary>
    public async Task<IReadOnlyDictionary<long, AgentSmith.Contracts.Pocs.PocRunningRollout>> RunningRolloutsAsync(
        IReadOnlyList<long> pocIds, CancellationToken ct) =>
        await unitOfWork.Set<PocRevision>().AsNoTracking()
            .Where(r => pocIds.Contains(r.PocId) && unitOfWork.Set<Poc>().Any(p => p.Id == r.PocId && p.Revision == r.Number))
            .Select(r => new { r.PocId, r.RolloutState, r.LiveUrl })
            .ToDictionaryAsync(r => r.PocId, r => new AgentSmith.Contracts.Pocs.PocRunningRollout(r.RolloutState, r.LiveUrl), ct);

    public Task<Poc?> FindAsync(long id, CancellationToken ct) => Rows().FirstOrDefaultAsync(p => p.Id == id, ct);

    // 2026-12-01-9351b: a PoC is read with its co-makers, because who may see and act on it is decided on the row.
    private IQueryable<Poc> Rows() => unitOfWork.Set<Poc>().AsNoTracking().Include(p => p.Makers);
}
