namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: the two arguments a binding paged by the renderer takes, and the page size it defaults to.</summary>
internal static class McpOffsetPaging
{
    internal const string Offset = "offset";
    internal const string PageSize = "page_size";

    internal const int DefaultPageSize = 25; // not a limit: a schema default the caller overrides; every row stays reachable

    internal static IReadOnlyList<McpParameter> Parameters { get; } =
    [
        new(Offset, McpParameterType.Integer, "Index of the first row of the page; next_offset gives the next one."),
        new(PageSize, McpParameterType.Integer, "Rows per page.", DefaultPageSize),
    ];
}
