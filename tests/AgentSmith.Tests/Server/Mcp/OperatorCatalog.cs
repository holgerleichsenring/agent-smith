using AgentSmith.Server.Extensions;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.TestHelpers;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: the operator catalog as the composition registers it, and the route table the host maps — read
/// with the dashboard gate pinned on, since the gate is read from the process.
/// </summary>
internal static class OperatorCatalog
{
    private const string GateEnvVar = "AGENTSMITH_UI_API_ENABLED";

    public static McpToolCatalog Composed()
    {
        var services = new ServiceCollection();
        services.AddMcpHost();
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredKeyedService<McpToolCatalog>(McpCatalogKey.Operator);
    }

    public static IReadOnlyList<RouteFact> Routes()
    {
        var previous = Environment.GetEnvironmentVariable(GateEnvVar);
        Environment.SetEnvironmentVariable(GateEnvVar, "true");
        try
        {
            return ServerRouteTable.Facts(app =>
            {
                app.MapServerEndpoints();
                app.MapDashboardApi();
            });
        }
        finally { Environment.SetEnvironmentVariable(GateEnvVar, previous); }
    }

    public static IEnumerable<(McpTool Tool, McpBinding Binding)> Bindings(McpToolCatalog catalog) =>
        catalog.Tools.SelectMany(tool => tool.Bindings.Select(binding => (tool, binding)));
}
