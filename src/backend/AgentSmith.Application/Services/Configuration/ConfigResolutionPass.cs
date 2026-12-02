using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.Configuration.Resolved;
using AgentSmith.Contracts.Sandbox;
using Microsoft.Extensions.Options;

namespace AgentSmith.Application.Services.Configuration;

/// <summary>
/// p0270a: the single config resolution pass. Owns the timeout + cost-cap
/// override arithmetic (moved out of SandboxGlobalConfig / PipelineCostCapConfig)
/// and composes the per-aspect resolvers for resources + images so every
/// effective value is produced exactly once, with provenance.
/// </summary>
public sealed class ConfigResolutionPass : IConfigResolver
{
    private readonly SandboxGlobalConfig _global;
    private readonly ISandboxResourceResolver _resourceResolver;
    private readonly IAgentImageResolver _agentImageResolver;
    private readonly AgentSmithConfig _config;
    private readonly Lazy<ResolvedConfig> _materialized;

    public ConfigResolutionPass(
        IOptions<SandboxGlobalConfig> sandboxGlobal,
        ISandboxResourceResolver resourceResolver,
        IAgentImageResolver agentImageResolver,
        AgentSmithConfig config)
    {
        _global = sandboxGlobal.Value;
        _resourceResolver = resourceResolver;
        _agentImageResolver = agentImageResolver;
        _config = config;
        _materialized = new Lazy<ResolvedConfig>(BuildMaterialized);
    }

    public ResolvedProjectSettings Resolve(ResolvedProject project) => new(
        ProjectName: project.Name,
        StepTimeoutSeconds: ResolveStepTimeout(project),
        RunCommandTimeoutSeconds: ResolveRunCommandTimeout(project),
        SandboxResources: ResolveResources(project),
        AgentImage: ResolvedValue<string>.From(_agentImageResolver.Resolve(project), IsAgentOverride(project)),
        ToolchainImage: ResolveToolchainImage(project),
        // 2026-10-12-006d: the cap a run of the code pipeline gets — a run reads its own
        // pipeline's cap, and the project's pipeline field is not what any run is routed by.
        CostCap: ResolveCostCap(PipelinePresets.CodeName));

    public ResolvedValue<CostCapValues> ResolveCostCap(string? pipelineName)
    {
        var cap = _config.PipelineCostCap;
        return pipelineName is not null && cap.PerPipeline.TryGetValue(pipelineName, out var values)
            ? ResolvedValue<CostCapValues>.Override(values)
            : ResolvedValue<CostCapValues>.Global(cap.Default);
    }

    public ResolvedConfig Materialize() => _materialized.Value;

    private ResolvedConfig BuildMaterialized()
    {
        var projects = new Dictionary<string, ResolvedProjectSettings>(StringComparer.Ordinal);
        foreach (var (name, project) in _config.Projects)
        {
            projects[name] = ResolveResilient(project);
        }
        return new ResolvedConfig(projects);
    }

    // Dashboard path: a per-project config error (e.g. missing image version) is
    // captured, never thrown — observing the config must not crash the server.
    // The run path (Resolve) still fails loud at spawn time.
    private ResolvedProjectSettings ResolveResilient(ResolvedProject project)
    {
        try
        {
            return Resolve(project);
        }
        catch (Exception ex)
        {
            return new ResolvedProjectSettings(
                project.Name, ResolveStepTimeout(project), ResolveRunCommandTimeout(project),
                ResolveResources(project),
                new ResolvedValue<string>(null!, ResolutionSource.GlobalDefault),
                ResolveToolchainImage(project), ResolveCostCap(project.Pipeline),
                ResolutionError: ex.Message);
        }
    }

    public ResolvedValue<int> ResolveStepTimeout(ResolvedProject p) =>
        p.Sandbox?.StepTimeoutSeconds is { } v
            ? ResolvedValue<int>.Override(v)
            : ResolvedValue<int>.Global(_global.StepTimeoutSeconds);

    public ResolvedValue<int> ResolveRunCommandTimeout(ResolvedProject p) =>
        p.Sandbox?.RunCommandTimeoutSeconds is { } v
            ? ResolvedValue<int>.Override(v)
            : ResolvedValue<int>.Global(_global.RunCommandTimeoutSeconds);

    // 2026-10-12-006d: sized for a run of the code pipeline. A run is sized by its OWN
    // pipeline, chosen per run; the project's pipeline field decides nothing a run gets, and
    // reading it showed the light profile under a global-default badge.
    private ResolvedValue<ResourceLimits> ResolveResources(ResolvedProject p) =>
        ResolvedValue<ResourceLimits>.From(
            _resourceResolver.Resolve(p, PipelinePresets.CodeName), p.Sandbox?.Resources is not null);

    public ResolvedValue<string> ResolveToolchainImage(ResolvedProject p) =>
        string.IsNullOrEmpty(p.Sandbox?.ToolchainImage)
            ? ResolvedValue<string>.PerRun()
            : ResolvedValue<string>.Override(p.Sandbox!.ToolchainImage!);

    private static bool IsAgentOverride(ResolvedProject p) =>
        !string.IsNullOrWhiteSpace(p.Sandbox?.AgentRegistry) || !string.IsNullOrWhiteSpace(p.Sandbox?.AgentVersion);
}
