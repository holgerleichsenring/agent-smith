using AgentSmith.Server.Extensions;
using AgentSmith.Server.Mcp;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2e: the admin catalog as the composition registers it.</summary>
internal static class AdminCatalog
{
    public static McpToolCatalog Composed()
    {
        var services = new ServiceCollection();
        services.AddMcpHost();
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredKeyedService<McpToolCatalog>(McpCatalogKey.Admin);
    }
}
