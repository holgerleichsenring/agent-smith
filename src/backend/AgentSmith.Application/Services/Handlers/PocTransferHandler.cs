using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-01-bfd2a: the one step of a poc-transfer run. It copies the ordered revision's committed folder from the PoC
/// target's source repo into poc/&lt;key&gt; on branch poc-transfer/&lt;key&gt; of the project's repo (<see cref="PocTransferCopy"/>),
/// records 'transferred' with its mark, and hands the route what it copied and read back. Who may transfer, and to which
/// project, was decided by the route; a deleted PoC or a revision without a commit is refused here again.
/// </summary>
public sealed class PocTransferHandler(
    IPocScanStore store, PocTransferPlaces places, PocTransferCopy copy, PocActedPublisher publisher, ILogger<PocTransferHandler> logger)
    : ICommandHandler<PocTransferContext>
{
    public async Task<CommandResult> ExecuteAsync(PocTransferContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Pipeline.TryGet<PocTransferOrder>(ContextKeys.PocTransferOrder, out var order) || order is null)
            return CommandResult.Fail("A poc-transfer run has no order — only the PoC transfer route starts one.");
        var subject = await store.ReadAsync(order.PocId, order.Revision, cancellationToken);
        if (WhyNot(subject, order, context.Project.Name) is { } refused) return CommandResult.Fail(refused);
        var (where, unresolved) = places.Resolve(subject!, order);
        if (where is null) return CommandResult.Fail($"Nothing was copied: {unresolved}.");
        return await CopyAsync(context, subject!, order, where, cancellationToken);
    }

    private async Task<CommandResult> CopyAsync(
        PocTransferContext context, PocScanSubject subject, PocTransferOrder order, PocTransferPlace where, CancellationToken ct)
    {
        var spot = PocTransferSpot.Of(subject.PocId, subject.PocName);
        var message = $"poc {subject.PocName} r{order.Revision} handed over from the PoC platform\n\nCo-authored-by: {order.ActorName ?? order.Actor}";
        try
        {
            var (head, read) = await copy.CopyAsync(context.Project, where.Source, where.Target, spot, message, ct);
            var mark = new PocTransferMark(order.Project, where.Target.Name, spot.Branch, spot.Folder, where.Source.CommitSha,
                order.Revision, order.SessionId, order.DialogId, order.Actor, order.ActorName);
            await publisher.PublishTransferredAsync(context.Pipeline, order.PocId, order.Actor,
                $"to {order.Project} ({where.Target.Name}, branch {spot.Branch})", mark, ct);
            if (context.Pipeline.TryGet<ActSlot<PocTransferReport>>(ContextKeys.PocTransferReport, out var slot)) slot?.Set(new(mark, head, read));
            return CommandResult.Ok($"Revision {order.Revision} of '{subject.PocName}' is in {order.Project}/{where.Target.Name}:{spot.Folder} on {spot.Branch} ({head}).");
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "Transferring revision {Revision} of PoC {PocId} to {Project} failed", order.Revision, order.PocId, order.Project);
            return CommandResult.Fail($"Revision {order.Revision} of '{subject.PocName}' could not be copied to {order.Project}/{where.Target.Name}: {ex.Message}");
        }
    }

    private static string? WhyNot(PocScanSubject? subject, PocTransferOrder order, string runProject)
    {
        if (string.IsNullOrEmpty(order.SessionId)) return $"No conversation could be opened in '{order.Project}'; nothing was copied.";
        if (subject is null) return $"PoC {order.PocId} has no revision {order.Revision}; nothing was copied.";
        if (!string.Equals(subject.Project, runProject, StringComparison.OrdinalIgnoreCase))
            return $"PoC {order.PocId} is no PoC of project '{runProject}'; nothing was copied.";
        if (subject.PocState == PocStates.Deleted) return $"'{subject.PocName}' is deleted; there is nothing to hand over.";
        return subject.CommitSha is null ? $"Revision {order.Revision} of '{subject.PocName}' was never committed; nothing was copied." : null;
    }
}
