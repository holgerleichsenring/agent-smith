using System.Security.Claims;
using ModelContextProtocol.Protocol;

namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: tools/list — the catalog's tools this caller may use, described.</summary>
internal sealed class McpToolLister(McpToolVisibility visibility, McpToolSchema schema)
{
    public ListToolsResult List(ClaimsPrincipal user, McpToolCatalog catalog) =>
        new() { Tools = [.. catalog.Tools.Where(tool => visibility.Shows(user, tool)).Select(schema.Describe)] };
}
