using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-11-29-6a82: the personal access token rows. Filtered on the client where a date is compared — SQLite cannot
/// translate a DateTimeOffset comparison — and one row per token is a small table.
/// </summary>
public sealed class PersonalTokenRepository(IUnitOfWork unitOfWork)
{
    public async Task AddAsync(PersonalAccessToken row, CancellationToken ct)
    {
        unitOfWork.Add(row);
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>The row, tracked, so a change saved through <see cref="SaveAsync"/> lands on it.</summary>
    public Task<PersonalAccessToken?> FindAsync(string id, CancellationToken ct) =>
        unitOfWork.Set<PersonalAccessToken>().FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<PersonalAccessToken>> AllAsync(CancellationToken ct) =>
        [.. (await unitOfWork.Set<PersonalAccessToken>().AsNoTracking().ToListAsync(ct))
            .OrderByDescending(e => e.CreatedAt)];

    /// <summary>The unrevoked rows whose owner subject or name is in the set, tracked.</summary>
    public async Task<IReadOnlyList<PersonalAccessToken>> UnrevokedOwnedByAsync(
        IReadOnlySet<string> owners, CancellationToken ct)
    {
        var names = owners.ToList();
        return await unitOfWork.Set<PersonalAccessToken>()
            .Where(e => e.RevokedAt == null && (names.Contains(e.OwnerSubject) || names.Contains(e.OwnerName)))
            .ToListAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct) => unitOfWork.SaveChangesAsync(ct);
}
