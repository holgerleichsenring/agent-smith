using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Series;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Server.Repairs.RepairAuthorityFixture;
using static AgentSmith.Tests.Tickets.TicketStoreHarness;

namespace AgentSmith.Tests.Server.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: the repair routes over the real composition on an enforcing server — a first call previews with a
/// digest (409), the same call with the digest starts the repair run, and the run is the record of who did what and why.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(EnvVarCollection.Name)]
public sealed class AdminRepairEndpointTests(RepairAuthorityFixture fixture) : IClassFixture<RepairAuthorityFixture>
{
    private static readonly DateTimeOffset At = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Repair_WithoutAdminRepair_IsRefusedThoughAdminAssistantIsHeld()
    {
        var read = await fixture.Server.Client.SendAsync(fixture.As(RepairAuthorityFixture.Diagnosticians, HttpMethod.Get, "/api/admin/capacity-queue"));
        var repair = await PostAsync(RepairAuthorityFixture.Diagnosticians, "/api/admin/repairs/series-stop", new { seriesId = "x", reason = "r" });

        read.StatusCode.Should().Be(HttpStatusCode.OK, "the custom role holds admin.assistant");
        repair.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Repair_WithoutConfirmation_Answers409WithPreviewAndDigest()
    {
        await OpenSeriesAsync("sr-e1", SeriesRunStates.Running);

        var response = await PostAsync(Admins, "/api/admin/repairs/series-stop", new { seriesId = "sr-e1", reason = "stuck" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        body["preview"]!["digest"]!.GetValue<string>().Should().HaveLength(16);
        body["preview"]!["changes"]!.AsArray().Single()!.GetValue<string>().Should().Contain("stop series sr-e1");
        (await SeriesAsync("sr-e1"))!.State.Should().Be(SeriesRunStates.Running, "a preview changes nothing");
    }

    [Fact]
    public async Task Repair_Confirmed_StartsTheRepairRunWhichActs()
    {
        await OpenSeriesAsync("sr-e2", SeriesRunStates.Running);
        var digest = await DigestAsync("/api/admin/repairs/series-stop", new { seriesId = "sr-e2", reason = "stuck beat" });

        var confirmed = await PostAsync(Admins, "/api/admin/repairs/series-stop", new { seriesId = "sr-e2", reason = "stuck beat", digest });

        confirmed.StatusCode.Should().Be(HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
        var body = JsonNode.Parse(await confirmed.Content.ReadAsStringAsync())!;
        body["runId"]!.GetValue<string>().Should().NotBeNullOrEmpty();
        body["line"]!.GetValue<string>().Should().Contain("Stopped series sr-e2").And.Contain("Acted on:");
        (await SeriesAsync("sr-e2"))!.State.Should().Be(SeriesRunStates.Stopped);
    }

    [Fact]
    public async Task Repair_AStaleDigest_ActsOnNothingAndAnswersTheNewPreview()
    {
        await OpenSeriesAsync("sr-e3", SeriesRunStates.Running);
        var digest = await DigestAsync("/api/admin/repairs/series-stop", new { seriesId = "sr-e3", reason = "r" });
        await Store().UpdateAsync("sr-e3", r => r with { State = SeriesRunStates.Paused }, default);

        var response = await PostAsync(Admins, "/api/admin/repairs/series-stop", new { seriesId = "sr-e3", reason = "r", digest });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonNode.Parse(await response.Content.ReadAsStringAsync())!["preview"]!["digest"]!.GetValue<string>().Should().NotBe(digest);
        (await SeriesAsync("sr-e3"))!.State.Should().Be(SeriesRunStates.Paused);
    }

    [Fact]
    public async Task Repair_SeriesDelete_AStoppedSeries_IsDeletedFromTheStore()
    {
        await OpenSeriesAsync("sr-e4", SeriesRunStates.Stopped);
        var digest = await DigestAsync("/api/admin/repairs/series-delete", new { seriesId = "sr-e4", reason = "cleanup" });

        (await PostAsync(Admins, "/api/admin/repairs/series-delete", new { seriesId = "sr-e4", reason = "cleanup", digest }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await SeriesAsync("sr-e4")).Should().BeNull();
    }

    [Fact]
    public async Task Repair_QueueRequeue_MovesTheEntryBehindTheOthersKeepingItsRun()
    {
        var queue = fixture.Server.Services.GetRequiredService<ICapacityQueue>();
        var first = await EnqueueAsync(queue, "RQ-1", "2026-11-29T12-00-00-f001");
        await EnqueueAsync(queue, "RQ-2", "2026-11-29T12-00-00-f002");
        var digest = await DigestAsync("/api/admin/repairs/queue-requeue", new { project = "alpha", ticketId = "RQ-1", reason = "behind" });

        var response = await PostAsync(Admins, "/api/admin/repairs/queue-requeue", new { project = "alpha", ticketId = "RQ-1", reason = "behind", digest });

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var order = (await queue.ListAsync(default)).Where(e => e.TicketId.StartsWith("RQ-")).ToList();
        order.Select(e => e.TicketId).Should().Equal("RQ-2", "RQ-1");
        order[1].ReservedRunId.Should().Be(first);
    }

    [Fact]
    public async Task Repair_TranscriptClean_AConversationMidTurn_IsRefusedAndAnIdleOneLosesOnlyTheNamedEntries()
    {
        await SeedConversationAsync("s-f1", "one", "two", "three");
        var gate = fixture.Server.Services.GetRequiredService<SpecDialogTurnGate>();
        gate.TryEnterTurn("s-f1").Should().BeTrue();
        var refused = await PostAsync(Admins, "/api/admin/repairs/transcript-clean", new { sessionId = "s-f1", entries = new[] { 1 }, reason = "noise" });
        gate.Exit("s-f1");
        var digest = await DigestAsync("/api/admin/repairs/transcript-clean", new { sessionId = "s-f1", entries = new[] { 1 }, reason = "noise" });

        var cleaned = await PostAsync(Admins, "/api/admin/repairs/transcript-clean", new { sessionId = "s-f1", entries = new[] { 1 }, reason = "noise", digest });

        refused.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("in the middle of a turn");
        cleaned.StatusCode.Should().Be(HttpStatusCode.OK, await cleaned.Content.ReadAsStringAsync());
        var stored = await ReadAsync(db => db.Set<SpecDialogSession>().SingleAsync(s => s.SessionId == "s-f1"));
        SpecDialogSessionMapper.ReadTranscript(stored.TranscriptJson).Select(t => t.Text).Should().Equal("one", "three");
    }

    [Fact]
    public async Task ConfigChange_Confirmed_RunsTheConfigRun()
    {
        var current = await (await fixture.Server.Client.SendAsync(fixture.As(Admins, HttpMethod.Get, "/api/config/settings/queue")))
            .Content.ReadAsStringAsync();
        var changes = new[] { new { operation = "upsert", kind = "settings/queue", id = "queue", document = current } };
        var preview = await PostAsync(Admins, "/api/admin/config-changes", new { changes });
        var digest = JsonNode.Parse(await preview.Content.ReadAsStringAsync())!["preview"]!["digest"]!.GetValue<string>();

        var confirmed = await PostAsync(Admins, "/api/admin/config-changes", new { changes, digest });

        preview.StatusCode.Should().Be(HttpStatusCode.Conflict);
        confirmed.StatusCode.Should().Be(HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
        (await confirmed.Content.ReadAsStringAsync()).Should().Contain("Applied 1 configuration change(s) in run");
    }

    [Fact]
    public async Task ConfigChange_WithoutConfigWrite_IsRefusedThoughAdminRepairIsHeld()
    {
        var response = await PostAsync(RepairAuthorityFixture.Repairers, "/api/admin/config-changes",
            new { changes = new[] { new { operation = "delete", kind = "agents", id = "x" } } });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ConfigChange_TouchingASecretWithoutSecretsWrite_IsRefusedBeforeAnyPreview()
    {
        var response = await PostAsync(RepairAuthorityFixture.ConfigRepairers, "/api/admin/config-changes",
            new { changes = new[] { new { operation = "delete", kind = "secrets", id = "x" } } });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().Contain("secrets.write");
    }

    [Fact]
    public async Task ConfigChange_AnUnknownOperation_IsRefusedAsADraftRefusesIt()
    {
        var response = await PostAsync(Admins, "/api/admin/config-changes",
            new { changes = new[] { new { operation = "replace", kind = "agents", id = "x", document = "{}" } } });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("'upsert' or 'delete'");
    }

    [Fact]
    public async Task Cancel_RecordsCancelledByBesideTheReasonCode()
    {
        await fixture.SeedAsync(db => SaveAsync(db, Run("2026-11-29T12-00-00-f010", ticket: "CX-1", status: "running"),
            Run("2026-11-29T12-00-00-f011", ticket: "CX-2", status: "queued")));

        var running = await PostAsync(Admins, "/api/runs/2026-11-29T12-00-00-f010/cancel", new { });
        var queued = await PostAsync(Admins, "/api/runs/2026-11-29T12-00-00-f011/cancel", new { });

        running.StatusCode.Should().Be(HttpStatusCode.Accepted);
        queued.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var rows = await ReadAsync(db => db.Runs.Where(r => r.Id.StartsWith("2026-11-29T12-00-00-f01")).ToListAsync());
        rows.Should().OnlyContain(r => r.CancelReason == "operator" && r.CancelledBy == "admins-person");
    }

    private async Task<string> DigestAsync(string path, object body)
    {
        var response = await PostAsync(Admins, path, body);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync());
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["preview"]!["digest"]!.GetValue<string>();
    }

    private Task<HttpResponseMessage> PostAsync(string group, string path, object body) =>
        fixture.Server.Client.SendAsync(fixture.As(group, HttpMethod.Post, path, JsonContent.Create(body)));

    private ISeriesRunStore Store() => fixture.Server.Services.GetRequiredService<ISeriesRunStore>();

    private Task OpenSeriesAsync(string id, string state) =>
        Store().OpenAsync(new SeriesRunRecord(id, $"conv-{id}", "alpha", "admins-person", true, state, [], At), default);

    private Task<SeriesRunRecord?> SeriesAsync(string id) => Store().GetAsync(id, default);

    private static Task<string> EnqueueAsync(ICapacityQueue queue, string ticket, string runId) =>
        queue.EnqueueAsync(new CapacityQueueCandidate("alpha", ticket, "code", "github", runId, "waiting for sandbox capacity",
            ["repo-a"], InitialContextJson: null, PlanAnswersJson: null), default);

    private Task SeedConversationAsync(string sessionId, params string[] texts) => fixture.SeedAsync(db => SaveAsync(db, new SpecDialogSession
    {
        SessionId = sessionId, Platform = "dashboard", ChannelId = sessionId, ThreadId = sessionId, UserId = "admins-person",
        Project = "alpha", LastActivityAt = At,
        TranscriptJson = SpecDialogSessionMapper.WriteTranscript(
            [.. texts.Select((t, i) => new TranscriptTurn(i % 2 == 0 ? TranscriptRole.User : TranscriptRole.Assistant, t, At))]),
    }));

    private async Task<T> ReadAsync<T>(Func<AgentSmithDbContext, Task<T>> read)
    {
        await using var scope = fixture.Server.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>());
    }

    private static async Task SaveAsync(AgentSmithDbContext db, params object[] rows)
    {
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }
}
