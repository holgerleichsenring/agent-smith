using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a, over HTTP on an enforcing server: only a pocs.admin hands a PoC over, into a configured project that
/// is not a PoC's own, naming the repo when the project has several; a deleted PoC or one never committed is refused. A
/// transfer that ran answers 202 with its run and the conversation it opened in the project for the admin, which holds
/// the PoC's files as one upload and gets the brief as its first turn; a failed run answers 422 and leaves no
/// conversation. The detail names each hand-over, the conversation only to its owner.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocTransferEndpointTests(PocTransferFixture fixture) : IClassFixture<PocTransferFixture>
{
    private const string AdminPrincipal = $"{GrantedAdmin}-person";
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task Targets_ForAnAdmin_ListTheProjects_WithoutThePocsOwn_AndRefuseAMaker()
    {
        var poc = await SeedAsync("targets-app");

        var admin = await _client.CallAsync(GrantedAdmin, HttpMethod.Get, $"/api/pocs/{poc.Id}/transfer");
        var maker = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}/transfer");

        admin.StatusCode.Should().Be(HttpStatusCode.OK);
        var choices = await Json(admin);
        (choices.GetProperty("branch").GetString(), choices.GetProperty("folder").GetString())
            .Should().Be(($"poc-transfer/{poc.Id}-targets-app", $"poc/{poc.Id}-targets-app"), "an older key is prefixed with the id");
        var projects = choices.GetProperty("projects").EnumerateArray().ToDictionary(p => p.GetProperty("project").GetString()!,
            p => p.GetProperty("repos").EnumerateArray().Select(r => r.GetString()).ToList());
        projects.Should().ContainKey("shop").WhoseValue.Should().Equal("product");
        projects["duo"].Should().Equal("api", "web");
        projects.Should().NotContainKey("poc-ann");
        maker.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await maker.Content.ReadAsStringAsync()).Should().Contain("pocs.admin");
    }

    [Theory]
    [InlineData("poc-ann", null, "is no project a PoC can be handed to")]
    [InlineData("duo", null, "has 2 repos (api, web)")]
    [InlineData("duo", "mobile", "has no repo 'mobile'")]
    public async Task Transfer_ToAProjectThatCannotTakeIt_IsABadRequest(string project, string? repo, string said)
    {
        var poc = await SeedAsync($"bad-{project}-{repo}");

        var response = await _client.CallAsync(GrantedAdmin, HttpMethod.Post, $"/api/pocs/{poc.Id}/transfer", new { project, repo });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(said);
    }

    [Fact]
    public async Task Transfer_ByAMaker_IsForbidden_ADeletedOrUncommittedPoc_IsAConflict()
    {
        var mine = await SeedAsync("maker-app");
        var deleted = await SeedAsync("deleted-app", state: PocStates.Deleted);
        var raw = await SeedAsync("raw-app", commit: null);

        var maker = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{mine.Id}/transfer", new { project = "shop" });
        var gone = await _client.CallAsync(GrantedAdmin, HttpMethod.Post, $"/api/pocs/{deleted.Id}/transfer", new { project = "shop" });
        var uncommitted = await _client.CallAsync(GrantedAdmin, HttpMethod.Post, $"/api/pocs/{raw.Id}/transfer", new { project = "shop" });

        maker.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        gone.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await gone.Content.ReadAsStringAsync()).Should().Contain("is deleted");
        uncommitted.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await uncommitted.Content.ReadAsStringAsync()).Should().Contain("no revision committed");
    }

    [Fact]
    public async Task Transfer_ThatRan_Answers202_WithAConversationHoldingTheFiles_AndTheBriefAsItsFirstTurn()
    {
        var poc = await SeedAsync("shop-app");

        var response = await _client.CallAsync(GrantedAdmin, HttpMethod.Post, $"/api/pocs/{poc.Id}/transfer",
            new { project = "shop", note = "Ship it before spring." });

        response.StatusCode.Should().Be(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        var answer = await Json(response);
        var (session, dialog) = (answer.GetProperty("sessionId").GetString()!, answer.GetProperty("dialogId").GetString()!);
        (answer.GetProperty("project").GetString(), answer.GetProperty("repo").GetString()).Should().Be(("shop", "product"));
        answer.GetProperty("notes").GetArrayLength().Should().Be(0);
        var order = fixture.Runs.Orders.Should().ContainSingle(o => o.PocId == poc.Id).Subject;
        (order.Revision, order.Actor, order.SessionId, order.DialogId).Should().Be((2, AdminPrincipal, session, dialog));
        var opened = await _client.ReadAsync(db => db.Set<SpecDialogSession>().AsNoTracking().SingleAsync(s => s.SessionId == session));
        (opened.Project, opened.UserId, opened.ThreadId).Should().Be(("shop", AdminPrincipal, dialog));
        (await _client.ReadAsync(db => db.Set<ReferenceFile>().AsNoTracking().Where(f => f.SessionId == session).Select(f => f.RelativePath).ToListAsync()))
            .Should().Contain("app.py");
        await fixture.Briefs.AllAsync();
        fixture.TurnsOn.Should().Contain(session);
    }

    [Fact]
    public async Task Transfer_WhoseRunFailed_Answers422_AndLeavesNoConversation()
    {
        var poc = await SeedAsync("failing-app");
        fixture.Runs.Failure = "the push was refused";
        HttpResponseMessage response;
        try
        {
            response = await _client.CallAsync(GrantedAdmin, HttpMethod.Post, $"/api/pocs/{poc.Id}/transfer", new { project = "shop" });
        }
        finally
        {
            fixture.Runs.Failure = null;
        }

        response.StatusCode.Should().Be((HttpStatusCode)422);
        (await response.Content.ReadAsStringAsync()).Should().Contain("the push was refused");
        var order = fixture.Runs.Orders.Single(o => o.PocId == poc.Id);
        (await _client.ReadAsync(db => db.Set<SpecDialogSession>().AsNoTracking().AnyAsync(s => s.SessionId == order.SessionId))).Should().BeFalse();
    }

    [Fact]
    public async Task Detail_NamesTheHandOver_TheConversationOnlyToItsOwner()
    {
        var poc = await SeedAsync("handed-app");
        var mark = new PocTransferMark("shop", "product", "poc-transfer/handed-app", "poc/handed-app", "abc", 2, "s-77", "d-77", AdminPrincipal, "Admin");
        await _client.ReadAsync(async db =>
        {
            db.Add(new PocAuditEntry { PocId = poc.Id, AtTicks = 5, Actor = AdminPrincipal, Act = PocActs.Transferred, RunId = "run-h", TransferJson = mark.ToJson() });
            return await db.SaveChangesAsync();
        });

        var admin = await Json(await _client.CallAsync(GrantedAdmin, HttpMethod.Get, $"/api/pocs/{poc.Id}"));
        var maker = await Json(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}"));

        admin.GetProperty("mayTransfer").GetBoolean().Should().BeTrue();
        var seen = admin.GetProperty("transfers")[0];
        (seen.GetProperty("project").GetString(), seen.GetProperty("by").GetString(), seen.GetProperty("sessionId").GetString())
            .Should().Be(("shop", "Admin", "s-77"));
        maker.GetProperty("mayTransfer").GetBoolean().Should().BeFalse();
        maker.GetProperty("transfers")[0].GetProperty("sessionId").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    // Revision 1 committed, revision 2 committed and running — so the transfer copies revision 2.
    private Task<Poc> SeedAsync(string name, string state = PocStates.Ready, string? commit = "c0ffee") => _client.ReadAsync(async db =>
    {
        var poc = PocRows.Poc(name, "poc-ann");
        (poc.Owner, poc.State, poc.Revision) = ("ann-person", state, 2);
        await PocRows.AddAsync(db, poc);
        foreach (var number in new[] { 1, 2 })
            db.Add(new PocRevision
            {
                PocId = poc.Id, Number = number, UploadSession = "s", UploadId = $"{name}-{number}", State = PocRevisionStates.Built,
                Actor = "ann-person", CommitSha = commit is null ? null : $"{commit}{number}",
            });
        await db.SaveChangesAsync();
        return poc;
    });
}
