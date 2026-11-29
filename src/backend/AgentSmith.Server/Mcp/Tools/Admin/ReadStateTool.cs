namespace AgentSmith.Server.Mcp.Tools.Admin;

/// <summary>
/// 2026-11-29-c7c2e: the installation's state — the run list, leases, the capacity queue, this replica's health, the
/// admin holds, the configuration, its settings and the secret names — one aspect per route.
/// </summary>
internal sealed class ReadStateTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_state",
        "Reads the installation's state: runs, active run leases, the capacity queue, health of the replica that answers, "
        + "admin holds, the configuration, its settings types and one settings document, and the secret names (no values).",
        "aspect",
        [
            McpToolParameters.Aspect("What to read of the installation."),
            new("project", McpParameterType.String, "runs: only this project's runs."),
            new("status", McpParameterType.String, "runs: only runs with this status."),
            new("before_id", McpParameterType.String, "runs: runs older than this id, the last one of the previous page."),
            McpToolParameters.Limit,
            new("type", McpParameterType.String, "settings: the settings type, as settings_types lists it."),
        ],
        [
            McpBinding.Get("runs", "/api/admin/runs", McpArgument.Query("project"), McpArgument.Query("status"),
                McpArgument.Query("before_id"), McpArgument.Query("limit")),
            McpBinding.Get("active_runs", "/api/admin/active-runs"),
            McpBinding.Get("capacity_queue", "/api/admin/capacity-queue"),
            McpBinding.Get("health", "/api/admin/health"),
            McpBinding.Get("admin_holds", "/api/holds/admin"),
            McpBinding.Get("config", "/api/config"),
            McpBinding.Get("settings_types", "/api/config/settings"),
            McpBinding.Get("settings", "/api/config/settings/{type}", McpArgument.Path("type")),
            McpBinding.Get("secret_names", "/api/config/secret-values"),
        ]);
}
