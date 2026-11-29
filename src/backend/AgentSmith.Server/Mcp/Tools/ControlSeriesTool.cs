namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2c: a series' controls — pause and resume its starts, start a member ticket.</summary>
internal sealed class ControlSeriesTool : IMcpToolDefinition
{
    private const string Act = "/api/spec-dialog/{dialogId}/series/{act}";

    public McpTool Tool { get; } = new(
        "control_series",
        "Pauses or resumes the starts of a series by its conversation dialog id, open as yours (work_it_out resume), "
        + "or starts a member ticket no run worked yet.",
        "action",
        [
            McpToolParameters.Action,
            new("dialog_id", McpParameterType.String, "pause, resume: the series conversation."),
            McpToolParameters.SeriesId,
            McpToolParameters.TicketId,
        ],
        [
            McpBinding.Post("pause", Act, Dialog, McpArgument.Fixed(McpArgumentSource.Path, "act", "pause")),
            McpBinding.Post("resume", Act, Dialog, McpArgument.Fixed(McpArgumentSource.Path, "act", "resume")),
            McpBinding.Post("start_ticket", "/api/series-runs/{id}/tickets/{ticketId}/start",
                McpArgument.Path("series_id", "id"), McpArgument.Path("ticket_id", "ticketId")),
        ],
        McpToolEffect.Act);

    private static McpArgument Dialog => McpArgument.Path("dialog_id", "dialogId");
}
