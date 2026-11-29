namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: the series page — its overview, its changes and its measurement.</summary>
internal sealed class ReadSeriesTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_series",
        "Reads one series as its page shows it: the overview of its tickets and runs, the changes it made, and its "
        + "measurement. find kind=series gives the ids.",
        "aspect",
        [
            McpToolParameters.Aspect("What to read of the series."),
            new("series_id", McpParameterType.String, "Series id, as find kind=series lists it."),
        ],
        [
            McpBinding.Get("overview", "/api/series-runs/{id}", McpArgument.Path("series_id", "id")),
            McpBinding.Get("changes", "/api/series-runs/{id}/changes", McpArgument.Path("series_id", "id")),
            McpBinding.Get("measurement", "/api/series-runs/{id}/measurement", McpArgument.Path("series_id", "id")),
        ]);
}
