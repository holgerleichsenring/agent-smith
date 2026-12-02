using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Acts;

/// <summary>
/// 2026-12-01-b518, over HTTP on an enforcing server through the real token, role mapping and project-scope middleware: a
/// global admin by a PERSON grant (no group, no binding) reads and acts on a PoC in another person's poc- project — the list,
/// the detail, its revisions, a revision page, the Rollout page and the variables — exactly as the owner does.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocAdminViewTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task PersonGrantedAdmin_ReadsEveryPocPage_OfAnotherPersonsPoc()
    {
        var poc = await SeedAsync("admin-view");

        var list = await Json(await _client.CallAsync(GrantedAdmin, HttpMethod.Get, "/api/pocs"));
        list.GetProperty("pocs").EnumerateArray().Select(p => p.GetProperty("id").GetInt64()).Should().Contain(poc.Id);
        foreach (var path in new[]
                 {
                     $"/api/pocs/{poc.Id}", $"/api/pocs/{poc.Id}/revisions", $"/api/pocs/{poc.Id}/revisions/1",
                     $"/api/pocs/{poc.Id}/rollouts/run-admin-view", $"/api/pocs/{poc.Id}/variables",
                 })
        {
            var response = await _client.CallAsync(GrantedAdmin, HttpMethod.Get, path);
            response.StatusCode.Should().Be(HttpStatusCode.OK, path);
        }
        var detail = await Json(await _client.CallAsync(GrantedAdmin, HttpMethod.Get, $"/api/pocs/{poc.Id}"));
        detail.GetProperty("mayAct").GetBoolean().Should().BeTrue();
        detail.GetProperty("acts").GetProperty("stop").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task PersonGrantedAdmin_ActsOnAnotherPersonsPoc()
    {
        var poc = await SeedAsync("admin-act");

        var response = await _client.CallAsync(GrantedAdmin, HttpMethod.Post, $"/api/pocs/{poc.Id}/acts/stop", new { });

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        fixture.Queued.Should().Contain(q => q.PipelineName == PipelinePresets.PocStopName && q.ProjectName == "poc-ann");
    }

    // 2026-12-01-b518b: the incident — an import whose run failed at the source commit, nothing deployed.
    [Fact]
    public async Task AnImportWhoseRunFailed_ListsAndDetailsAsFailed_WithTheRunsSentence()
    {
        const string sentence = "Revision 1 of 'failed-import' could not be committed: the clone failed";
        var poc = await SeedAsync("failed-import", deployed: false, lastRun: ("failed", sentence));

        var item = (await Json(await _client.CallAsync(GrantedAdmin, HttpMethod.Get, "/api/pocs"))).GetProperty("pocs").EnumerateArray()
            .Single(p => p.GetProperty("id").GetInt64() == poc.Id);
        var detail = await Json(await _client.CallAsync(GrantedAdmin, HttpMethod.Get, $"/api/pocs/{poc.Id}"));

        foreach (var answer in new[] { item, detail })
        {
            answer.GetProperty("state").GetString().Should().Be(PocStates.Failed);
            answer.GetProperty("lastFailure").GetProperty("sentence").GetString().Should().Be(sentence);
            answer.GetProperty("lastFailure").GetProperty("pipeline").GetString().Should().Be(PipelinePresets.PocDeployName);
        }
        detail.GetProperty("deletePending").GetBoolean().Should().BeFalse("the row stays importing");
        (detail.GetProperty("acts").GetProperty("delete").GetBoolean(), detail.GetProperty("acts").GetProperty("remove").GetBoolean())
            .Should().Be((false, true), "2026-12-02-765fc: nothing was deployed; Delete PoC removes it");
    }

    [Fact]
    public async Task ADeployedPocWhoseLastRunFailed_KeepsItsState_AndSaysTheFailure()
    {
        var poc = await SeedAsync("failed-act", deployed: true, lastRun: ("failed", "the stop failed"));
        var ok = await SeedAsync("fine-act", deployed: true, lastRun: ("success", "stopped"));

        var detail = await Json(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}"));
        var fine = await Json(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{ok.Id}"));

        detail.GetProperty("state").GetString().Should().Be(PocStates.Ready);
        detail.GetProperty("lastFailure").GetProperty("sentence").GetString().Should().Be("the stop failed");
        fine.GetProperty("lastFailure").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, response.RequestMessage?.RequestUri?.ToString());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private Task<Poc> SeedAsync(string name, bool deployed = true, (string Status, string Summary)? lastRun = null) => _client.ReadAsync(async db =>
    {
        var poc = PocRows.Poc(name, "poc-ann");
        (poc.Owner, poc.State) = ("ann-person", deployed ? PocStates.Ready : PocStates.Importing);
        if (!deployed) (poc.Revision, poc.ImageDigest) = (null, null);
        if (lastRun is { } last)
        {
            poc.LastRunId = $"last-{name}";
            db.Add(new Run
            {
                Id = poc.LastRunId, Project = "poc-ann", Pipeline = PipelinePresets.PocDeployName, Status = last.Status,
                Summary = last.Summary, StartedAt = DateTimeOffset.UtcNow.AddMinutes(-2), FinishedAt = DateTimeOffset.UtcNow,
            });
        }
        await PocRows.AddAsync(db, poc);
        db.Add(new PocRevision
        {
            PocId = poc.Id, Number = 1, UploadSession = "s", UploadId = $"{name}-1", State = PocRevisionStates.Built, Actor = "ann-person",
            Digest = PocRows.Digest, RolloutState = PocRolloutStates.Healthy, RunId = $"run-{name}",
        });
        await db.SaveChangesAsync();
        return poc;
    });
}
