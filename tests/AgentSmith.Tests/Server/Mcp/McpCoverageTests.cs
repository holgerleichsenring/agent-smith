using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: the route list is the inventory. Every route of the run, ticket, series, conversation,
/// project, pull-request, deployment and delivery areas is bound to a tool and enum value of /api/mcp, or carries a
/// named reason here — so a new route without either fails. 2026-11-29-c7c2c: the act routes joined, every method.
/// </summary>
[Trait("TestProcess", "env-3")]
[Collection(EnvVarCollection.Name)]
public sealed class McpCoverageTests
{
    private static readonly string[] Areas =
    [
        "/api/runs", "/api/tickets", "/api/series-runs", "/api/spec-dialog", "/api/projects",
        "/api/pull-requests", "/api/deployments", "/api/delivery",
    ];

    private const string Chart = "an installation chart; joins with the later series that binds the charts";
    private const string Picker = "a Work it out picker's id lookup; joins with the later series that binds the picker";
    private const string Upload = "a conversation upload; joins with the later series that binds uploads";
    private const string Mock = "a page and an image for a browser; read_conversation view names them";
    private const string Deletion = "run deletion; joins with the later series that binds it";

    private static readonly IReadOnlyDictionary<string, string> Reasons = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["GET /api/series-runs/count"] = "the rail's badge; find kind=series answers the rows",
        ["GET /api/runs/spend"] = Chart,
        ["GET /api/runs/expectations/metrics"] = Chart,
        ["GET /api/spec-dialog/tickets/{ticketId}"] = Picker,
        ["GET /api/spec-dialog/tickets/resolve"] = Picker,
        ["GET /api/spec-dialog/conversations/{sessionId}/mocks/{specId}/{version:int}/html"] = Mock,
        ["GET /api/spec-dialog/conversations/{sessionId}/mocks/{specId}/{version:int}/shot"] = Mock,
        ["GET /api/spec-dialog/images/{imageId:long}"] = Upload,
        ["GET /api/spec-dialog/references"] = Upload,
        ["GET /api/spec-dialog/references/hashes"] = Upload,
        ["GET /api/spec-dialog/references/{setId}/files"] = Upload,
        ["GET /api/spec-dialog/references/{setId}/files/content"] = Upload,
        ["GET /api/spec-dialog/references/{setId}/files/preview"] = Upload,
        ["POST /api/spec-dialog/images"] = Upload,
        ["DELETE /api/spec-dialog/images/{imageId:long}"] = Upload,
        ["POST /api/spec-dialog/references"] = Upload,
        ["DELETE /api/spec-dialog/references/{setId}"] = Upload,
        ["DELETE /api/spec-dialog/references/{setId}/files"] = Upload,
        ["DELETE /api/runs"] = Deletion,
        ["DELETE /api/runs/{runId}"] = Deletion,
        ["PUT /api/projects/{name}/secrets"] = "a secret value is typed in the dashboard only; no MCP tool carries one", // 9f35a
    };

    [Fact]
    public void McpCoverage_EveryOperatorAreaRoute_IsBoundOrHasANamedReason()
    {
        var bound = OperatorCatalog.Bindings(OperatorCatalog.Composed())
            .Select(b => $"{b.Binding.Method} {b.Binding.Template}").ToHashSet(StringComparer.Ordinal);

        var uncovered = AreaRoutes().Where(route => !bound.Contains(route) && !Reasons.ContainsKey(route)).ToList();

        uncovered.Should().BeEmpty("bind each route to a tool and enum value, or name why no tool reads it");
    }

    [Fact]
    public void McpCoverage_EveryNamedReason_IsAMappedUnboundRoute()
    {
        var bound = OperatorCatalog.Bindings(OperatorCatalog.Composed())
            .Select(b => $"{b.Binding.Method} {b.Binding.Template}").ToHashSet(StringComparer.Ordinal);

        Reasons.Keys.Should().BeSubsetOf(AreaRoutes(), "a reason names a route that exists");
        Reasons.Keys.Should().NotIntersectWith(bound, "a bound route needs no reason");
    }

    private static IReadOnlyList<string> AreaRoutes() =>
        [.. OperatorCatalog.Routes()
            .Where(r => Areas.Any(area => r.Pattern == area || r.Pattern.StartsWith(area + "/", StringComparison.Ordinal)))
            .Select(r => $"{r.Method} {r.Pattern}")];
}
