namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// Root configuration model. Built by the loader from raw YAML plus the
/// catalog resolver — never directly bound by YamlDotNet.
///
/// Projects expose <see cref="ResolvedProject"/>: catalog references
/// (agent/tracker/repos) are already materialized to records by the time
/// any consumer sees this object.
/// </summary>
public sealed class AgentSmithConfig
{
    public Dictionary<string, AgentConfig> Agents { get; init; } = new();
    public Dictionary<string, RepoConnection> Repos { get; init; } = new();
    // p0281a: git-host connections — repos are discovered under these and selected by glob.
    public Dictionary<string, ResolvedConnection> Connections { get; init; } = new();
    public Dictionary<string, TrackerConnection> Trackers { get; init; } = new();
    public PipelineTriggerMap PipelineTriggers { get; init; } = PipelineTriggerMap.Empty;
    public Dictionary<string, ResolvedProject> Projects { get; init; } = new();
    public IReadOnlyDictionary<string, string> Secrets { get; init; } = new Dictionary<string, string>();
    /// <summary>2026-11-18-78efb: secrets with no environment value whose stored value cannot be opened, with why.</summary>
    public IReadOnlyDictionary<string, string> UnreadableSecrets { get; init; } = new Dictionary<string, string>();
    /// <summary>2026-11-30-9f35a: each project's own stored values, project -> NAME -> value; never in Secrets.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ProjectSecrets { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>();
    /// <summary>2026-11-30-9f35a: project -> NAME -> why its stored value cannot be opened, naming no value.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ProjectUnreadableSecrets { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>();

    public QueueConfig Queue { get; init; } = new();
    public SkillsConfig Skills { get; init; } = new();
    public string? PrimaryProvider { get; init; }
    public LoopLimitsConfig Limits { get; init; } = new();
    public PipelineCostCapConfig PipelineCostCap { get; init; } = new();
    public PipelineDataFlowConfig PipelineDataFlow { get; init; } = new();
    public SandboxGlobalConfig Sandbox { get; init; } = new();
    public OrchestratorGlobalConfig Orchestrator { get; init; } = new();
    // p0327: hybrid-wait tuning for human dialogue (hot window + approval timeout).
    public DialogueGlobalConfig Dialogue { get; init; } = new();
    // The server's relational system-of-record (sqlite default). CLI ignores it.
    public PersistenceConfig Persistence { get; init; } = new();

    /// <summary>p0423: whether a run records its conversation, not only its numbers.</summary>
    public TraceConfig Trace { get; init; } = new();
    public SpecReviewConfig SpecReview { get; init; } = new(); // 2026-10-13-8762g
    public SeriesConfig Series { get; init; } = new(); // 2026-10-13-8762u
    public PreconditionsConfig Preconditions { get; init; } = new(); // 2026-11-16-f3fbc
    public BranchCleanupConfig BranchCleanup { get; init; } = new(); // 2026-11-17-713ec
    public TicketsConfig Tickets { get; init; } = new(); // 2026-11-17-f9b0d
    public HoldsConfig Holds { get; init; } = new(); // 2026-11-23-31dci
    public PocsConfig Pocs { get; init; } = new(); // 2026-11-23-933da
    public ThemeConfig Theme { get; init; } = new(); // 2026-12-03-2ab4b

    /// <summary>
    /// Empty placeholder. Used by DI default registration when no real config
    /// has been loaded yet (composition roots later replace it with the
    /// loader's output).
    /// </summary>
    public static AgentSmithConfig Empty() => new();
}
