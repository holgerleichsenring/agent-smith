using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>
/// Raw YAML shape for the entire codeably.yml file. Loader binds YamlDotNet
/// to this, then builds the public <see cref="AgentSmithConfig"/> via the
/// catalog resolver.
/// </summary>
public sealed class RawAgentSmithConfig
{
    public Dictionary<string, AgentConfig> Agents { get; set; } = new();
    public Dictionary<string, RawConnectionEntry> Connections { get; set; } = new();
    public Dictionary<string, RawRepoEntry> Repos { get; set; } = new();
    public Dictionary<string, RawTrackerEntry> Trackers { get; set; } = new();
    public Dictionary<string, string> PipelineTriggers { get; set; } = new();
    public Dictionary<string, RawProjectEntry> Projects { get; set; } = new();
    // p0345: config-studio-owned MCP server catalog. Not consumed by the loader
    // pipeline yet (p0342 wires it in); bound here so a studio export round-trips.
    public Dictionary<string, RawMcpServerEntry> McpServers { get; set; } = new();
    // 2026-10-01-7f7aa: design tools projects read designs from; auth names a secret.
    public Dictionary<string, RawDesignSourceEntry> DesignSources { get; set; } = new();
    public Dictionary<string, string> Secrets { get; set; } = new();
    // 2026-11-18-78efb: filled by ConfigSecretResolver, never read from a file.
    [YamlDotNet.Serialization.YamlIgnore] [System.Text.Json.Serialization.JsonIgnore]
    public Dictionary<string, string> UnreadableSecrets { get; set; } = new();
    // 2026-11-30-9f35a: filled by ConfigSecretResolver from the store, never read from a file.
    [YamlDotNet.Serialization.YamlIgnore] [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ProjectSecrets { get; set; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>();
    [YamlDotNet.Serialization.YamlIgnore] [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ProjectUnreadableSecrets { get; set; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>();

    public QueueConfig Queue { get; set; } = new();
    public SkillsConfig Skills { get; set; } = new();
    public string? PrimaryProvider { get; set; }
    public LoopLimitsConfig Limits { get; set; } = new();
    public PipelineDataFlowConfig PipelineDataFlow { get; set; } = new();
    public DeploymentConfig Deployment { get; set; } = new();
    public SandboxGlobalConfig Sandbox { get; set; } = new();
    public OrchestratorGlobalConfig Orchestrator { get; set; } = new();
    public DialogueGlobalConfig Dialogue { get; set; } = new(); // p0327
    public PersistenceConfig Persistence { get; set; } = new();

    /// <summary>
    /// p0503b: the authority a presented token is validated against. NULLABLE and without
    /// an initializer on purpose: an absent <c>auth:</c> key leaves it null, while a key
    /// whose contents the loader could not match yields an instance with no authority —
    /// and telling those two apart is what makes "present but unusable" reportable.
    /// It carries no taxonomy descriptor, so the config store never stores it and no
    /// export can emit one.
    /// </summary>
    public TokenAuthorityConfig? Auth { get; set; }

    /// <summary>
    /// 2026-08-25-1806: what a role name means here, and which claims it is read out of.
    /// A singleton config doc like every other one — stored, edited in the studio, and
    /// applied to the next request. Its bootstrap counterpart under <see cref="Auth"/> is
    /// only the seed an installation that has not migrated is imported from.
    /// </summary>
    public RoleMappingConfig RoleMapping { get; set; } = new();

    /// <summary>p0423: whether a run records its conversation, not only its numbers.</summary>
    public TraceConfig Trace { get; set; } = new();
    public PipelineCostCapConfig PipelineCostCap { get; set; } = new();
    public SpecReviewConfig SpecReview { get; set; } = new(); // 2026-10-13-8762g
    public SeriesConfig Series { get; set; } = new(); // 2026-10-13-8762u
    public PreconditionsConfig Preconditions { get; set; } = new(); // 2026-11-16-f3fbc
    public BranchCleanupConfig BranchCleanup { get; set; } = new(); // 2026-11-17-713ec
    public TicketsConfig Tickets { get; set; } = new(); // 2026-11-17-f9b0d
    public HoldsConfig Holds { get; set; } = new(); // 2026-11-23-31dci
    public PocsConfig Pocs { get; set; } = new(); // 2026-11-23-933da
    public ThemeConfig Theme { get; set; } = new(); // 2026-12-03-2ab4b
}
