namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2c: Work it out's own acts — open, resume, delete a conversation, ratify a mock.</summary>
internal sealed class WorkItOutTool : IMcpToolDefinition
{
    private const string Conversation = "/api/spec-dialog/conversations/{sessionId}";

    public McpTool Tool { get; } = new(
        "work_it_out",
        "open: a conversation on a dialog id you mint. resume: moves a past one onto your dialog id, closing it where "
        + "open, in a tab of a person too; refused while it waits for an answer or is mid-turn. delete. ratify_mock.",
        "action",
        [
            McpToolParameters.Action,
            new("dialog_id", McpParameterType.String, "open: one you mint; resume: where to move it."),
            new("text", McpParameterType.String, "open: the first message."),
            McpToolParameters.Project,
            new("ticket_id", McpParameterType.String, "open: a ticket to work on."),
            new("session_id", McpParameterType.String, "Session id, from find kind=conversation."),
            new("spec_id", McpParameterType.String, "ratify_mock: the spec."),
            new("version", McpParameterType.Integer, "ratify_mock: the version."),
        ],
        [
            McpBinding.Post("open", "/api/spec-dialog/messages", McpArgument.Body("dialog_id", "dialogId"),
                McpArgument.Body("text"), McpArgument.Body("project"), McpArgument.Body("ticket_id", "ticketId")),
            McpBinding.Post("resume", $"{Conversation}/resume", Session, McpArgument.Body("dialog_id", "dialogId")),
            McpBinding.Delete("delete", Conversation, Session),
            McpBinding.Post("ratify_mock", $"{Conversation}/mocks/{{specId}}/ratify", Session,
                McpArgument.Path("spec_id", "specId"), McpArgument.Body("version")),
        ],
        McpToolEffect.Act);

    private static McpArgument Session => McpArgument.Path("session_id", "sessionId");
}
