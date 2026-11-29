using System.Net.Http.Json;
using System.Security.Claims;
using AgentSmith.Contracts.Series;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Series;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;
using static AgentSmith.Tests.Tickets.TicketStoreHarness;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2c: the act tools over the real composition on an enforcing server — each call reaches the route
/// the dashboard's control calls, with the caller's token, and the route's answer, a refusal included, is the result.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class McpActEndpointTests(McpAuthorityFixture fixture) : IClassFixture<McpAuthorityFixture>
{
    // Each action of control_ticket and the route the ticket page posts it to.
    private static readonly (string Action, string Segment, bool Body)[] TicketActs =
    [
        ("close", "close", true), ("reopen", "reopen", false), ("derive_specs", "derive-specs", true),
        ("refresh_base", "refresh-base", true), ("follow_up", "follow-ups", true),
        ("landed_by_hand", "landed-by-hand", true), ("default_verdicts", "defaults/verdicts", false),
    ];

    [Fact]
    public async Task McpAct_WorkItOutOpen_WithANewDialogAndProject_OpensAConversation()
    {
        var (text, isError) = await CallAsync(AlphaTeam, "work_it_out",
            new { action = "open", dialog_id = "d-mcp-open", text = "a widget", project = "alpha" });

        isError.Should().BeFalse(text);
        text.Should().Be("The route answered 202.");
        (await TestWaits.ReachedAsync(async () => await OpenSessionProjectAsync("d-mcp-open") == "alpha"))
            .Should().BeTrue("the first message opened a conversation in alpha on that dialog id");
    }

    [Fact]
    public async Task McpAct_ControlRunRetry_ARefusal_ReadsAsTheRoutes409Text()
    {
        await fixture.SeedAsync(db => SaveAsync(db, Run("2026-11-29T12-00-00-c007", ticket: "MCP-7", status: "running")));
        var route = await fixture.Server.Client.SendAsync(fixture.As(Admins, HttpMethod.Post, "/api/runs/2026-11-29T12-00-00-c007/retry"));
        ((int)route.StatusCode).Should().Be(409);

        var (text, isError) = await CallAsync(Admins, "control_run", new { action = "retry", run_id = "2026-11-29T12-00-00-c007" });

        isError.Should().BeTrue();
        text.Should().Be($"The route answered 409: {await route.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task McpAct_AnswerRunQuestion_ASeriesLedRun_ReadsAsTheRoutesRefusal()
    {
        const string run = "2026-11-29T12-00-00-c008";
        await fixture.SeedAsync(db => SaveAsync(db, Run(run, ticket: "MCP-8", status: "waiting_for_input"), Checkpoint(run, "MCP-8")));
        var series = new SeriesRunRecord("sr-mcp-8", "conv-mcp-8", "alpha", "operator", true, SeriesRunStates.Running,
            [new SeriesTicket("MCP-8", "MCP-8", "Ticket 8", false, T), new SeriesTicket("MCP-9", "MCP-9", "Ticket 9", false, T)], T);
        await fixture.Server.Services.GetRequiredService<ISeriesRunStore>().OpenAsync(series, default);

        var (text, isError) = await CallAsync(AlphaTeam, "answer", new { kind = "run_question", run_id = run, text = "15 minutes" });

        isError.Should().BeTrue();
        text.Should().StartWith("The route answered 409: ").And.Contain(SeriesLedRun.Refusal(series));
    }

    [Fact]
    public async Task McpAct_ControlTicket_EveryAction_ReachesItsRoute()
    {
        var reader = await ReadTokenAsync("ticket-reader");
        foreach (var (action, segment, body) in TicketActs)
        {
            var route = await fixture.Server.Client.SendAsync(new HttpRequestMessage(HttpMethod.Post, $"/api/tickets/alpha/A-1/{segment}")
            {
                Content = body ? JsonContent.Create(new { }) : null, Headers = { Authorization = new("Bearer", reader) },
            });

            var (text, isError) = await McpWire.CallResultAsync(await fixture.Server.Client.SendAsync(
                McpWire.CallTool(reader, "control_ticket", new { action, project = "alpha", ticket_id = "A-1" })));

            ((int)route.StatusCode).Should().Be(403, $"{action}: the read scope holds no runs.control in alpha");
            isError.Should().BeTrue(action);
            text.Should().Be($"The route answered 403: {await route.Content.ReadAsStringAsync()}", action);
            text.Should().Contain("runs.control", action);
        }
    }

    [Fact]
    public async Task McpAct_AReadScopedToken_GetsTheRoutesRefusal()
    {
        var token = await ReadTokenAsync("reader");

        var (text, isError) = await McpWire.CallResultAsync(await fixture.Server.Client.SendAsync(
            McpWire.CallTool(token, "control_run", new { action = "cancel", run_id = "2026-11-29T12-00-00-c009" })));

        isError.Should().BeTrue();
        text.Should().StartWith("The route answered 403").And.Contain("runs.control");
    }

    private async Task<string> ReadTokenAsync(string label)
    {
        var created = await fixture.Server.Client.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/identity/tokens")
        {
            Content = JsonContent.Create(new { label, scope = "read", days = 7 }),
            Headers = { Authorization = new("Bearer", Bearer(Admins)) },
        });
        return (await created.Content.ReadFromJsonAsync<System.Text.Json.Nodes.JsonObject>())!["token"]!.GetValue<string>();
    }

    private async Task<string?> OpenSessionProjectAsync(string thread)
    {
        string? project = null;
        await fixture.SeedAsync(async db => project = await db.Set<SpecDialogSession>().AsNoTracking()
            .Where(s => s.ThreadId == thread && s.IsOpen).Select(s => s.Project).FirstOrDefaultAsync());
        return project;
    }

    private async Task<(string Text, bool IsError)> CallAsync(string group, string tool, object arguments) =>
        await McpWire.CallResultAsync(await fixture.Server.Client.SendAsync(McpWire.CallTool(Bearer(group), tool, arguments)));

    private string Bearer(string group) =>
        fixture.Issuer.Token(AuthorityFixture.Audience, extra: [new Claim("groups", group)], subject: $"{group}-person");

    private static async Task SaveAsync(AgentSmithDbContext db, params object[] rows)
    {
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }
}
