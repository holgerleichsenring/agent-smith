namespace AgentSmith.Server.Mcp.Tools.Admin;

/// <summary>2026-11-29-c7c2e: a series run's stored record, as the store holds it.</summary>
internal sealed class ReadSeriesRecordTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_series_record",
        "Reads a series run's stored record whole: its state, tickets, open question, verdicts, the master's thread, its beat "
        + "and verify run ids, masked. "
        + "The operator server's find kind=series gives the ids.",
        Selector: null,
        [new("series_id", McpParameterType.String, "Series id, as find kind=series lists it.")],
        [McpBinding.Get(null, "/api/admin/series-runs/{id}/record", McpArgument.Path("series_id", "id"))]);
}
