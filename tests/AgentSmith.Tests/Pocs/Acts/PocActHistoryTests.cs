using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Acts;

/// <summary>
/// 2026-12-02-8d8d, over HTTP: the detail answer lists the PoC's cluster-act runs newest first — found through the audit
/// entries' run ids and LastRunId, by preset (a poc-deploy run is not one) — with who, whether it was the caller, how it
/// came out and the failed run's sentence; an unfinished run that is not the live one failed; an expiry stop says so. The
/// PoC run-steps route reads an act run through its audit entry after LastRunId moved on.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocActHistoryTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task Detail_ActRuns_NewestFirst_WithActorOutcomeAndReason()
    {
        var poc = await SeedAsync("hist-app");
        var now = DateTimeOffset.UtcNow;
        await _client.ReadAsync(async db =>
        {
            db.AddRange(
                RunOf("hist-apply", PipelinePresets.PocApplyName, "success", now.AddMinutes(-30), now.AddMinutes(-29)),
                RunOf("hist-deploy", PipelinePresets.PocDeployName, "success", now.AddMinutes(-20), now.AddMinutes(-19)),
                RunOf("hist-stop", PipelinePresets.PocStopName, "failed", now.AddMinutes(-10), now.AddMinutes(-9), "Argo CD refused"),
                RunOf("hist-lost", PipelinePresets.PocStartName, "running", now.AddMinutes(-8), null),
                RunOf("hist-expiry", PipelinePresets.PocStopName, "success", now.AddMinutes(-6), now.AddMinutes(-5)),
                RunOf("hist-live", PipelinePresets.PocStartName, "running", now.AddSeconds(-12), null));
            db.AddRange(
                ByAnn(PocRows.Entry(poc.Id, PocActs.Deployed, "hist-apply")),
                PocRows.Entry(poc.Id, PocActs.Deployed, "hist-deploy"),
                PocRows.Entry(poc.Id, PocActs.Stopped, "hist-stop"),
                PocRows.Entry(poc.Id, PocActs.Started, "hist-lost"),
                PocRows.Entry(poc.Id, PocActs.Expired, "hist-expiry"));
            await db.Set<Poc>().Where(p => p.Id == poc.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.LastRunId, "hist-live"));
            return await db.SaveChangesAsync();
        });

        var acts = (await Json(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}"))).GetProperty("actRuns");

        acts.EnumerateArray().Select(a => (a.GetProperty("runId").GetString(), a.GetProperty("act").GetString(), a.GetProperty("outcome").GetString()))
            .Should().Equal(("hist-live", "start", "running"), ("hist-expiry", "stop", "done"), ("hist-lost", "start", "failed"),
                ("hist-stop", "stop", "failed"), ("hist-apply", "apply", "done"));
        acts[0].GetProperty("actor").ValueKind.Should().Be(JsonValueKind.Null);
        acts[1].GetProperty("expiry").GetBoolean().Should().BeTrue();
        acts[3].GetProperty("reason").GetString().Should().Be("Argo CD refused");
        (acts[4].GetProperty("actor").GetString(), acts[4].GetProperty("byYou").GetBoolean(), acts[3].GetProperty("byYou").GetBoolean())
            .Should().Be(("ann-person", true, false));
        acts[4].GetProperty("finishedAt").GetDateTimeOffset().Should().BeCloseTo(now.AddMinutes(-29), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task RunSteps_ReadAnActRunThroughItsAuditEntry_AfterLastRunIdMovedOn()
    {
        var poc = await SeedAsync("hist-steps");
        var now = DateTimeOffset.UtcNow;
        await _client.ReadAsync(async db =>
        {
            db.AddRange(RunOf("steps-apply", PipelinePresets.PocApplyName, "success", now.AddMinutes(-3), now.AddMinutes(-2)),
                RunOf("steps-orphan", PipelinePresets.PocStopName, "failed", now.AddMinutes(-2), now.AddMinutes(-1)));
            db.Add(PocRows.Entry(poc.Id, PocActs.Deployed, "steps-apply"));
            await db.Set<Poc>().Where(p => p.Id == poc.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.LastRunId, "steps-other"));
            return await db.SaveChangesAsync();
        });

        var named = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}/runs/steps-apply/steps");
        var orphan = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}/runs/steps-orphan/steps");

        named.StatusCode.Should().Be(HttpStatusCode.OK, await named.Content.ReadAsStringAsync());
        orphan.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static Run RunOf(string id, string pipeline, string status, DateTimeOffset started, DateTimeOffset? finished, string? summary = null) =>
        new() { Id = id, Project = "poc-ann", Pipeline = pipeline, TicketId = "", Status = status, StartedAt = started, FinishedAt = finished, Summary = summary };

    private static PocAuditEntry ByAnn(PocAuditEntry entry)
    {
        entry.Actor = "ann-person";
        return entry;
    }

    // 2026-12-02-765fa: the server answer is not why an act showed only after a refresh — the read that follows the act's
    // 201 names its run live and lists it running.
    [Fact]
    public async Task Detail_AfterAnActsPost_NamesTheRunLiveAndListsItRunning()
    {
        var poc = await SeedAsync("follow-app");
        await _client.ReadAsync(db => db.Set<Poc>().Where(p => p.Id == poc.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Revision, 1).SetProperty(p => p.ImageDigest, "sha256:" + new string('a', 64))));
        var post = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{poc.Id}/acts/apply", new { });
        post.StatusCode.Should().Be(HttpStatusCode.Created, await post.Content.ReadAsStringAsync());
        var runId = (await Json(post)).GetProperty("runId").GetString();

        var detail = await Json(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}"));

        detail.GetProperty("liveRunId").GetString().Should().Be(runId, detail.GetRawText());
        detail.GetProperty("actRuns")[0].GetProperty("outcome").GetString().Should().Be("running", detail.GetRawText());
    }

    // 2026-12-02-765fa: a variables save's apply is followed the same way — the read after the PUT names its apply run.
    [Fact]
    public async Task Detail_AfterAVariablesSave_NamesTheApplyRunLiveAndListsItRunning()
    {
        var poc = await SeedAsync("follow-vars");
        await _client.ReadAsync(db => db.Set<Poc>().Where(p => p.Id == poc.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Revision, 1).SetProperty(p => p.ImageDigest, "sha256:" + new string('b', 64))));
        var change = new { set = new[] { new { name = "LOG_LEVEL", secret = false, value = "debug" } } };
        var put = await _client.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/variables", change);
        put.StatusCode.Should().Be(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        var applyRunId = (await Json(put)).GetProperty("applyRunId").GetString();
        applyRunId.Should().NotBeNullOrEmpty();

        var detail = await Json(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}"));

        detail.GetProperty("liveRunId").GetString().Should().Be(applyRunId, detail.GetRawText());
        var newest = detail.GetProperty("actRuns")[0];
        newest.GetProperty("runId").GetString().Should().Be(applyRunId);
        newest.GetProperty("act").GetString().Should().Be("apply");
        newest.GetProperty("outcome").GetString().Should().Be("running", detail.GetRawText());
    }

    // 2026-12-02-7754: Delete PoC is followed like the other acts — the read after its 201 names its run live and lists it
    // running, though a remove writes no audit entry (it is found through LastRunId).
    [Fact]
    public async Task Detail_AfterADeletePocPost_ListsTheRemoveRunRunning()
    {
        var poc = await SeedAsync("follow-remove");
        var post = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{poc.Id}/acts/remove", new { confirmName = "follow-remove" });
        post.StatusCode.Should().Be(HttpStatusCode.Created, await post.Content.ReadAsStringAsync());
        var runId = (await Json(post)).GetProperty("runId").GetString();

        var detail = await Json(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}"));

        detail.GetProperty("liveRunId").GetString().Should().Be(runId, detail.GetRawText());
        var newest = detail.GetProperty("actRuns")[0];
        (newest.GetProperty("runId").GetString(), newest.GetProperty("act").GetString(), newest.GetProperty("outcome").GetString())
            .Should().Be((runId, "remove", "running"), detail.GetRawText());
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private Task<Poc> SeedAsync(string name) => _client.ReadAsync(async db =>
    {
        var poc = PocRows.Poc(name, "poc-ann");
        (poc.Owner, poc.State) = ("ann-person", PocStates.Ready);
        return await PocRows.AddAsync(db, poc);
    });
}
