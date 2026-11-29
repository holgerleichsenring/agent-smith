namespace AgentSmith.Server.Mcp.Tools.Admin;

/// <summary>2026-11-29-c7c2e: a run's raw records — the stored run, its model calls and its events — as the admin reads them.</summary>
internal sealed class InspectRunTool : IMcpToolDefinition
{
    private const string Run = "/api/admin/runs/{runId}";

    public McpTool Tool { get; } = new(
        "inspect_run",
        "Reads a run's raw records: the stored run with steps and decisions, its model calls (prompt ids, tokens, cost) and "
        + "its events, masked. read_state runs gives run ids; the operator server's read_run prompt opens a call's prompt.",
        "aspect",
        [
            McpToolParameters.Aspect("What to read of the run."),
            new("run_id", McpParameterType.String, "Run id, as read_state runs lists it."),
            new("after_id", McpParameterType.Integer, "calls: calls after this id, the last one of the previous page."),
            new("type", McpParameterType.String, "events: only events of this type."),
            new("step", McpParameterType.Integer, "events: only events of this step index."),
            new("after_seq", McpParameterType.Integer, "events: events after this sequence."),
            McpToolParameters.Limit,
        ],
        [
            On("raw", Run),
            On("calls", $"{Run}/calls", McpArgument.Query("after_id"), McpArgument.Query("limit")),
            On("events", $"{Run}/events", McpArgument.Query("type"), McpArgument.Query("step"),
                McpArgument.Query("after_seq"), McpArgument.Query("limit")),
        ]);

    private static McpBinding On(string aspect, string template, params McpArgument[] more) =>
        McpBinding.Get(aspect, template, [McpArgument.Path("run_id", "runId"), .. more]);
}
