using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-11-29-c7c2f: moves a capacity-queue entry behind every other entry. The identity Id is the FIFO order, so the row
/// is removed and added again in one transaction — keeping its reserved run, its start context and when it arrived.
/// </summary>
public sealed class QueuedTicketRequeue(IUnitOfWork unitOfWork)
{
    public async Task RequeueAsync(string project, string ticketId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var entry = await unitOfWork.Set<QueuedTicket>().FirstOrDefaultAsync(q => q.Project == project && q.TicketId == ticketId, ct);
        if (entry is null) return;
        unitOfWork.Set<QueuedTicket>().Remove(entry);
        await unitOfWork.SaveChangesAsync(ct);
        unitOfWork.Add(new QueuedTicket
        {
            Project = entry.Project, TicketId = entry.TicketId, Pipeline = entry.Pipeline, Platform = entry.Platform,
            ReservedRunId = entry.ReservedRunId, Reason = entry.Reason, EnqueuedAt = entry.EnqueuedAt,
            InitialContextJson = entry.InitialContextJson, PlanAnswersJson = entry.PlanAnswersJson, IsResume = entry.IsResume,
        });
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
