using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-11-30-9f35a: the project-secrets run — permissive; its one key is the server's in-memory seed.</summary>
public sealed class ProjectSecretsDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.ProjectSecretsName;
}
