namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: where a bound argument travels in the route's request. 2026-11-29-c7c2c: <see cref="WholeBody"/> is
/// the caller's value as the entire body, for a route that reads a JSON array rather than an object.
/// </summary>
internal enum McpArgumentSource
{
    Path,
    Query,
    Body,
    WholeBody,
}
