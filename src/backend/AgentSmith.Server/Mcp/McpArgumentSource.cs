namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: where a bound argument travels in the route's request.</summary>
internal enum McpArgumentSource
{
    Path,
    Query,
    Body,
}
