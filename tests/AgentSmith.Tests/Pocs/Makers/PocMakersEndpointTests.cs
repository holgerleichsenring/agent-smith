using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Makers;

/// <summary>
/// 2026-12-01-9351b, over HTTP on an enforcing server: ann shares a PoC with bob. bob then reads it, its variables and its
/// runs' steps and acts on it, but never reaches ann's other PoC; he cannot delete it nor change who makes it. Removed, he
/// is refused at the next request. Only people holding the PoC maker grant are offered and accepted; an admin hands the PoC
/// to bob and ann stays as co-maker; the owner cannot. Every change is in the audit trail.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocMakersEndpointTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task ACoMaker_ReachesTheSharedPoc_NeverTheOwnersOther_AndLosesItOnceRemoved()
    {
        await ObserveAsync();
        var shared = await SeedAsync("mk-shared", "run-mk-shared");
        var other = await SeedAsync("mk-other", "run-mk-other");
        (await GetAsync(Bob, $"/api/pocs/{shared.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var added = await AddAsync(Ann, shared.Id, "bob-person");

        added.StatusCode.Should().Be(HttpStatusCode.OK, await added.Content.ReadAsStringAsync());
        foreach (var path in new[] { "", "/variables", "/revisions", "/runs/run-mk-shared/steps" })
            (await GetAsync(Bob, $"/api/pocs/{shared.Id}{path}")).StatusCode.Should().Be(HttpStatusCode.OK, path);
        foreach (var path in new[] { "", "/variables", "/revisions", "/runs/run-mk-other/steps" })
            (await GetAsync(Bob, $"/api/pocs/{other.Id}{path}")).StatusCode.Should().Be(HttpStatusCode.NotFound, path);
        (await GetAsync(Bob, $"/api/pocs/{shared.Id}/runs/run-mk-other/steps")).StatusCode.Should().Be(HttpStatusCode.NotFound,
            "a run of another PoC is not read through this one");
        var list = await Json(await GetAsync(Bob, "/api/pocs"));
        var rows = list.GetProperty("pocs").EnumerateArray().ToList();
        rows.Select(r => r.GetProperty("id").GetInt64()).Should().Contain(shared.Id).And.NotContain(other.Id);
        rows.Single(r => r.GetProperty("id").GetInt64() == shared.Id).GetProperty("sharedWithYou").GetBoolean().Should().BeTrue();

        var makerId = (await Json(added)).GetProperty("coMakers")[0].GetProperty("id").GetInt64();
        (await _client.CallAsync(Ann, HttpMethod.Delete, $"/api/pocs/{shared.Id}/makers/{makerId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetAsync(Bob, $"/api/pocs/{shared.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Trail(shared.Id)).Should().Equal(PocActs.MakerAdded, PocActs.MakerRemoved);
    }

    [Fact]
    public async Task ACoMaker_ActsButNeitherDeletesNorManagesPeople()
    {
        await ObserveAsync();
        var poc = await SeedAsync("mk-acts", null);
        await AddAsync(Ann, poc.Id, "bob-person");

        var stop = await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/{poc.Id}/acts/stop", new { });
        var delete = await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/{poc.Id}/acts/delete", new { confirmName = "mk-acts" });
        var remove = await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/{poc.Id}/acts/remove", new { confirmName = "mk-acts" }); // 765fb

        stop.StatusCode.Should().Be(HttpStatusCode.Created, await stop.Content.ReadAsStringAsync());
        delete.StatusCode.Should().Be(HttpStatusCode.NotFound);
        remove.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GetAsync(Bob, $"/api/pocs/{poc.Id}/makers/candidates")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AddAsync(Bob, poc.Id, "ann-person")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var detail = await Json(await GetAsync(Bob, $"/api/pocs/{poc.Id}"));
        detail.GetProperty("acts").GetProperty("delete").GetBoolean().Should().BeFalse();
        detail.GetProperty("acts").GetProperty("remove").GetBoolean().Should().BeFalse();
        detail.GetProperty("makers").GetProperty("mayManage").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Candidates_OnlyPocMakers_ANonMakerIsRefused()
    {
        await ObserveAsync();
        var poc = await SeedAsync("mk-cand", null);

        var candidates = (await Json(await GetAsync(Ann, $"/api/pocs/{poc.Id}/makers/candidates"))).GetProperty("candidates")
            .EnumerateArray().Select(c => c.GetProperty("subject").GetString()).ToList();
        var refused = await AddAsync(Ann, poc.Id, "readers-person");

        candidates.Should().Contain("bob-person").And.NotContain("readers-person").And.NotContain("ann-person", "the owner");
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("PoC maker grant");
    }

    [Fact]
    public async Task Owner_AnAdminHandsItOver_TheFormerOwnerStaysCoMaker_TheOwnerCannot()
    {
        await ObserveAsync();
        var poc = await SeedAsync("mk-owner", null);

        (await _client.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/owner", new { subject = "bob-person" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden, "handing a PoC over needs pocs.admin");
        var handed = await _client.CallAsync(Admins, HttpMethod.Put, $"/api/pocs/{poc.Id}/owner", new { subject = "bob-person" });

        handed.StatusCode.Should().Be(HttpStatusCode.OK, await handed.Content.ReadAsStringAsync());
        var row = await Row(poc.Id);
        (row.Owner, row.OwnerName, row.Folder, row.Branch).Should().Be(("bob-person", "bob-person", poc.Folder, poc.Branch));
        row.Makers.Select(m => m.Principal).Should().Equal("ann-person");
        (await Json(await GetAsync(Bob, $"/api/pocs/{poc.Id}"))).GetProperty("acts").GetProperty("delete").GetBoolean().Should().BeTrue();
        (await Trail(poc.Id)).Should().Equal(PocActs.OwnerChanged);
    }

    // 2026-12-02-d5fb: the PoC moves into bob's poc- project, made with his reader binding as an import makes it; its folder
    // and branch stay. Its next run lands there: ann, bound only to poc-ann and no longer a maker, reads it neither through
    // the run routes nor through the PoC, while the run she saw before the change stays hers to read; bob reads the new one.
    [Fact]
    public async Task Owner_AChangeMovesThePoc_ItsNextRunsLeaveTheFormerOwnersProject_PastRunsStay()
    {
        await ObserveAsync();
        var poc = await SeedAsync("mk-move", "run-mk-move-past");
        await SeedRunAsync("run-mk-move-past", live: false);

        var handed = await _client.CallAsync(Admins, HttpMethod.Put, $"/api/pocs/{poc.Id}/owner", new { subject = "bob-person" });

        handed.StatusCode.Should().Be(HttpStatusCode.OK, await handed.Content.ReadAsStringAsync());
        var row = await Row(poc.Id);
        row.Project.Should().StartWith("poc-").And.NotBe("poc-ann");
        (row.Folder, row.Branch).Should().Be((poc.Folder, poc.Branch));
        fixture.Projects.Should().Contain(p => p.Id == row.Project);
        (await Reasons(poc.Id)).Should().ContainSingle().Which.Should().EndWith($"moved from poc-ann to {row.Project}");
        var annId = row.Makers.Single(m => m.Principal == "ann-person").Id;
        (await _client.CallAsync(Admins, HttpMethod.Delete, $"/api/pocs/{poc.Id}/makers/{annId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        var stop = await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/{poc.Id}/acts/stop", new { });

        stop.StatusCode.Should().Be(HttpStatusCode.Created, await stop.Content.ReadAsStringAsync());
        var next = (await Row(poc.Id)).LastRunId!;
        (await _client.ReadAsync(db => db.Set<Run>().AsNoTracking().SingleAsync(r => r.Id == next))).Project.Should().Be(row.Project);
        (await GetAsync(Ann, $"/api/runs/{next}/steps")).StatusCode.Should().NotBe(HttpStatusCode.OK, "the former owner's binding is on poc-ann");
        (await GetAsync(Ann, $"/api/pocs/{poc.Id}/runs/{next}/steps")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GetAsync(Ann, "/api/runs/run-mk-move-past/steps")).StatusCode.Should().Be(HttpStatusCode.OK, "past runs stay where they ran");
        (await GetAsync(Bob, $"/api/pocs/{poc.Id}/runs/{next}/steps")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Owner_AChangeWhileARunIsUnderWay_IsRefused_NothingChanges()
    {
        await ObserveAsync();
        var poc = await SeedAsync("mk-busy", "run-mk-busy");
        await SeedRunAsync("run-mk-busy", live: true);

        var refused = await _client.CallAsync(Admins, HttpMethod.Put, $"/api/pocs/{poc.Id}/owner", new { subject = "bob-person" });

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("under way");
        var row = await Row(poc.Id);
        (row.Owner, row.Project).Should().Be(("ann-person", "poc-ann"));
        (await Trail(poc.Id)).Should().BeEmpty();
    }

    private Task<Poc> Row(long id) =>
        _client.ReadAsync(db => db.Set<Poc>().AsNoTracking().Include(p => p.Makers).SingleAsync(p => p.Id == id));

    private Task<List<string>> Reasons(long pocId) => _client.ReadAsync(async db =>
        await db.Set<PocAuditEntry>().AsNoTracking().Where(e => e.PocId == pocId).Select(e => e.Reason).ToListAsync());

    private Task SeedRunAsync(string runId, bool live) => _client.ReadAsync(async db =>
    {
        db.Add(new Run
        {
            Id = runId, Project = "poc-ann", Pipeline = AgentSmith.Contracts.Commands.PipelinePresets.PocDeployName, TicketId = "",
            Status = live ? "running" : "done", StartedAt = DateTimeOffset.UtcNow.AddMinutes(-1), FinishedAt = live ? null : DateTimeOffset.UtcNow,
        });
        return await db.SaveChangesAsync();
    });

    private async Task ObserveAsync()
    {
        await using var scope = fixture.Server.Services.CreateAsyncScope();
        var now = DateTimeOffset.UtcNow;
        await scope.ServiceProvider.GetRequiredService<IObservedCallerStore>().UpsertAsync(
            [.. new[] { Ann, Bob, Readers }.Select(g => new ObservedCaller($"{g}-person", "sub", $"{g}-person", [], [g], false, now, now))],
            default);
    }

    private Task<Poc> SeedAsync(string name, string? runId) => _client.ReadAsync(async db =>
    {
        var poc = PocRows.Poc(name, "poc-ann");
        poc.LastRunId = runId;
        return await PocRows.AddAsync(db, poc);
    });

    private Task<HttpResponseMessage> AddAsync(string group, long pocId, string subject) =>
        _client.CallAsync(group, HttpMethod.Post, $"/api/pocs/{pocId}/makers", new { subject });

    private Task<HttpResponseMessage> GetAsync(string group, string path) => _client.CallAsync(group, HttpMethod.Get, path);

    private Task<List<string>> Trail(long pocId) => _client.ReadAsync(async db =>
        await db.Set<PocAuditEntry>().AsNoTracking().Where(e => e.PocId == pocId).OrderBy(e => e.Id).Select(e => e.Act).ToListAsync());

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
