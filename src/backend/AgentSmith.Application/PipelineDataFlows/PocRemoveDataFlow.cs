using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-02-765fb: the poc-remove run — permissive; it reads the server's seeds only.</summary>
public sealed class PocRemoveDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.PocRemoveName;
}
