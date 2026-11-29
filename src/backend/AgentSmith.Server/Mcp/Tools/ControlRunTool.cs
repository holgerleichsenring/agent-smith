namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2c: the run page's controls — cancel, retry, and judging an acceptance criterion.</summary>
internal sealed class ControlRunTool : IMcpToolDefinition
{
    private const string Run = "/api/runs/{runId}";

    public McpTool Tool { get; } = new(
        "control_run",
        "Cancels or retries a run, or records or withdraws your judgement of an acceptance criterion, as the run page "
        + "does. read_run acceptance lists the criteria.",
        "action",
        [
            McpToolParameters.Action,
            McpToolParameters.RunId,
            new("criterion", McpParameterType.String, "The criterion text."),
            new("machine_status", McpParameterType.String, "judge: what the run said."),
            new("human_status", McpParameterType.String, "judge: yours, another of met, unmet, not_applicable, unproven."),
            new("reason", McpParameterType.String, "judge: why."),
        ],
        [
            McpBinding.Post("cancel", $"{Run}/cancel", RunPath),
            McpBinding.Post("retry", $"{Run}/retry", RunPath),
            McpBinding.Post("judge", $"{Run}/judgements", RunPath, McpArgument.Body("criterion"),
                McpArgument.Body("machine_status", "machineStatus"), McpArgument.Body("human_status", "humanStatus"),
                McpArgument.Body("reason")),
            McpBinding.Delete("withdraw_judgement", $"{Run}/judgements", RunPath, McpArgument.Query("criterion")),
        ],
        McpToolEffect.Act);

    private static McpArgument RunPath => McpArgument.Path("run_id", "runId");
}
