namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: the run page — its overview and every panel and record it reads.</summary>
internal sealed class ReadRunTool : IMcpToolDefinition
{
    private const string Run = "/api/runs/{runId}";

    public McpTool Tool { get; } = new(
        "read_run",
        "Reads one run as its page shows it, one panel or record per aspect. find kind=run gives run ids.",
        "aspect",
        [
            McpToolParameters.Aspect,
            McpToolParameters.RunId,
            new("step_index", McpParameterType.Integer, "step_events: from steps."),
            new("spec_id", McpParameterType.String, "spec: from specs."),
            new("sequence", McpParameterType.Integer, "trace_entry: from trace."),
            new("label", McpParameterType.String, "trace_entry: from trace."),
            new("prompt_id", McpParameterType.String, "prompt: from statistics."),
            new("ids", McpParameterType.String, "prompt_digest: comma-separated, from statistics."),
            new("name", McpParameterType.String, "document: result, plan, spec or analysis."),
            new("since_seq", McpParameterType.Integer, "trail, step_events: events after this sequence."),
            new("before_seq", McpParameterType.Integer, "step_events: events before this sequence."),
            new("after_seq", McpParameterType.Integer, "dialog_activity: entries after this sequence."),
            McpToolParameters.Limit,
        ],
        ReadRunBindings.All(Run));
}
