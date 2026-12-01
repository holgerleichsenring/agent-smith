using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Runs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs;

/// <summary>
/// 2026-12-01-7adeb over HTTP on an enforcing server: a failed revision is retried as a new poc-deploy run of the SAME
/// revision — the detail answer names it in retryRevision, the retry queues it, after which the PoC no longer reads failed
/// and nothing is offered; another person's PoC is an empty 404; a revision the rule refuses answers 409 naming why.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocRetryEndpointTests(PocImportFixture fixture) : IClassFixture<PocImportFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task Retry_AFailedRevision_QueuesPocDeployOfTheSameRevision_AndTheFailureClears()
    {
        var poc = await SeedAsync(RunStatuses.Failed);
        (await DetailAsync(poc.Id)).GetProperty("retryRevision").GetInt32().Should().Be(1);

        var response = await RetryAsync(Ann, poc.Id, 1);

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var answer = (await response.Content.ReadFromJsonAsync<PocImportClient.StartAnswer>())!;
        (answer.PocId, answer.Revision).Should().Be((poc.Id, 1));
        var queued = fixture.Queued.Single(q => q.RunId == answer.RunId);
        queued.PipelineName.Should().Be(PipelinePresets.PocDeployName);
        queued.Context![ContextKeys.PocRevision].ToString().Should().Be("1");
        var revisions = await _client.ReadAsync(db => db.Set<PocRevision>().AsNoTracking().Where(r => r.PocId == poc.Id).ToListAsync());
        revisions.Should().ContainSingle().Which.RunId.Should().Be(answer.RunId);
        var detail = await DetailAsync(poc.Id);
        detail.GetProperty("state").GetString().Should().Be(PocStates.Importing);
        detail.GetProperty("lastFailure").ValueKind.Should().Be(JsonValueKind.Null);
        detail.GetProperty("retryRevision").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Retry_AnotherPersonsPoc_IsAnEmpty404()
    {
        var poc = await SeedAsync(RunStatuses.Failed);

        var response = await RetryAsync(Bob, poc.Id, 1);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Retry_ASuccessfulRunOrAPurgedUncommittedUpload_Is409NamingWhy_AndNothingIsOffered()
    {
        var fine = await SeedAsync(RunStatuses.Success);
        var purged = await SeedAsync(RunStatuses.Failed, upload: false);

        var notFailed = await RetryAsync(Ann, fine.Id, 1);
        var gone = await RetryAsync(Ann, purged.Id, 1);

        notFailed.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await notFailed.Content.ReadAsStringAsync()).Should().Contain("did not fail");
        gone.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await gone.Content.ReadAsStringAsync()).Should().Contain("upload of revision 1 is gone");
        (await DetailAsync(purged.Id)).GetProperty("retryRevision").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private async Task<JsonElement> DetailAsync(long pocId)
    {
        var response = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{pocId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private Task<HttpResponseMessage> RetryAsync(string group, long pocId, int n) =>
        _client.CallAsync(group, HttpMethod.Post, $"/api/pocs/{pocId}/revisions/{n}/retry");

    // A never-deployed PoC whose poc-deploy run of revision 1 ended with the given status; validated, not yet committed.
    private async Task<Poc> SeedAsync(string status, bool upload = true)
    {
        Poc poc = null!;
        await fixture.SeedAsync(async db =>
        {
            var row = PocRows.Poc("r" + Guid.NewGuid().ToString("N")[..8], "poc-ann");
            (row.Owner, row.State, row.Revision, row.ImageDigest) = ("ann-person", PocStates.Importing, null, null);
            row.LastRunId = $"run-{row.Name}";
            db.Add(new Run
            {
                Id = row.LastRunId, Project = "poc-ann", Pipeline = PipelinePresets.PocDeployName, TicketId = "", Status = status,
                Summary = "the build failed", StartedAt = DateTimeOffset.UtcNow.AddMinutes(-2), FinishedAt = DateTimeOffset.UtcNow,
            });
            poc = await PocRows.AddAsync(db, row);
            var set = upload
                ? (await new ReferenceSetRepository(db).AddAsync("poc-upload:retry",
                    [new ReferenceFile { RelativePath = "a.zip", MediaType = "application/zip", Content = [1] }], default)).SetId
                : "gone";
            db.Add(new PocRevision
            {
                PocId = poc.Id, Number = 1, UploadSession = "poc-upload:retry", UploadId = set, Actor = "ann-person",
                State = PocRevisionStates.Validated, RunId = row.LastRunId,
            });
            await db.SaveChangesAsync();
        });
        return poc;
    }
}
