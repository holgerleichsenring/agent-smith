using AgentSmith.Contracts.Repairs;

namespace AgentSmith.Server.Services.Admin.Repairs;

/// <summary>2026-11-29-c7c2f: starts a repair run for a confirmed repair and answers its report and run id.</summary>
public interface IRepairRun
{
    Task<RepairRunAnswer> RunAsync(RepairRequest request);
}

/// <summary>2026-11-29-c7c2f: how a repair run ended, and the run that records it.</summary>
public sealed record RepairRunAnswer(RepairReport Report, string RunId);
