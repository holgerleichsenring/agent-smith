namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: the ticket page — its overview and each of its panels.</summary>
internal sealed class ReadTicketTool : IMcpToolDefinition
{
    private const string Ticket = "/api/tickets/{project}/{ticketId}";

    public McpTool Tool { get; } = new(
        "read_ticket",
        "Reads one ticket as its page shows it: overview, text, series, required tickets, reviews, defaults, "
        + "conversation, what approving would do, and its Work it out conversation. find kind=ticket and needs_me give "
        + "the project and ticket ids.",
        "aspect",
        [
            McpToolParameters.Aspect("What to read of the ticket."),
            McpToolParameters.Project,
            McpToolParameters.TicketId,
            new("fresh", McpParameterType.Boolean, "text: read the tracker now rather than the stored copy."),
            new("run_id", McpParameterType.String, "series: the run whose series to read."),
        ],
        [
            On("overview", Ticket),
            On("text", $"{Ticket}/text", McpArgument.Query("fresh")),
            On("series", $"{Ticket}/series", McpArgument.Query("run_id", "runId")),
            On("requires", $"{Ticket}/requires"),
            On("reviews", $"{Ticket}/reviews"),
            On("defaults", $"{Ticket}/defaults"),
            On("conversation", $"{Ticket}/conversation"),
            On("approval_preview", $"{Ticket}/approval-preview"),
            On("design_dialog", "/api/spec-dialog/tickets/{project}/{ticketId}"),
        ]);

    private static McpBinding On(string aspect, string template, params McpArgument[] more) =>
        McpBinding.Get(aspect, template, [McpArgument.Path("project"), McpArgument.Path("ticket_id", "ticketId"), .. more]);
}
