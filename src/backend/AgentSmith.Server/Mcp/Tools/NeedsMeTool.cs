namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: Needs-you — the ticket list's needs_you bucket, as the dashboard's page reads it.</summary>
internal sealed class NeedsMeTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "needs_me",
        "The tickets waiting on you, as the Needs-you page shows them: open questions, approvals and holds. "
        + "Pages by cursor; read_ticket opens one.",
        Selector: null,
        [
            McpToolParameters.Project,
            new("cursor", McpParameterType.String, "next_cursor of the previous page."),
            McpToolParameters.Limit,
            new("include_admin_holds", McpParameterType.Boolean, "Add the admin holds, as an admin's Your move reads them."),
        ],
        [
            McpBinding.Get(null, "/api/tickets",
                McpArgument.Fixed(McpArgumentSource.Query, "bucket", "needs_you"),
                McpArgument.Query("project"), McpArgument.Query("cursor"), McpArgument.Query("limit"),
                McpArgument.Flag("include_admin_holds", "holds", "admin")),
        ]);
}
