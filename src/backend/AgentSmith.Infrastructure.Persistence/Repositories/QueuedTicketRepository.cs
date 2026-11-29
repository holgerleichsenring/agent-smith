using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// p0320c: data access for the capacity queue over a SCOPED unit of work. The
/// identity Id is the FIFO order; UNIQUE(Project, TicketId) makes the enqueue an
/// upsert by construction. First enqueue also writes the entry's single visible
/// "queued" Run row (+ repo children) in the same save — no lease, no events;
/// the claim on dequeue reuses that run id so the row becomes the running row.
/// </summary>
public sealed class QueuedTicketRepository(
    IUnitOfWork unitOfWork,
    IUniqueViolationTranslator violationTranslator,
    TimeProvider timeProvider)
{
    public async Task<string> EnqueueAsync(CapacityQueueCandidate candidate, CancellationToken ct)
    {
        var existing = await FindAsync(candidate.Project, candidate.TicketId, ct);
        if (existing is not null) return await RefreshAsync(existing, candidate, ct);

        var now = timeProvider.GetUtcNow();
        var staged = new List<EntityEntry> { unitOfWork.Add(NewEntry(candidate, now)) };
        // p0327: a resume entry reuses its EXISTING run row (waiting_for_input) —
        // staging a fresh queued row would collide on the Run primary key.
        if (!candidate.IsResume)
        {
            staged.Add(unitOfWork.Add(QueuedRunRow(candidate, now)));
            staged.AddRange(candidate.Repos.Select(repo =>
                unitOfWork.Add(new RunRepo { RunId = candidate.CandidateRunId, RepoName = repo })));
        }
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return candidate.CandidateRunId;
        }
        catch (DbUpdateException ex) when (violationTranslator.IsUniqueViolation(ex))
        {
            // Lost the insert race — the concurrent writer's reservation wins.
            foreach (var entry in staged) entry.State = EntityState.Detached;
            var winner = await FindAsync(candidate.Project, candidate.TicketId, ct);
            return winner?.ReservedRunId ?? candidate.CandidateRunId;
        }
    }

    public async Task<CapacityQueueEntry?> PeekHeadAsync(CancellationToken ct)
    {
        var head = await unitOfWork.Set<QueuedTicket>().AsNoTracking()
            .OrderBy(q => q.Id)
            .FirstOrDefaultAsync(ct);
        return head is null ? null : ToEntry(head);
    }

    public async Task<IReadOnlyList<CapacityQueueEntry>> ListAsync(CancellationToken ct) => // 2026-11-29-c7c2d: arrival order
        [.. (await unitOfWork.Set<QueuedTicket>().AsNoTracking().OrderBy(q => q.Id).ToListAsync(ct)).Select(ToEntry)];
    public Task RemoveAsync(string project, string ticketId, CancellationToken ct) =>
        unitOfWork.Set<QueuedTicket>()
            .Where(q => q.Project == project && q.TicketId == ticketId)
            .ExecuteDeleteAsync(ct);

    public Task<int> CountAsync(CancellationToken ct) =>
        unitOfWork.Set<QueuedTicket>().CountAsync(ct);

    public async Task<IReadOnlyDictionary<string, int>> GetPositionsByRunIdAsync(CancellationToken ct)
    {
        var ordered = await unitOfWork.Set<QueuedTicket>().AsNoTracking()
            .OrderBy(q => q.Id)
            .Select(q => q.ReservedRunId)
            .ToListAsync(ct);
        return ordered
            .Select((runId, index) => (runId, Position: index + 1))
            .Where(x => !string.IsNullOrEmpty(x.runId))
            .ToDictionary(x => x.runId!, x => x.Position);
    }

    /// <summary>2026-11-23-31dci: each queued ticket's arrival in the capacity queue (a retry keeps it), by (project, ticket id).</summary>
    public async Task<IReadOnlyDictionary<(string Project, string TicketId), DateTimeOffset>> EnqueuedAtAsync(CancellationToken ct) =>
        (await unitOfWork.Set<QueuedTicket>().AsNoTracking().Select(q => new { q.Project, q.TicketId, q.EnqueuedAt }).ToListAsync(ct))
            .ToDictionary(q => (q.Project, q.TicketId), q => q.EnqueuedAt);

    public async Task<CapacityQueueEntry?> FindEntryAsync(string project, string ticketId, CancellationToken ct) =>
        await FindAsync(project, ticketId, ct) is { } q ? ToEntry(q) : null; // 2026-11-26-a12eb
    private Task<QueuedTicket?> FindAsync(string project, string ticketId, CancellationToken ct) =>
        unitOfWork.Set<QueuedTicket>()
            .FirstOrDefaultAsync(q => q.Project == project && q.TicketId == ticketId, ct);

    // A retry of an already-queued ticket keeps its arrival order, its reserved run id and its context (2026-11-27-3532a: a trigger
    // never overwrites a start by name; the pump reads the approved set at its claim) — only the waiting reason refreshes.
    private async Task<string> RefreshAsync(QueuedTicket existing, CapacityQueueCandidate candidate, CancellationToken ct)
    {
        existing.Reason = candidate.Reason;
        var run = await unitOfWork.Set<Run>().FirstOrDefaultAsync(r => r.Id == existing.ReservedRunId && r.Status == "queued", ct);
        if (run is not null) run.Summary = candidate.Reason;
        await unitOfWork.SaveChangesAsync(ct);
        return existing.ReservedRunId ?? string.Empty;
    }

    private static QueuedTicket NewEntry(CapacityQueueCandidate c, DateTimeOffset now) => new()
    {
        Project = c.Project, TicketId = c.TicketId, Pipeline = c.Pipeline, Platform = c.Platform,
        ReservedRunId = c.CandidateRunId, Reason = c.Reason, EnqueuedAt = now,
        InitialContextJson = c.InitialContextJson, PlanAnswersJson = c.PlanAnswersJson,
        IsResume = c.IsResume,
    };

    private static Run QueuedRunRow(CapacityQueueCandidate c, DateTimeOffset now) => new()
    {
        Id = c.CandidateRunId, Project = c.Project, Pipeline = c.Pipeline,
        TicketId = c.TicketId, Platform = c.Platform, Trigger = "ticket",
        Status = "queued", StartedAt = now, Summary = c.Reason,
    };

    private static CapacityQueueEntry ToEntry(QueuedTicket q) => new(
        q.Project, q.TicketId, q.Pipeline, q.Platform, q.ReservedRunId,
        q.Reason, q.EnqueuedAt, q.InitialContextJson, q.PlanAnswersJson, q.IsResume);
}
