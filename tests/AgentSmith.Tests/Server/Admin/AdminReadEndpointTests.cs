using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Series;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Server.Admin.AdminReadFixture;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;

namespace AgentSmith.Tests.Server.Admin;

/// <summary>2026-11-29-c7c2d: the /api/admin read routes over a booted server and a migrated store.</summary>
[Trait("TestProcess", "env-2")]
[Collection(EnvVarCollection.Name)]
public sealed class AdminReadEndpointTests(AdminReadFixture fixture) : IClassFixture<AdminReadFixture>
{
    private static readonly DateTimeOffset At = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("/api/admin/runs")]
    [InlineData("/api/admin/capacity-queue")]
    [InlineData("/api/admin/conversations/s-any/transcript")]
    public async Task AdminRead_WithoutAdminAssistant_IsRefused(string path) =>
        (await SendAsync(AlphaTeam, path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

    [Fact]
    public async Task LivePullRequest_WithoutDiagnosticsProbe_IsRefused()
    {
        const string path = "/api/admin/pull-requests/live?project=alpha&repo=api&url=https%3A%2F%2Fgithub.com%2Fo%2Fapi%2Fpull%2F1";

        var assistant = await SendAsync(AssistantsOnly, path);
        var admin = await SendAsync(Admins, path);

        assistant.StatusCode.Should().Be(HttpStatusCode.Forbidden, "the live read calls the host with the installation's credentials");
        admin.StatusCode.Should().Be(HttpStatusCode.NotFound, "an admin holds both and meets a project without that repository");
    }

    [Fact]
    public async Task AdminRead_AnUnknownRun_Answers404()
    {
        foreach (var path in new[] { "/api/admin/runs/r-none", "/api/admin/runs/r-none/calls", "/api/admin/runs/r-none/events" })
            (await SendAsync(Admins, path)).StatusCode.Should().Be(HttpStatusCode.NotFound, path);
        (await SendAsync(Admins, "/api/admin/series-runs/sr-none/record")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AdminRead_ASecretValueInARunEvent_IsMasked()
    {
        await SeedRunAsync("r-mask", (1, $"{{\"token\":\"{SecretValue}\"}}"));

        var body = await ReadAsync(Admins, "/api/admin/runs/r-mask/events");

        body.Should().NotContain(SecretValue).And.Contain("[masked-secret]");
    }

    [Fact]
    public async Task AdminRead_RunEvents_PagesByAfterSeq()
    {
        await SeedRunAsync("r-page", (1, "{}"), (2, "{}"), (3, "{}"));

        var first = Seqs(await ReadAsync(Admins, "/api/admin/runs/r-page/events?limit=2"));
        var next = Seqs(await ReadAsync(Admins, "/api/admin/runs/r-page/events?after_seq=2&limit=2"));

        first.Should().Equal(1, 2);
        next.Should().Equal(3);
    }

    [Fact]
    public async Task AdminRead_RunAndHealth_AnswerJson()
    {
        await SeedRunAsync("r-read");

        var run = JsonDocument.Parse(await ReadAsync(AssistantsOnly, "/api/admin/runs/r-read")).RootElement;
        var list = JsonDocument.Parse(await ReadAsync(AssistantsOnly, "/api/admin/runs?project=alpha&limit=50")).RootElement;
        var health = JsonDocument.Parse(await ReadAsync(AssistantsOnly, "/api/admin/health")).RootElement;

        run.GetProperty("id").GetString().Should().Be("r-read");
        list.EnumerateArray().Select(r => r.GetProperty("id").GetString()).Should().Contain("r-read");
        health.GetProperty("replica").GetString().Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task AdminRead_Leases_CarryTheHeartbeatAgeAndTheRunsStatus()
    {
        await SeedRunAsync("r-lease");
        await fixture.SeedAsync(async db =>
        {
            db.Add(new ActiveRun { Project = "alpha", TicketId = "T-lease", RunId = "r-lease", ClaimedAt = At, HeartbeatAt = At });
            await db.SaveChangesAsync();
        });

        var lease = JsonDocument.Parse(await ReadAsync(Admins, "/api/admin/active-runs")).RootElement.EnumerateArray()
            .Single(l => l.GetProperty("ticketId").GetString() == "T-lease");

        lease.GetProperty("runStatus").GetString().Should().Be("running");
        lease.GetProperty("heartbeatAgeSeconds").GetInt64().Should().BePositive();
    }

    [Fact]
    public async Task AdminQueue_ListsEntriesInArrivalOrderWithTheirReservedRunAndStartContext()
    {
        await SeedRunAsync("r-q1");
        await SeedRunAsync("r-q2");
        await fixture.SeedAsync(async db =>
        {
            db.Add(Queued("T-q1", "r-q1", "{\"x\":1}"));
            db.Add(Queued("T-q2", "r-q2", null));
            await db.SaveChangesAsync();
        });

        var entries = JsonDocument.Parse(await ReadAsync(Admins, "/api/admin/capacity-queue")).RootElement
            .GetProperty("entries").EnumerateArray().Where(e => e.GetProperty("ticketId").GetString()!.StartsWith("T-q")).ToList();

        entries.Select(e => e.GetProperty("ticketId").GetString()).Should().Equal("T-q1", "T-q2");
        entries[0].GetProperty("position").GetInt32().Should().BeLessThan(entries[1].GetProperty("position").GetInt32());
        entries[0].GetProperty("hasStartContext").GetBoolean().Should().BeTrue();
        entries[1].GetProperty("hasStartContext").GetBoolean().Should().BeFalse();
        entries[1].GetProperty("reservedRunId").GetString().Should().Be("r-q2");
        entries[1].GetProperty("reservedRunStatus").GetString().Should().Be("running");
    }

    [Fact]
    public async Task AdminSeriesRecord_CarriesThreadWakesAndActs()
    {
        var record = new SeriesRunRecord("sr-rec", "conv-rec", "beta", "operator", true, SeriesRunStates.Running, [], At)
        {
            ThreadJson = "[{\"role\":\"assistant\"}]",
            Wakes = [new SeriesWake("ci", "red on main") { TicketId = "T-9" }],
            Acts = [new SeriesAct(At, "merge", "T-9", "merged", "green")],
        };
        await fixture.SeedAsync(async db =>
        {
            db.Add(new SeriesRun
            {
                SeriesRunId = record.Id, SessionId = record.Conversation, Project = record.Project, State = record.State,
                ContentJson = JsonSerializer.Serialize(record),
            });
            await db.SaveChangesAsync();
        });

        var stored = JsonDocument.Parse(await ReadAsync(AssistantsOnly, "/api/admin/series-runs/sr-rec/record")).RootElement;

        stored.GetProperty("threadJson").GetString().Should().Contain("assistant");
        stored.GetProperty("wakes")[0].GetProperty("text").GetString().Should().Be("red on main");
        stored.GetProperty("acts")[0].GetProperty("tool").GetString().Should().Be("merge");
    }

    [Fact]
    public async Task AdminTranscript_AnotherOwnersClosedConversation_IsRead()
    {
        await fixture.SeedAsync(async db =>
        {
            await ProjectScopeRows.SessionAsync(db, "s-closed", "d-closed", "beta", owner: "someone-else");
            var session = db.SpecDialogSessions.Single(s => s.SessionId == "s-closed");
            session.IsOpen = false;
            session.TranscriptJson = "[{\"role\":\"user\",\"text\":\"hello there\"}]";
            await db.SaveChangesAsync();
        });

        var transcript = JsonDocument.Parse(await ReadAsync(Admins, "/api/admin/conversations/s-closed/transcript")).RootElement;

        transcript.GetProperty("owner").GetString().Should().Be("someone-else");
        transcript.GetProperty("isOpen").GetBoolean().Should().BeFalse();
        transcript.GetProperty("transcript")[0].GetProperty("text").GetString().Should().Be("hello there");
    }

    [Fact]
    public async Task AdminTranscript_ARead_IsRecordedAndShownToTheOwner()
    {
        const string owner = AlphaTeam + "-person";
        await fixture.SeedAsync(db => ProjectScopeRows.SessionAsync(db, "s-audit", "d-audit", "alpha", owner: owner));

        var first = JsonDocument.Parse(await ReadAsync(Admins, "/api/admin/conversations/s-audit/transcript")).RootElement;
        var second = JsonDocument.Parse(await ReadAsync(Admins, "/api/admin/conversations/s-audit/transcript")).RootElement;
        var view = JsonDocument.Parse(await ReadAsync(AlphaTeam, "/api/spec-dialog/d-audit")).RootElement;

        first.GetProperty("earlierReads").GetArrayLength().Should().Be(0);
        second.GetProperty("earlierReads").GetArrayLength().Should().Be(1, "the answer carries the reads before this one");
        var reads = view.GetProperty("session").GetProperty("transcriptReads");
        reads.GetArrayLength().Should().Be(2);
        reads[0].GetProperty("reader").GetString().Should().Be(Admins + "-person");
    }

    private static QueuedTicket Queued(string ticketId, string runId, string? context) => new()
    {
        Project = "alpha", TicketId = ticketId, Pipeline = "fix-bug", Platform = "github", ReservedRunId = runId,
        Reason = "waiting for room", EnqueuedAt = At, InitialContextJson = context,
    };

    private static IReadOnlyList<long> Seqs(string body) =>
        [.. JsonDocument.Parse(body).RootElement.EnumerateArray().Select(e => e.GetProperty("seq").GetInt64())];

    private Task SeedRunAsync(string runId, params (long Seq, string Payload)[] events) => fixture.SeedAsync(async db =>
    {
        await ProjectScopeRows.RunAsync(db, runId, "alpha");
        foreach (var (seq, payload) in events)
            db.Add(new RunEvent { RunId = runId, Seq = seq, Type = "ToolResult", Timestamp = At, PayloadJson = payload });
        await db.SaveChangesAsync();
    });

    private async Task<string> ReadAsync(string group, string path)
    {
        var response = await SendAsync(group, path);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        return body;
    }

    private Task<HttpResponseMessage> SendAsync(string group, string path) =>
        fixture.Server.Client.SendAsync(fixture.As(group, HttpMethod.Get, path));
}
