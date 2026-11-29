namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: the run page — its overview and every panel and record it reads.</summary>
internal sealed class ReadRunTool : IMcpToolDefinition
{
    private const string Run = "/api/runs/{runId}";

    public McpTool Tool { get; } = new(
        "read_run",
        "Reads one run as its page shows it: overview, trail, steps and their events, decisions, specs, passes, compute, "
        + "acceptance, statistics, trace, prompts, deployment, measurement, dialog activity and documents. find kind=run "
        + "gives run ids; steps gives step indexes.",
        "aspect",
        [
            McpToolParameters.Aspect("What to read of the run."),
            new("run_id", McpParameterType.String, "Run id, as find kind=run lists it."),
            new("step_index", McpParameterType.Integer, "step_events: the step, as steps lists it."),
            new("spec_id", McpParameterType.String, "spec: the spec id, as specs lists it."),
            new("sequence", McpParameterType.Integer, "trace_entry: the entry's sequence, as trace lists it."),
            new("label", McpParameterType.String, "trace_entry: the entry's label, as trace lists it."),
            new("prompt_id", McpParameterType.String, "prompt: a call's prompt id, as statistics lists it."),
            new("ids", McpParameterType.String, "prompt_digest: comma-separated prompt ids from statistics."),
            new("name", McpParameterType.String, "document: result, plan, spec or analysis."),
            new("since_seq", McpParameterType.Integer, "trail, step_events: events after this sequence."),
            new("before_seq", McpParameterType.Integer, "step_events: events before this sequence."),
            new("after_seq", McpParameterType.Integer, "dialog_activity: entries after this sequence."),
            McpToolParameters.Limit,
        ],
        ReadRunBindings.All(Run));
}
