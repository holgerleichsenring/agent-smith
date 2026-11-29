using System.Net;
using AgentSmith.Contracts.Persistence;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;

namespace AgentSmith.Tests.Server.Auth;

/// <summary>
/// 2026-11-29-c7c2a: a run's result, plan, spec and analysis markdown are read over
/// GET /api/runs/{runId}/documents/{name}, through the real readers over the stored artifacts.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class RunDocumentEndpointTests(ProjectScopeAuthorityFixture fixture)
    : IClassFixture<ProjectScopeAuthorityFixture>
{
    [Fact]
    public async Task RunDocument_AStoredResult_AnswersTheMarkdown()
    {
        const string runId = "2026-11-29T10-00-00-a001";
        await SeedRunAsync(runId, "alpha");
        await Store.WriteResultMarkdownAsync(runId, "# Run Result\n\nshipped.", CancellationToken.None);

        var response = await SendAsync(AlphaTeam, $"/api/runs/{runId}/documents/result");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/markdown");
        (await response.Content.ReadAsStringAsync()).Should().Be("# Run Result\n\nshipped.");
    }

    [Fact]
    public async Task RunDocument_EachName_ReadsItsOwnDocument()
    {
        const string runId = "2026-11-29T10-00-00-a002";
        await SeedRunAsync(runId, "alpha");
        await Store.WritePlanMarkdownAsync(runId, "the plan", CancellationToken.None);
        await Store.WriteSpecMarkdownAsync(runId, "- done: the spec", CancellationToken.None);
        await Store.WriteAnalyzeMarkdownAsync(runId, "the analysis", CancellationToken.None);

        (await ReadAsync(runId, "plan")).Should().Be("the plan");
        (await ReadAsync(runId, "spec")).Should().Be("- the spec", "the spec reader strips the legacy done prefix as before");
        (await ReadAsync(runId, "analysis")).Should().Be("the analysis");
    }

    [Fact]
    public async Task RunDocument_NoDocument_Answers404()
    {
        const string runId = "2026-11-29T10-00-00-a003";
        await SeedRunAsync(runId, "alpha");

        (await SendAsync(AlphaTeam, $"/api/runs/{runId}/documents/plan")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RunDocument_AnUnknownName_Answers404()
    {
        const string runId = "2026-11-29T10-00-00-a004";
        await SeedRunAsync(runId, "alpha");
        await Store.WriteResultMarkdownAsync(runId, "# Run Result", CancellationToken.None);

        (await SendAsync(AlphaTeam, $"/api/runs/{runId}/documents/secrets")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RunDocument_AHiddenProjectsRun_AnswersAnEmpty404()
    {
        const string runId = "2026-11-29T10-00-00-a005";
        await SeedRunAsync(runId, "beta");
        await Store.WriteResultMarkdownAsync(runId, "# beta's result", CancellationToken.None);

        var foreign = await SendAsync(AlphaTeam, $"/api/runs/{runId}/documents/result");
        var admin = await SendAsync(Admins, $"/api/runs/{runId}/documents/result");

        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await foreign.Content.ReadAsByteArrayAsync()).Should().BeEmpty();
        admin.StatusCode.Should().Be(HttpStatusCode.OK, "a global holder reads every project's run");
    }

    private IRunArtifactStore Store => fixture.Server.Services.GetRequiredService<IRunArtifactStore>();

    private Task SeedRunAsync(string runId, string project) =>
        fixture.SeedAsync(db => ProjectScopeRows.RunAsync(db, runId, project));

    private async Task<string> ReadAsync(string runId, string name) =>
        await (await SendAsync(AlphaTeam, $"/api/runs/{runId}/documents/{name}")).Content.ReadAsStringAsync();

    private Task<HttpResponseMessage> SendAsync(string group, string path) =>
        fixture.Server.Client.SendAsync(fixture.As(group, HttpMethod.Get, path));
}
