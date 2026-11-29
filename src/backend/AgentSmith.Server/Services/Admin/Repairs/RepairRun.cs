using AgentSmith.Application.Services;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Repairs;
using AgentSmith.Server.Services.Acts;

namespace AgentSmith.Server.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: a repair run through <see cref="IActRun"/> on the installation, as the secret and config runs are —
/// the run is the audit entry, listed with the installation's runs and read by inspect_run raw.
/// </summary>
public sealed class RepairRun(IActRun runs, TimeProvider clock) : IRepairRun
{
    public async Task<RepairRunAnswer> RunAsync(RepairRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var slot = new ActSlot<RepairReport>();
        var runId = RunIdGenerator.Generate(clock.GetUtcNow());
        var result = await runs.RunAsync(InstallationScope.Name, PipelinePresets.RepairName, new Dictionary<string, object>
        {
            [ContextKeys.RepairRequest] = request,
            [ContextKeys.RepairReport] = slot,
        }, runId: runId);
        var report = slot.IsSet ? slot.Value! : new RepairReport(false, result.Message ?? "The repair run ended before it acted on anything.");
        return new RepairRunAnswer(report, runId);
    }
}
