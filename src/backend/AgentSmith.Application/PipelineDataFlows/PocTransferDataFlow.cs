using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-01-bfd2a: the poc-transfer run — permissive; it reads the route's order only.</summary>
public sealed class PocTransferDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.PocTransferName;
}
