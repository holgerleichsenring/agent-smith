namespace AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

/// <summary>p0349: the config doc type names — the taxonomy keys stored in config_entity.type.</summary>
public static class ConfigDocTypes
{
    /// <summary>The fixed id every SINGLETON doc is stored under — a singleton has one row.</summary>
    public const string SingletonId = "default";

    public const string Agent = "agent";
    public const string Tracker = "tracker";
    public const string Connection = "connection";
    public const string Repo = "repo";
    public const string Project = "project";
    public const string McpServer = "mcp_server";
    public const string DesignSource = "design_source"; // 2026-10-01-7f7aa
    public const string Secret = "secret";
    public const string PipelineTrigger = "pipeline_trigger";

    /// <summary>2026-11-25-9992d: retired — no longer assembled; the feeds live on each project. Named for the data
    /// migration that moves a stored singleton onto the projects.</summary>
    public const string Registries = "registries";
    public const string Queue = "queue";
    public const string Skills = "skills";
    public const string PrimaryProvider = "primary_provider";
    public const string Limits = "limits";
    public const string PipelineDataFlow = "pipeline_data_flow";
    public const string Deployment = "deployment";
    public const string Sandbox = "sandbox";
    public const string Orchestrator = "orchestrator";
    public const string Dialogue = "dialogue";
    public const string Persistence = "persistence";
    public const string PipelineCostCap = "pipeline_cost_cap";
    public const string Trace = "trace";
    public const string SpecReview = "spec_review"; // 2026-10-13-8762g
    public const string Series = "series"; // 2026-10-13-8762u
    public const string Preconditions = "preconditions"; // 2026-11-16-f3fbc
    public const string BranchCleanup = "branch_cleanup"; // 2026-11-17-713ec
    public const string Tickets = "tickets"; // 2026-11-17-f9b0d
    public const string Holds = "holds"; // 2026-11-23-31dci
    public const string Pocs = "pocs"; // 2026-11-23-933da
    public const string Theme = "theme"; // 2026-12-03-2ab4b

    // 2026-08-25-1806: role names, their permission bundles and the two claims they are
    // read from — application configuration, not bootstrap.
    public const string RoleMapping = "role_mapping";
}
