using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-11-23-c81ee: what the poc-upload-purge run deletes. The stored PoC uploads are the ReferenceFile rows whose session
/// key starts with 'poc-upload:' (933db); their ids and CreatedAt are selected, the ages filtered in memory and the old ones
/// deleted set-based, as RunRetentionService does, because SQLite cannot translate a DateTimeOffset comparison.
/// 2026-12-02-765fb: a deleted PoC's variables and picture go with its row (PocRemovalRepository).
/// </summary>
public sealed class PocUploadPurgeRepository(IUnitOfWork unitOfWork)
{
    public const string UploadSessionPrefix = "poc-upload:";

    public async Task<int> PurgeUploadsAsync(DateTimeOffset olderThan, CancellationToken ct)
    {
        var old = (await unitOfWork.Set<ReferenceFile>().AsNoTracking().Where(f => f.SessionId.StartsWith(UploadSessionPrefix))
                .Select(f => new { f.Id, f.CreatedAt }).ToListAsync(ct))
            .Where(f => f.CreatedAt < olderThan).Select(f => f.Id).ToList();
        if (old.Count == 0) return 0;
        return await unitOfWork.Set<ReferenceFile>().Where(f => old.Contains(f.Id)).ExecuteDeleteAsync(ct);
    }
}
