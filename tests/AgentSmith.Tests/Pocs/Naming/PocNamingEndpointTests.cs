using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Naming;

/// <summary>
/// 2026-12-01-b518d, over HTTP on an enforcing server: the address check answers free, taken or invalid (a PoC's own address
/// is free for it); the owner and an admin retitle a PoC, another person gets the empty 404; an address change of a deployed
/// PoC queues poc-apply and frees the old address, of a never-deployed one queues nothing; a taken address and a live run
/// are refused. The key never changes.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocNamingEndpointTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task AddressCheck_FreeTakenInvalid_AndAPocsOwnAddressIsFreeForIt()
    {
        var poc = await SeedAsync("chk-held", deployed: true);

        var free = await CheckAsync("chk-free");
        var taken = await CheckAsync("chk-held");
        var invalid = await CheckAsync("Not A Label");
        var own = await CheckAsync("chk-held", poc.Id);

        free.GetProperty("available").GetBoolean().Should().BeTrue();
        taken.GetProperty("available").GetBoolean().Should().BeFalse();
        taken.GetProperty("reason").GetString().Should().Contain("is taken");
        invalid.GetProperty("reason").GetString().Should().Contain("is not a PoC address");
        own.GetProperty("available").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Title_TheOwnerAndAnAdminRetitle_AnotherPersonGetsTheEmpty404_AnOverLongTitleIsRefused()
    {
        var poc = await SeedAsync("title-app", deployed: true);

        (await PutAsync(Ann, poc.Id, "title", new { title = "Shift planner" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PutAsync(GrantedAdmin, poc.Id, "title", new { title = "Shift planner v2" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PutAsync(Bob, poc.Id, "title", new { title = "Mine" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var tooLong = await PutAsync(Ann, poc.Id, "title", new { title = new string('t', 81) });

        tooLong.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await tooLong.Content.ReadAsStringAsync()).Should().Contain("pocs.display.title_max_chars");
        var row = await RowAsync(poc.Id);
        (row.Title, row.Name).Should().Be(("Shift planner v2", "title-app"));
    }

    [Fact]
    public async Task Address_ADeployedPocsChange_QueuesPocApply_AndFreesTheOldAddress()
    {
        var poc = await SeedAsync("addr-old", deployed: true);

        var moved = await PutAsync(Ann, poc.Id, "address", new { address = "addr-new" });

        moved.StatusCode.Should().Be(HttpStatusCode.OK, await moved.Content.ReadAsStringAsync());
        var answer = JsonDocument.Parse(await moved.Content.ReadAsStringAsync()).RootElement;
        answer.GetProperty("host").GetString().Should().Be("addr-new.poc.example.internal");
        var runId = answer.GetProperty("applyRunId").GetString();
        fixture.Queued.Should().ContainSingle(q => q.RunId == runId).Which.PipelineName.Should().Be(PipelinePresets.PocApplyName);
        var row = await RowAsync(poc.Id);
        (row.Address, row.LiveName, row.Name).Should().Be(("addr-new", "addr-new", "addr-old"), "the key stays");
        (await CheckAsync("addr-old")).GetProperty("available").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Address_ANeverDeployedPoc_QueuesNothing_ATakenAddressAndALiveRunAreRefused()
    {
        var fresh = await SeedAsync("addr-fresh", deployed: false);
        await SeedAsync("addr-other", deployed: true);
        var busy = await SeedAsync("addr-busy", deployed: true);
        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PocRunGate>().ClaimAsync(busy, PipelinePresets.PocDeployName, "deploying", default);

        var moved = JsonDocument.Parse(await (await PutAsync(Ann, fresh.Id, "address", new { address = "addr-fresh-2" })).Content.ReadAsStringAsync()).RootElement;
        var taken = await PutAsync(Ann, fresh.Id, "address", new { address = "addr-other" });
        var live = await PutAsync(Ann, busy.Id, "address", new { address = "addr-busy-2" });

        moved.GetProperty("applyRunId").ValueKind.Should().Be(JsonValueKind.Null);
        taken.StatusCode.Should().Be(HttpStatusCode.Conflict);
        live.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await live.Content.ReadAsStringAsync()).Should().Contain("in progress");
        (await RowAsync(busy.Id)).Address.Should().Be("addr-busy");
    }

    // 2026-12-02-765fb: a PoC migrated from the old deleted state without its live address takes its own address back.
    [Fact]
    public async Task Address_AnUndeployedPocWithoutItsLiveAddress_TakesItsOwnAddressBack()
    {
        var poc = await SeedAsync("addr-back", deployed: false);
        await _client.ReadAsync(db => db.Set<Poc>().Where(p => p.Id == poc.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.State, PocStates.Undeployed).SetProperty(p => p.LiveName, (string?)null)));

        var back = await PutAsync(Ann, poc.Id, "address", new { address = "addr-back" });

        back.StatusCode.Should().Be(HttpStatusCode.OK, await back.Content.ReadAsStringAsync());
        JsonDocument.Parse(await back.Content.ReadAsStringAsync()).RootElement.GetProperty("applyRunId").ValueKind.Should().Be(JsonValueKind.Null);
        (await RowAsync(poc.Id)).LiveName.Should().Be("addr-back");
    }

    private async Task<JsonElement> CheckAsync(string address, long? pocId = null)
    {
        var response = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/address-check?address={address}{(pocId is { } id ? $"&pocId={id}" : "")}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private Task<HttpResponseMessage> PutAsync(string group, long pocId, string what, object body) =>
        _client.CallAsync(group, HttpMethod.Put, $"/api/pocs/{pocId}/{what}", body);

    private Task<Poc> RowAsync(long pocId) => _client.ReadAsync(db => db.Set<Poc>().AsNoTracking().SingleAsync(p => p.Id == pocId));

    private Task<Poc> SeedAsync(string name, bool deployed) => _client.ReadAsync(async db =>
    {
        var poc = PocRows.Poc(name, "poc-ann");
        (poc.Owner, poc.State) = ("ann-person", deployed ? PocStates.Ready : PocStates.Importing);
        if (!deployed) (poc.Revision, poc.ImageDigest) = (null, null);
        return await PocRows.AddAsync(db, poc);
    });
}
