namespace AgentSmith.Server.Mcp.Tools.Admin;

/// <summary>2026-11-29-c7c2e: any Work it out conversation's transcript; each read is recorded for its owner (c7c2d).</summary>
internal sealed class ReadTranscriptTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_transcript",
        "Reads any Work it out conversation's transcript, masked. Each read is recorded and shown to the conversation's "
        + "owner. The operator server's find kind=conversation and read_ticket design_dialog give session ids.",
        Selector: null,
        [new("session_id", McpParameterType.String, "Session id of the conversation.")],
        [McpBinding.Get(null, "/api/admin/conversations/{sessionId}/transcript", McpArgument.Path("session_id", "sessionId"))]);
}
