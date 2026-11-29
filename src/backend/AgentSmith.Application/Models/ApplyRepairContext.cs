using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Models;

/// <summary>2026-11-29-c7c2f: context for the ApplyRepair step — the repair run's seeds.</summary>
public sealed record ApplyRepairContext(PipelineContext Pipeline) : ICommandContext;
