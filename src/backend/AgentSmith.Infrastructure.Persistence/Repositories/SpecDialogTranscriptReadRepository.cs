using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-11-29-c7c2d: the SpecDialogTranscriptRead rows. Ordered by id, which is the order they were written;
/// sqlite cannot order a DateTimeOffset in SQL.</summary>
public sealed class SpecDialogTranscriptReadRepository(IUnitOfWork unitOfWork) : ISpecDialogTranscriptReads
{
    public async Task RecordAsync(string sessionId, TranscriptRead read, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(read);
        unitOfWork.Add(new SpecDialogTranscriptRead { SessionId = sessionId, Reader = read.Reader, ReaderName = read.Name, ReadAt = read.At });
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TranscriptRead>> ForSessionAsync(string sessionId, CancellationToken cancellationToken) =>
        await unitOfWork.Set<SpecDialogTranscriptRead>().AsNoTracking().Where(r => r.SessionId == sessionId)
            .OrderBy(r => r.Id).Select(r => new TranscriptRead(r.Reader, r.ReaderName, r.ReadAt)).ToListAsync(cancellationToken);
}
