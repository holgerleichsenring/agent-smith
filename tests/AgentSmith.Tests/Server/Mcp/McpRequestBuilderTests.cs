using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Tools;
using FluentAssertions;
using static AgentSmith.Tests.Server.Mcp.McpCallResolverTests;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2b: the request a resolved call makes — path filled and escaped, query and fixed values set.</summary>
public sealed class McpRequestBuilderTests
{
    private static readonly Uri Server = new("http://127.0.0.1:5000/");

    [Fact]
    public void Build_NeedsMe_SendsTheFixedBucketAndTheFlag()
    {
        var request = Build(new NeedsMeTool().Tool, new { include_admin_holds = true, limit = 3 });

        request.Method.Should().Be(HttpMethod.Get);
        request.RequestUri!.ToString().Should().Be("http://127.0.0.1:5000/api/tickets?bucket=needs_you&limit=3&holds=admin");
    }

    [Fact]
    public void Build_AFlagLeftFalse_SendsNothing()
    {
        Build(new NeedsMeTool().Tool, new { include_admin_holds = false }).RequestUri!.Query.Should().Be("?bucket=needs_you");
    }

    [Fact]
    public void Build_PathValues_AreEscapedIntoTheirSegments()
    {
        var request = Build(new ReadTicketTool().Tool, new { aspect = "series", project = "team/alpha", ticket_id = "T 1", run_id = "r1" });

        request.RequestUri!.AbsoluteUri.Should().Be("http://127.0.0.1:5000/api/tickets/team%2Falpha/T%201/series?runId=r1");
    }

    [Fact]
    public void Build_AConstrainedPathParameter_IsFilled()
    {
        var request = Build(new ReadRunTool().Tool, new { aspect = "step_events", run_id = "r", step_index = 2, limit = 10 });

        request.RequestUri!.PathAndQuery.Should().Be("/api/runs/r/steps/2/events?limit=10");
    }

    [Fact]
    public void Build_ABodyArgument_KeepsItsJsonType()
    {
        var tool = new McpTool("t", "d", null, [], [new McpBinding(null, "POST", "/api/x",
            [McpArgument.Body("count"), McpArgument.Fixed(McpArgumentSource.Body, "kind", "k")])]);

        var request = Build(tool, new { count = 2 });

        request.Content!.ReadAsStringAsync().Result.Should().Be("{\"count\":2,\"kind\":\"k\"}");
    }

    private static HttpRequestMessage Build(McpTool tool, object arguments) =>
        new McpRequestBuilder().Build(new McpCallResolver().Resolve(tool, Args(arguments)).Call!, Server);
}
