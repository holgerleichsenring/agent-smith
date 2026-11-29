using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: configures the stateless server of one MCP request — the catalog its endpoint names
/// (<see cref="McpCatalogKey"/>) and the list and call handlers over that catalog, for this request's caller.
/// </summary>
internal sealed class McpSessionSetup(McpToolLister lister, McpToolCaller caller)
{
    public Task ConfigureAsync(HttpContext http, McpServerOptions options, CancellationToken cancellationToken)
    {
        var key = http.GetEndpoint()?.Metadata.GetMetadata<McpCatalogKey>()
            ?? throw new InvalidOperationException("An MCP endpoint is mapped without the catalog it serves.");
        var catalog = http.RequestServices.GetRequiredKeyedService<McpToolCatalog>(key.Name);
        options.Capabilities ??= new ServerCapabilities();
        options.Capabilities.Tools ??= new ToolsCapability();
        options.Handlers.ListToolsHandler = (_, _) => ValueTask.FromResult(lister.List(http.User, catalog));
        options.Handlers.CallToolHandler = (request, token) =>
            new ValueTask<CallToolResult>(caller.CallAsync(http, catalog, request.Params!, token));
        return Task.CompletedTask;
    }
}
