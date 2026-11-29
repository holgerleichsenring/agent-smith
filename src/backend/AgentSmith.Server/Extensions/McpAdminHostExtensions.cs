using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Tools.Admin;
using AgentSmith.Server.Security;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-29-c7c2e: the admin MCP endpoint, /api/mcp/admin — the same host, invoker and renderer as /api/mcp, serving
/// the admin catalog, which <see cref="McpCatalogKey"/> on the endpoint selects per request. The endpoint needs
/// admin.assistant, so an operator's agent never lists an admin tool and a client adds this server on purpose.
/// </summary>
internal static class McpAdminHostExtensions
{
    internal const string EndpointPath = "/api/mcp/admin";

    // The admin catalog, in the order tools/list offers it.
    internal static IServiceCollection AddAdminTools(this IServiceCollection services)
    {
        services.AddKeyedSingleton<IMcpToolDefinition, InspectRunTool>(McpCatalogKey.Admin)
            .AddKeyedSingleton<IMcpToolDefinition, ReadStateTool>(McpCatalogKey.Admin)
            .AddKeyedSingleton<IMcpToolDefinition, ReadSeriesRecordTool>(McpCatalogKey.Admin)
            .AddKeyedSingleton<IMcpToolDefinition, ReadTranscriptTool>(McpCatalogKey.Admin)
            .AddKeyedSingleton<IMcpToolDefinition, ReadLivePullRequestTool>(McpCatalogKey.Admin)
            .AddKeyedSingleton<IMcpToolDefinition, RepairTool>(McpCatalogKey.Admin); // 2026-11-29-c7c2f
        services.AddKeyedSingleton(McpCatalogKey.Admin, (sp, key) =>
            new McpToolCatalog(sp.GetKeyedServices<IMcpToolDefinition>(key)));
        return services;
    }

    internal static WebApplication MapMcpAdminEndpoint(this WebApplication app)
    {
        app.MapMcp(EndpointPath).Needs(Permissions.AdminAssistant).ExcludeFromDescription()
            .WithMetadata(new McpCatalogKey(McpCatalogKey.Admin));
        app.MapMcpManifest(EndpointPath, McpCatalogKey.Admin, Permissions.AdminAssistant); // 2026-11-29-c7c2g
        return app;
    }
}
