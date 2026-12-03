using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-03-2ab4d: the theme-read run — permissive; it reads the server's seeds only.</summary>
public sealed class ThemeReadDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.ThemeReadName;
}
