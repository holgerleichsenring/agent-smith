using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: the route list is the inventory. Every read route of the run, ticket, series, conversation,
/// project, pull-request, deployment and delivery areas is bound to a tool and enum value of /api/mcp, or carries a
/// named reason here — so a new route without either fails. The act routes of these areas join with
/// 2026-11-29-c7c2c, which binds them.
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
    };

    [Fact]
    public void McpCoverage_EveryOperatorAreaRoute_IsBoundOrHasANamedReason()
    {
        var bound = OperatorCatalog.Bindings(OperatorCatalog.Composed())
            .Select(b => $"{b.Binding.Method} {b.Binding.Template}").ToHashSet(StringComparer.Ordinal);

        var uncovered = AreaReadRoutes().Where(route => !bound.Contains(route) && !Reasons.ContainsKey(route)).ToList();

        uncovered.Should().BeEmpty("bind each route to a tool and enum value, or name why no tool reads it");
    }

    [Fact]
    public void McpCoverage_EveryNamedReason_IsAMappedUnboundRoute()
    {
        var bound = OperatorCatalog.Bindings(OperatorCatalog.Composed())
            .Select(b => $"{b.Binding.Method} {b.Binding.Template}").ToHashSet(StringComparer.Ordinal);

        Reasons.Keys.Should().BeSubsetOf(AreaReadRoutes(), "a reason names a route that exists");
        Reasons.Keys.Should().NotIntersectWith(bound, "a bound route needs no reason");
    }

    private static IReadOnlyList<string> AreaReadRoutes() =>
        [.. OperatorCatalog.Routes()
            .Where(r => r.Method == "GET" && Areas.Any(area => r.Pattern == area || r.Pattern.StartsWith(area + "/", StringComparison.Ordinal)))
            .Select(r => $"{r.Method} {r.Pattern}")];
}
