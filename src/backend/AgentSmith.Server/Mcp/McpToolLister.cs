using System.Security.Claims;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: tools/list — the catalog's tools this caller may use, described. 2026-11-29-c7c2g: each with its
/// published hash in _meta.
/// </summary>
internal sealed class McpToolLister(McpToolVisibility visibility, McpToolSchema schema, McpToolHash hash)
{
    public ListToolsResult List(ClaimsPrincipal user, McpToolCatalog catalog) =>
        new() { Tools = [.. catalog.Tools.Where(tool => visibility.Shows(user, tool)).Select(Published)] };

    private Tool Published(McpTool tool)
    {
        var described = schema.Describe(tool);
        described.Meta = new JsonObject { [McpToolHash.MetaKey] = hash.Of(tool) };
        return described;
    }
}
