namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: the dashboard's lists, one kind per list route.</summary>
internal sealed class FindTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "find",
        "Lists one kind of thing the dashboard lists: projects, series, tickets, runs, conversations, pull requests, "
        + "deployments, delivery, tracker tickets. Gives the run, ticket, series and conversation ids the read_ tools take.",
        "kind",
        [
            new("kind", McpParameterType.String, "What to list."),
            McpToolParameters.Project,
            new("bucket", McpParameterType.String, "ticket: needs_you, running, done and the other ticket list buckets."),
            new("cursor", McpParameterType.String, "ticket: next_cursor of the previous page."),
            new("before", McpParameterType.String, "run: finished runs older than this ISO timestamp."),
            McpToolParameters.Limit,
            new("include_system", McpParameterType.Boolean, "run: include the installation's own runs."),
            new("days", McpParameterType.Integer, "deployment: how many days back."),
            new("period", McpParameterType.String, "delivery: day, week or month."),
            new("period_offset", McpParameterType.Integer, "delivery: periods back from the current one."),
            new("query", McpParameterType.String, "tracker_ticket: the text to search the trackers for."),
        ],
        [
            McpBinding.GetPaged("project", "/api/projects"),
            McpBinding.GetPaged("series", "/api/series-runs", McpArgument.Query("project")),
            McpBinding.Get("ticket", "/api/tickets", McpArgument.Query("project"), McpArgument.Query("bucket"),
                McpArgument.Query("cursor"), McpArgument.Query("limit")),
            McpBinding.Get("run", "/api/runs", McpArgument.Query("before"), McpArgument.Query("limit"),
                McpArgument.Query("include_system", "includeSystem")),
            McpBinding.Get("conversation", "/api/spec-dialog/conversations", McpArgument.Query("limit")),
            McpBinding.GetPaged("pull_request", "/api/pull-requests"),
            McpBinding.Get("deployment", "/api/deployments", McpArgument.Query("days")),
            McpBinding.Get("delivery", "/api/delivery", McpArgument.Query("period"),
                McpArgument.Query("period_offset", "offset"), McpArgument.Query("project")),
            McpBinding.Get("tracker_ticket", "/api/spec-dialog/tickets/search", McpArgument.Query("query", "q")),
        ]);
}
