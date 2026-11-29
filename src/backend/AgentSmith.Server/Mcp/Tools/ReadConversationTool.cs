namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: an open Work it out conversation — the view, its series and the work it filed.</summary>
internal sealed class ReadConversationTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_conversation",
        "Reads an open Work it out conversation of yours, a series chat included: the conversation view, the series it "
        + "leads, and the tickets and runs it filed. find kind=conversation and read_ticket design_dialog give the ids.",
        "aspect",
        [
            McpToolParameters.Aspect("What to read of the conversation."),
            new("dialog_id", McpParameterType.String, "Dialog id of the open conversation."),
        ],
        [
            McpBinding.Get("view", "/api/spec-dialog/{dialogId}", McpArgument.Path("dialog_id", "dialogId")),
            McpBinding.Get("series", "/api/spec-dialog/{dialogId}/series", McpArgument.Path("dialog_id", "dialogId")),
            McpBinding.Get("filed_work", "/api/spec-dialog/{dialogId}/filed-work", McpArgument.Path("dialog_id", "dialogId")),
        ]);
}
