namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: who pages a bound route's answer. <see cref="Route"/>: the route itself, through the arguments it
/// takes, or nothing pages. <see cref="Offset"/>: the route answers one array and the renderer pages it by offset and
/// page_size, so every row the route answered is reachable and no other row appears.
/// </summary>
internal enum McpPaging
{
    Route,
    Offset,
}
