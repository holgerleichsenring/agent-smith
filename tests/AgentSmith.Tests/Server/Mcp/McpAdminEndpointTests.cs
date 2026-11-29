using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;
using static AgentSmith.Tests.Tickets.TicketStoreHarness;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2e: /api/mcp/admin over the real composition on an enforcing server — only admin.assistant reaches
/// it, it lists the admin catalog only, and each tool answers what its bound route answers for the same caller.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class McpAdminEndpointTests(McpAuthorityFixture fixture) : IClassFixture<McpAuthorityFixture>
{
    private const string Admin = McpAdminHostExtensions.EndpointPath;

    private static readonly string[] FiveTools =
        ["inspect_run", "read_state", "read_series_record", "read_transcript", "read_live_pull_request"];

    private static readonly string[] AdminTools = [.. FiveTools, "repair"]; // 2026-11-29-c7c2f

    [Fact]
    public async Task McpAdmin_AnAdmin_ListsTheFiveReadToolsAndRepair()
    {
        (await McpWire.ToolNamesAsync(await SendAsync(ListTools(Bearer(Admins))))).Should().Equal(AdminTools);
    }

    [Fact]
    public async Task McpAdmin_AnOperator_IsRefusedAtTheEndpoint()
    {
        var response = await SendAsync(ListTools(Bearer(AlphaTeam)));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, "an operator holds no admin.assistant");
    }

    [Fact]
    public async Task McpAdmin_APersonalAccessTokenWithoutAdminScope_IsRefused()
    {
        var act = await TokenAsync("act");
        var admin = await TokenAsync("admin");

        (await SendAsync(ListTools(act))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await McpWire.ToolNamesAsync(await SendAsync(ListTools(admin)))).Should().Equal(AdminTools);
    }

    [Fact]
    public async Task McpOperator_ToolsList_ListsNoAdminTool()
    {
        var names = await McpWire.ToolNamesAsync(await SendAsync(McpWire.ListTools(Bearer(Admins))));

        names.Should().NotBeEmpty().And.NotIntersectWith(AdminTools, "the admin catalog is served at /api/mcp/admin only");
    }

    [Fact]
    public async Task McpToolsList_Admin_StaysUnderItsCeiling()
    {
        const int ceiling = 5000;
        var tools = (await McpWire.ResultAsync(await SendAsync(ListTools(Bearer(Admins))))).GetProperty("tools");

        JsonSerializer.Serialize(tools).Length.Should().BeLessThan(ceiling,
            "every tools/list costs a client's context; trim a description before raising the ceiling");
    }

    [Fact]
    public async Task McpAdmin_AGlobalOperator_IsRefusedAtTheEndpoint()
    {
        var operatorToken = fixture.Issuer.Token(AuthorityFixture.Audience,
            extra: [new Claim("roles", BuiltInRoles.Operator)], subject: "global-operator");

        (await SendAsync(ListTools(operatorToken))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task McpAdmin_NoToken_Answers401NamingTheResourceMetadata()
    {
        var response = await SendAsync(ListTools(null));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().Be(
            $"Bearer resource_metadata=\"{McpAuthorityFixture.DashboardUrl}/api/mcp/oauth-protected-resource\"");
    }

    [Fact]
    public async Task McpAdmin_ReadStateCapacityQueue_AnswersWhatTheRouteAnswers()
    {
        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ICapacityQueue>().EnqueueAsync(new CapacityQueueCandidate(
                "alpha", "MCP-Q1", "code", "github", "2026-11-29T12-00-00-e002", "waiting for sandbox capacity",
                ["repo-a"], InitialContextJson: null, PlanAnswersJson: null), CancellationToken.None);
        var route = await RouteTextAsync("/api/admin/capacity-queue");

        var (text, isError) = await CallAsync("read_state", new { aspect = "capacity_queue" });

        isError.Should().BeFalse();
        text.Should().Be(Compacted(route)).And.Contain("MCP-Q1");
    }

    [Fact]
    public async Task McpAdmin_ReadStateActiveRuns_AnswersWhatTheRouteAnswers()
    {
        var route = await RouteTextAsync("/api/admin/active-runs");

        var (text, isError) = await CallAsync("read_state", new { aspect = "active_runs" });

        isError.Should().BeFalse();
        text.Should().Be(Compacted(route));
    }

    [Fact]
    public async Task McpAdmin_InspectRunRaw_AnswersWhatTheRouteAnswers()
    {
        await fixture.SeedAsync(db => SaveAsync(db, Run("2026-11-29T12-00-00-e001", ticket: "MCP-E1")));
        var route = await RouteTextAsync("/api/admin/runs/2026-11-29T12-00-00-e001");

        var (text, isError) = await CallAsync("inspect_run", new { aspect = "raw", run_id = "2026-11-29T12-00-00-e001" });

        isError.Should().BeFalse();
        text.Should().Be(Compacted(route)).And.Contain("MCP-E1");
    }

    [Fact]
    public async Task McpAdmin_ReadSeriesRecord_AnUnknownSeries_AnswersTheRoutes404()
    {
        var (text, isError) = await CallAsync("read_series_record", new { series_id = "no-such-series" });

        isError.Should().BeTrue();
        text.Should().Be("The route answered 404: No series run with id 'no-such-series'.");
    }

    [Fact]
    public async Task McpAdmin_ReadTranscript_AnUnknownSession_AnswersTheRoutes404()
    {
        var (text, isError) = await CallAsync("read_transcript", new { session_id = "no-such-session" });

        isError.Should().BeTrue();
        text.Should().Be("The route answered 404: No conversation with session id 'no-such-session'.");
    }

    [Fact]
    public async Task McpAdmin_ReadLivePullRequest_AnUnknownProject_AnswersTheRoutes404()
    {
        var (text, isError) = await CallAsync("read_live_pull_request",
            new { project = "nowhere", repo = "r", url = "https://git.example.test/pr/1" });

        isError.Should().BeTrue();
        text.Should().Be("The route answered 404: No project 'nowhere' is configured.");
    }

    [Fact]
    public async Task McpRepair_AFirstCall_AnswersThePreviewAndItsDigest()
    {
        var (text, isError) = await CallAsync("repair", new { action = "series_stop", series_id = "no-such-series", reason = "smoke" });

        isError.Should().BeTrue();
        text.Should().Be("The route answered 422: {\"error\":\"There is no series no-such-series; find kind=series lists them.\",\"runId\":null}");
    }

    [Fact]
    public async Task McpRepair_TheSchema_OffersEntriesAndChangesAsArrays()
    {
        var tools = (await McpWire.ResultAsync(await SendAsync(ListTools(Bearer(Admins))))).GetProperty("tools");
        var repair = tools.EnumerateArray().Single(t => t.GetProperty("name").GetString() == "repair");
        var properties = repair.GetProperty("inputSchema").GetProperty("properties");

        properties.GetProperty("entries").GetProperty("type").GetString().Should().Be("array");
        properties.GetProperty("changes").GetProperty("type").GetString().Should().Be("array");
        repair.GetProperty("annotations").GetProperty("destructiveHint").GetBoolean().Should().BeTrue();
    }

    private static HttpRequestMessage ListTools(string? bearer) => McpWire.Request("tools/list", null, bearer, Admin);

    private async Task<(string Text, bool IsError)> CallAsync(string tool, object arguments) =>
        await McpWire.CallResultAsync(await SendAsync(
            McpWire.Request("tools/call", new { name = tool, arguments }, Bearer(Admins), Admin)));

    private async Task<string> TokenAsync(string scope)
    {
        var created = await SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/identity/tokens")
        {
            Content = JsonContent.Create(new { label = $"agent-{scope}", scope, days = 7 }),
            Headers = { Authorization = new("Bearer", Bearer(Admins)) },
        });
        return JsonNode.Parse(await created.Content.ReadAsStringAsync())!["token"]!.GetValue<string>();
    }

    private async Task<string> RouteTextAsync(string path)
    {
        var response = await fixture.Server.Client.SendAsync(fixture.As(Admins, HttpMethod.Get, path));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    private static string Compacted(string json) =>
        new McpResultRenderer(new McpJsonCompactor(), new McpArrayPager()).Render(
            new McpRouteAnswer(200, "application/json", json), new McpCall(McpBinding.Get(null, "/"), new Dictionary<string, JsonElement>()))
            .Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Single().Text;

    private string Bearer(string group) =>
        fixture.Issuer.Token(AuthorityFixture.Audience, extra: [new Claim("groups", group)], subject: $"{group}-person");

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request) => fixture.Server.Client.SendAsync(request);

    private static async Task SaveAsync(AgentSmith.Infrastructure.Persistence.AgentSmithDbContext db, params object[] rows)
    {
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }
}
