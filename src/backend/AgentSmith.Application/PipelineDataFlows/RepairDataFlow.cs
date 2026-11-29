using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-11-29-c7c2f: the repair run — permissive; its keys are the server's seeds.</summary>
public sealed class RepairDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.RepairName;
}
