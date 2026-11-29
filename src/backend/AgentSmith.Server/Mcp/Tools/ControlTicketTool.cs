namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2c: the ticket page's acts, one route each.</summary>
internal sealed class ControlTicketTool : IMcpToolDefinition
{
    private const string Ticket = "/api/tickets/{project}/{ticketId}";

    public McpTool Tool { get; } = new(
        "control_ticket",
        "The acts of the ticket page: close, reopen, derive specs, re-base, file a follow-up for a failed criterion, "
        + "mark landed by hand, set verdicts on defaults.",
        "action",
        [
            McpToolParameters.Action,
            McpToolParameters.Project,
            McpToolParameters.TicketId,
            new("note", McpParameterType.String, "close, landed_by_hand."),
            new("close_pull_requests", McpParameterType.Boolean, "close: its pull requests too."),
            new("close_on_tracker", McpParameterType.Boolean, "close: in the tracker too."),
            new("mode", McpParameterType.String, "derive_specs: preview writes nothing."),
            new("url", McpParameterType.String, "refresh_base: the pull request."),
            new("run_id", McpParameterType.String, "follow_up: the run."),
            new("spec_id", McpParameterType.String, "follow_up: the spec."),
            new("index", McpParameterType.Integer, "follow_up: the criterion index."),
            new("verdicts", McpParameterType.Array, "default_verdicts: {id, verdict, note} each."),
        ],
        [
            On("close", "close", McpArgument.Body("note"), McpArgument.Body("close_pull_requests", "closePullRequests"),
                McpArgument.Body("close_on_tracker", "closeOnTracker")),
            On("reopen", "reopen"),
            On("derive_specs", "derive-specs", McpArgument.Body("mode")),
            On("refresh_base", "refresh-base", McpArgument.Body("url")),
            On("follow_up", "follow-ups", McpArgument.Body("run_id", "runId"), McpArgument.Body("spec_id", "specId"),
                McpArgument.Body("index")),
            On("landed_by_hand", "landed-by-hand", McpArgument.Body("note")),
            On("default_verdicts", "defaults/verdicts", McpArgument.WholeBody("verdicts")),
        ],
        McpToolEffect.Act);

    private static McpBinding On(string action, string segment, params McpArgument[] more) =>
        McpBinding.Post(action, $"{Ticket}/{segment}",
            [McpArgument.Path("project"), McpArgument.Path("ticket_id", "ticketId"), .. more]);
}
