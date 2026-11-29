using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin.Repairs;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Repairs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-29-c7c2f: the repair run's one step — the plan read again, the confirmed digest compared, and the act taken
/// only on a match. The step's result is the audit entry: who, which repair on what, why, the state acted on and the
/// outcome; the report goes back to the server's slot.
/// </summary>
public sealed class ApplyRepairHandler(RepairPlanner planner) : ICommandHandler<ApplyRepairContext>
{
    public async Task<CommandResult> ExecuteAsync(ApplyRepairContext context, CancellationToken cancellationToken)
    {
        var pipeline = context.Pipeline;
        if (!pipeline.TryGet<RepairRequest>(ContextKeys.RepairRequest, out var request) || request is null)
            return CommandResult.Fail("A repair run has no request — only the admin repair route starts one.");
        var report = await planner.ApplyAsync(request, cancellationToken);
        if (pipeline.TryGet<ActSlot<RepairReport>>(ContextKeys.RepairReport, out var slot)) slot?.Set(report);
        var line = $"{request.Person}: {request.Kind} on {request.Target}, because {request.Reason}. {report.Line}";
        return report.Acted ? CommandResult.Ok(line) : CommandResult.Fail(line);
    }
}
