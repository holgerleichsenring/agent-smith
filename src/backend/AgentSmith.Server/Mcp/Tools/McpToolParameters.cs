namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: the arguments several operator tools share, described once.</summary>
internal static class McpToolParameters
{
    internal static McpParameter Project { get; } =
        new("project", McpParameterType.String, "Project name, as find kind=project lists it.");

    internal static McpParameter TicketId { get; } =
        new("ticket_id", McpParameterType.String, "Ticket id, as find kind=ticket lists it.");

    internal static McpParameter Limit { get; } = new("limit", McpParameterType.Integer, "Rows per page.");

    internal static McpParameter Aspect(string description) => new("aspect", McpParameterType.String, description);
}
