using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-02-765fb: deletes a PoC with its own data in one transaction — the upload files its revisions name (the session
/// key is per owner, so only the set ids of this PoC's revisions are deleted; another PoC of the same owner keeps its own),
/// its picture files, its audit entries (no foreign key holds them), revisions and makers, then the row.
/// </summary>
public sealed class PocRemovalRepository(IUnitOfWork unitOfWork)
{
    public async Task RemoveAsync(long pocId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        await DeleteUploadsAsync(pocId, ct);
        var picture = PocImageRepository.SessionOf(pocId);
        await unitOfWork.Set<ReferenceFile>().Where(f => f.SessionId == picture).ExecuteDeleteAsync(ct);
        await unitOfWork.Set<PocAuditEntry>().Where(e => e.PocId == pocId).ExecuteDeleteAsync(ct);
        await unitOfWork.Set<PocRevision>().Where(r => r.PocId == pocId).ExecuteDeleteAsync(ct);
        await unitOfWork.Set<PocMaker>().Where(m => m.PocId == pocId).ExecuteDeleteAsync(ct);
        await unitOfWork.Set<Poc>().Where(p => p.Id == pocId).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task DeleteUploadsAsync(long pocId, CancellationToken ct)
    {
        var uploads = await unitOfWork.Set<PocRevision>().AsNoTracking().Where(r => r.PocId == pocId)
            .Select(r => new { r.UploadSession, r.UploadId }).ToListAsync(ct);
        foreach (var session in uploads.GroupBy(u => u.UploadSession))
        {
            var sets = session.Select(u => u.UploadId).Distinct().ToList();
            await unitOfWork.Set<ReferenceFile>().Where(f => f.SessionId == session.Key && sets.Contains(f.SetId)).ExecuteDeleteAsync(ct);
        }
    }
}
