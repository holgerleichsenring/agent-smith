namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2c: the series page's merge of a ticket's green pull request — it lands code.</summary>
internal sealed class MergeTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "merge",
        "Merges the pull request of a series ticket, as the series page does; this lands code. A refusal says why.",
        Selector: null,
        [McpToolParameters.SeriesId, McpToolParameters.TicketId],
        [
            McpBinding.Post(null, "/api/series-runs/{id}/tickets/{ticketId}/merge",
                McpArgument.Path("series_id", "id"), McpArgument.Path("ticket_id", "ticketId")),
        ],
        McpToolEffect.Act);
}
