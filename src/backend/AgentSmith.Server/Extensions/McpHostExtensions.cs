using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Tools;
using AgentSmith.Server.Security;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-29-c7c2b: the MCP host. Stateless Streamable HTTP, so any replica answers any call; mapped inside the
/// dashboard API under /api, where the ingress, the dashboard's rewrites, CORS and the authentication pipeline
/// already reach. A tool is a binding to one of the server's own routes, called with the caller's credential.
/// </summary>
internal static class McpHostExtensions
{
    internal static IServiceCollection AddMcpHost(this IServiceCollection services)
    {
        services.AddMcpServer().WithHttpTransport(o =>
        {
            o.Stateless = true;
            o.ConfigureSessionOptions = (http, options, token) =>
                http.RequestServices.GetRequiredService<McpSessionSetup>().ConfigureAsync(http, options, token);
        });
        services.AddHttpClient(McpRouteInvoker.ClientName, c => c.Timeout = Timeout.InfiniteTimeSpan);
        services.AddSingleton<McpRouteMetadata>().AddSingleton<McpToolVisibility>().AddSingleton<McpToolSchema>()
            .AddSingleton<McpToolLister>().AddSingleton<McpCallResolver>().AddSingleton<McpRequestBuilder>()
            .AddSingleton<McpServerAddress>().AddSingleton<McpRouteInvoker>().AddSingleton<McpJsonCompactor>()
            .AddSingleton<McpArrayPager>().AddSingleton<McpResultRenderer>().AddSingleton<McpToolCaller>()
            .AddSingleton<McpRouteShadow>().AddSingleton<McpSessionSetup>().AddSingleton<McpResourceMetadata>()
            .AddSingleton<McpResourceChallenge>().AddSingleton<McpBindingText>().AddSingleton<McpToolHash>().AddSingleton<McpManifest>();
        return services.AddOperatorTools().AddAdminTools();
    }

    internal static WebApplication MapMcpEndpoints(this WebApplication app)
    {
        app.MapMcp(McpResourceMetadata.EndpointPath).Needs(Permissions.IdentityRead).ExcludeFromDescription()
            .WithMetadata(new McpCatalogKey(McpCatalogKey.Operator));
        app.MapMcpManifest(McpResourceMetadata.EndpointPath, McpCatalogKey.Operator, Permissions.IdentityRead);
        app.MapMcpAdminEndpoint();
        app.MapGet(McpResourceMetadata.DocumentPath, (McpResourceMetadata metadata) =>
                metadata.Document() is { } document ? Results.Json(document) : Results.NotFound())
            .ExcludeFromDescription()
            .Anonymous("an MCP client reads where to sign in before it holds a token");
        return app;
    }

    /// <summary>
    /// 2026-11-29-c7c2g: GET {endpoint}/manifest — the build identity and the hashes tools/list publishes to this
    /// caller, behind the endpoint's own permission.
    /// </summary>
    internal static void MapMcpManifest(this WebApplication app, string endpoint, string catalogKey, string permission) =>
        app.MapGet(endpoint + "/manifest", (HttpContext http, McpManifest manifest) => Results.Json(manifest.Of(
                http.User, http.RequestServices.GetRequiredKeyedService<McpToolCatalog>(catalogKey), endpoint, permission)))
            .Needs(permission).ExcludeFromDescription();

    // The operator catalog, in the order tools/list offers it.
    private static IServiceCollection AddOperatorTools(this IServiceCollection services)
    {
        services.AddKeyedSingleton<IMcpToolDefinition, NeedsMeTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, FindTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, ReadProjectTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, ReadSeriesTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, ReadTicketTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, ReadRunTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, ReadConversationTool>(McpCatalogKey.Operator)
            // 2026-11-29-c7c2c: the acts
            .AddKeyedSingleton<IMcpToolDefinition, SendMessageTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, AnswerTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, WorkItOutTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, ControlRunTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, ControlSeriesTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, MergeTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, ControlTicketTool>(McpCatalogKey.Operator)
            .AddKeyedSingleton<IMcpToolDefinition, ControlProjectTool>(McpCatalogKey.Operator);
        services.AddKeyedSingleton(McpCatalogKey.Operator, (sp, key) =>
            new McpToolCatalog(sp.GetKeyedServices<IMcpToolDefinition>(key)));
        return services;
    }
}
