using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Tools;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using static AgentSmith.Tests.Server.Mcp.McpCallResolverTests;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2b: a path value that names a sibling route's literal segment would reach that route instead.</summary>
public sealed class McpRouteShadowTests
{
    private static readonly McpRouteShadow Shadow = new(new McpRouteMetadata(new DefaultEndpointDataSource(
        new[] { "/api/runs/{runId}", "/api/runs/spend", "/api/runs/{runId}/steps/{stepIndex:int}/events", "/api/series-runs/{id}" }
            .Select(Endpoint))));

    [Fact]
    public void Shadowing_AValueEqualToASiblingLiteral_NamesTheRouteItWouldReach()
    {
        Shadow.Shadowing(Run(new { aspect = "overview", run_id = "spend" })).Should().Be("/api/runs/spend");
        Shadow.Shadowing(Run(new { aspect = "overview", run_id = "SPEND" })).Should().Be("/api/runs/spend", "routing folds case");
    }

    [Fact]
    public void Shadowing_AnOrdinaryId_IsNone()
    {
        Shadow.Shadowing(Run(new { aspect = "overview", run_id = "2026-11-29T10-00-00-a001" })).Should().BeNull();
        Shadow.Shadowing(Run(new { aspect = "step_events", run_id = "spend", step_index = 1 })).Should().BeNull(
            "no sibling has a literal there");
    }

    private static McpCall Run(object arguments) => new McpCallResolver().Resolve(new ReadRunTool().Tool, Args(arguments)).Call!;

    private static RouteEndpoint Endpoint(string template) =>
        new(_ => Task.CompletedTask, RoutePatternFactory.Parse(template), 0,
            new EndpointMetadataCollection(new HttpMethodMetadata(["GET"])), template);
}
