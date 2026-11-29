using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Runs;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;
using static AgentSmith.Tests.Tickets.TicketStoreHarness;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: /api/mcp over the real composition on an enforcing server — a tool's result is its bound
/// route's answer for the same caller, compacted, and the route decides who may read what.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class McpEndpointTests(McpAuthorityFixture fixture) : IClassFixture<McpAuthorityFixture>
{
    private static readonly string[] SevenTools =
        ["needs_me", "find", "read_project", "read_series", "read_ticket", "read_run", "read_conversation"];

    // 2026-11-29-c7c2c
    private static readonly string[] Acts =
        ["send_message", "answer", "work_it_out", "control_run", "control_series", "merge", "control_ticket", "control_project"];

    [Fact]
    public async Task McpToolsList_AnAdmin_SeesTheReadToolsAndTheActs()
    {
        (await McpWire.ToolNamesAsync(await SendAsync(McpWire.ListTools(Bearer(Admins))))).Should().Equal([.. SevenTools, .. Acts]);
    }

    [Fact]
    public async Task McpToolsList_ProjectBoundRunsControl_SeesTheActs()
    {
        var names = await McpWire.ToolNamesAsync(await SendAsync(McpWire.ListTools(Bearer(AlphaTeam))));

        names.Should().Equal([.. SevenTools, .. Acts], "an operator bound to alpha holds runs.read, dialog.write and runs.control there");
    }

    [Fact]
    public async Task McpToolsCall_ReadTicketOverview_AnswersWhatTheRouteAnswersCompacted()
    {
        await fixture.SeedAsync(db => SaveAsync(db, Run("2026-11-29T11-00-00-c001", ticket: "MCP-1"), Step("2026-11-29T11-00-00-c001")));

        var route = await RouteTextAsync(AlphaTeam, "/api/tickets/alpha/MCP-1");
        var (text, isError) = await CallAsync(AlphaTeam, "read_ticket", new { aspect = "overview", project = "alpha", ticket_id = "MCP-1" });

        isError.Should().BeFalse();
        text.Should().Be(Compacted(route));
        text.Should().Contain("MCP-1").And.NotContain(":null");
    }

    [Fact]
    public async Task McpToolsCall_NeedsMe_AnswersWhatTheNeedsYouPageReads()
    {
        var route = await RouteTextAsync(Admins, "/api/tickets?bucket=needs_you");

        var (text, isError) = await CallAsync(Admins, "needs_me", new { });

        isError.Should().BeFalse();
        text.Should().Be(Compacted(route));
    }

    [Fact]
    public async Task McpToolsCall_AValueNamingASiblingRoute_IsRefusedBeforeTheCall()
    {
        var (text, isError) = await CallAsync(Admins, "read_run", new { aspect = "overview", run_id = "spend" });

        isError.Should().BeTrue();
        text.Should().Be("These values would reach GET /api/runs/spend, not the route read_run binds.");
    }

    [Fact]
    public async Task McpToolsCall_AnUnknownTool_IsAnErrorNamingTheList()
    {
        var (text, isError) = await CallAsync(Admins, "delete_everything", new { });

        isError.Should().BeTrue();
        text.Should().Be("There is no tool delete_everything; tools/list names the ones there are.");
    }

    [Fact]
    public async Task McpToolsCall_FindPullRequests_PagesTheRoutesArray()
    {
        var run = Run("2026-11-29T11-00-00-c002", ticket: "MCP-2");
        run.PullRequestsJson = RunStoryJson.Serialize(Enumerable.Range(1, 3)
            .Select(i => new RunPullRequestView($"repo-{i}", "opened", $"https://git.example.test/pr/{i}", null, T.AddMinutes(i))).ToList());
        await fixture.SeedAsync(db => SaveAsync(db, run));
        var rows = JsonNode.Parse(await RouteTextAsync(Admins, "/api/pull-requests"))!.AsArray();

        var (text, _) = await CallAsync(Admins, "find", new { kind = "pull_request", offset = 1, page_size = 1 });

        var page = JsonNode.Parse(text)!;
        page["total"]!.GetValue<int>().Should().Be(rows.Count);
        page["items"]!.AsArray().Single()!.ToJsonString().Should().Be(new McpJsonCompactor().Compact(rows[1])!.ToJsonString());
        page["next_offset"]!.GetValue<int>().Should().Be(2);
    }

    [Fact]
    public async Task McpToolsCall_FindTickets_PassesTheRoutesCursor()
    {
        await fixture.SeedAsync(db => SaveAsync(db, Run("2026-11-29T11-00-00-c003", ticket: "MCP-3"),
            Run("2026-11-29T11-00-00-c004", ticket: "MCP-4")));
        var first = JsonNode.Parse(await RouteTextAsync(Admins, "/api/tickets?project=alpha&limit=1"))!;
        var cursor = first["nextCursor"]!.GetValue<string>();

        var (text, _) = await CallAsync(Admins, "find", new { kind = "ticket", project = "alpha", limit = 1, cursor });

        text.Should().Be(Compacted(await RouteTextAsync(Admins, $"/api/tickets?project=alpha&limit=1&cursor={Uri.EscapeDataString(cursor)}")));
        text.Should().NotBe(Compacted(first.ToJsonString()), "the cursor reached the route");
    }

    [Fact]
    public async Task McpToolsCall_AHiddenProject_AnswersTheRoutes404AsAnError()
    {
        await fixture.SeedAsync(db => ProjectScopeRows.RunAsync(db, "2026-11-29T11-00-00-c005", "beta"));

        var (text, isError) = await CallAsync(AlphaTeam, "read_run", new { aspect = "overview", run_id = "2026-11-29T11-00-00-c005" });

        isError.Should().BeTrue();
        text.Should().Be("The route answered 404.");
    }

    [Fact]
    public async Task McpToolsCall_APersonalAccessToken_IsForwardedAndNarrowed()
    {
        var token = await ReadTokenAsync();

        var names = await McpWire.ToolNamesAsync(await SendAsync(McpWire.ListTools(token)));
        var projects = await McpWire.CallResultAsync(await SendAsync(McpWire.CallTool(token, "find", new { kind = "project" })));
        var conversations = await McpWire.CallResultAsync(await SendAsync(McpWire.CallTool(token, "find", new { kind = "conversation" })));

        names.Should().NotContain("read_conversation", "the read scope carries no dialog.write");
        names.Should().NotIntersectWith(Acts, "the read scope carries no act permission");
        projects.IsError.Should().BeFalse();
        projects.Text.Should().Contain("\"total\":3");
        conversations.IsError.Should().BeTrue();
        conversations.Text.Should().StartWith("The route answered 403").And.Contain("dialog.write");
    }

    [Fact]
    public async Task McpToolsCall_NoToken_OnAnEnforcingServer_Answers401WithResourceMetadata()
    {
        var response = await SendAsync(McpWire.CallTool(null, "find", new { kind = "project" }));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().Be(
            $"Bearer resource_metadata=\"{McpAuthorityFixture.DashboardUrl}/api/mcp/oauth-protected-resource\"");
    }

    [Fact]
    public async Task McpToolsCall_ARefusedToken_KeepsTheBearerErrorBesideTheResourceMetadata()
    {
        var response = await SendAsync(McpWire.ListTools("not-a-token"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().StartWith("Bearer resource_metadata=\"").And.Contain("error=\"invalid_token\"");
    }

    [Fact]
    public async Task McpChallenge_ARouteOutsideMcp_KeepsItsChallenge()
    {
        var response = await fixture.Server.Client.GetAsync("/api/runs");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().Be("Bearer");
    }

    [Fact]
    public async Task ResourceMetadata_NamesTheAuthorityAndTheMcpResource()
    {
        var response = await fixture.Server.Client.GetAsync(McpResourceMetadata.DocumentPath);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var document = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        document["resource"]!.GetValue<string>().Should().Be($"{McpAuthorityFixture.DashboardUrl}/api/mcp");
        document["authorization_servers"]!.AsArray().Select(a => a!.GetValue<string>()).Should().Equal(fixture.Issuer.Authority);
    }

    [Fact]
    public async Task McpToolsList_Operator_StaysUnderItsCeiling()
    {
        const int ceiling = 12000;
        var tools = (await McpWire.ResultAsync(await SendAsync(McpWire.ListTools(Bearer(Admins))))).GetProperty("tools");

        JsonSerializer.Serialize(tools).Length.Should().BeLessThan(ceiling,
            "every tools/list costs a client's context; trim a description before raising the ceiling");
    }

    [Fact]
    public async Task McpToolsCall_TwoReplicas_EitherAnswersWithoutASession()
    {
        await using var second = await BootedServer.StartAsync(new BootPlan(fixture.ConfigPath) { Services = fixture.Substitutions });

        foreach (var client in new[] { fixture.Server.Client, second.Client })
        {
            var response = await client.SendAsync(McpWire.CallTool(Bearer(Admins), "find", new { kind = "project" }));
            response.Headers.Contains("Mcp-Session-Id").Should().BeFalse("a stateless server keeps no session");
            (await McpWire.CallResultAsync(response)).Text.Should().Contain("\"total\":3");
        }
    }

    private async Task<string> ReadTokenAsync()
    {
        var created = await SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/identity/tokens")
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { label = "agent", scope = "read", days = 7 }),
            Headers = { Authorization = new("Bearer", Bearer(Admins)) },
        });
        return JsonNode.Parse(await created.Content.ReadAsStringAsync())!["token"]!.GetValue<string>();
    }

    private async Task<(string Text, bool IsError)> CallAsync(string group, string tool, object arguments) =>
        await McpWire.CallResultAsync(await SendAsync(McpWire.CallTool(Bearer(group), tool, arguments)));

    private async Task<string> RouteTextAsync(string group, string path)
    {
        var response = await fixture.Server.Client.SendAsync(fixture.As(group, HttpMethod.Get, path));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    private static string Compacted(string json) =>
        new McpResultRenderer(new McpJsonCompactor(), new McpArrayPager()).Render(
            new McpRouteAnswer(200, "application/json", json), ProbeCall()).Content
            .OfType<ModelContextProtocol.Protocol.TextContentBlock>().Single().Text;

    private static McpCall ProbeCall() => new(McpBinding.Get(null, "/"), new Dictionary<string, JsonElement>());

    private string Bearer(string group) =>
        fixture.Issuer.Token(AuthorityFixture.Audience, extra: [new Claim("groups", group)], subject: $"{group}-person");

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request) => fixture.Server.Client.SendAsync(request);

    private static async Task SaveAsync(AgentSmith.Infrastructure.Persistence.AgentSmithDbContext db, params object[] rows)
    {
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }
}
