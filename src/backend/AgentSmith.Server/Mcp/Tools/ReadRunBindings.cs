namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: the routes of read_run's aspects, one each.</summary>
internal static class ReadRunBindings
{
    internal static IReadOnlyList<McpBinding> All(string run) =>
    [
        On("overview", run),
        On("trail", $"{run}/trail", McpArgument.Query("since_seq", "sinceSeq")),
        On("steps", $"{run}/steps"),
        On("step_events", $"{run}/steps/{{stepIndex:int}}/events", McpArgument.Path("step_index", "stepIndex"),
            McpArgument.Query("since_seq", "sinceSeq"), McpArgument.Query("before_seq", "beforeSeq"), McpArgument.Query("limit")),
        On("decisions", $"{run}/decisions", McpArgument.Query("limit")),
        On("specs", $"{run}/specs"),
        On("spec", $"{run}/specs/{{specId}}", McpArgument.Path("spec_id", "specId")),
        On("passes", $"{run}/passes"),
        On("compute", $"{run}/compute"),
        On("acceptance", $"{run}/acceptance"),
        On("statistics", $"{run}/statistics"),
        On("trace", $"{run}/trace"),
        On("trace_entry", $"{run}/trace/{{sequence:int}}/{{label}}", McpArgument.Path("sequence"), McpArgument.Path("label")),
        On("prompt", $"{run}/prompts/{{promptId}}", McpArgument.Path("prompt_id", "promptId")),
        On("prompt_digest", $"{run}/prompts/digest", McpArgument.Query("ids")),
        On("deployment", $"{run}/deployment"),
        On("measurement", $"{run}/measurement"),
        On("dialog_activity", $"{run}/dialog-activity", McpArgument.Query("after_seq", "afterSeq"), McpArgument.Query("limit")),
        On("document", $"{run}/documents/{{name}}", McpArgument.Path("name")),
    ];

    private static McpBinding On(string aspect, string template, params McpArgument[] more) =>
        McpBinding.Get(aspect, template, [McpArgument.Path("run_id", "runId"), .. more]);
}
