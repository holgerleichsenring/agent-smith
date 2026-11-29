namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: the arguments several operator tools share, described once; 2026-11-29-c7c2c: the acts' too.</summary>
internal static class McpToolParameters
{
    internal static McpParameter Project { get; } =
        new("project", McpParameterType.String, "Project name.");

    internal static McpParameter TicketId { get; } =
        new("ticket_id", McpParameterType.String, "Ticket id.");

    internal static McpParameter Limit { get; } = new("limit", McpParameterType.Integer, "Rows per page.");

    internal static McpParameter RunId { get; } = new("run_id", McpParameterType.String, "Run id.");

    internal static McpParameter SeriesId { get; } =
        new("series_id", McpParameterType.String, "Series id.");

    internal static McpParameter DialogId { get; } =
        new("dialog_id", McpParameterType.String, "Dialog id.");

    internal static McpParameter Text { get; } = new("text", McpParameterType.String, "What you say.");

    // A selector is offered as its enum; the tool's description says what its values do.
    internal static McpParameter Action { get; } = new("action", McpParameterType.String, string.Empty);

    internal static McpParameter Kind { get; } = new("kind", McpParameterType.String, string.Empty);

    internal static McpParameter Aspect { get; } = new("aspect", McpParameterType.String, string.Empty);
}
