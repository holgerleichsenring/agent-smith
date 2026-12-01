using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Tests.Pocs.Scan;
using FluentAssertions;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Commit;

/// <summary>
/// 2026-11-23-933dc, real git: the commit step writes a passed revision into its PoC's folder and publishes the sha; a
/// revision older than the PoC's latest is never written, and one already committed reuses its sha without a clone.
/// </summary>
public sealed class PocSourceCommitHandlerTests : IAsyncDisposable
{
    private readonly PocScanRig _scan = new();

    [Fact]
    public async Task Commit_APassedRevision_LandsInItsFolder_AndPublishesTheSha()
    {
        await using var git = await PocGitRig.CreateAsync();
        if (git is null) return;
        Passed(1);
        var context = Context(git, 1);

        var result = await Handler(git).ExecuteAsync(context, default);

        result.IsSuccess.Should().BeTrue(result.Message);
        var sha = _scan.Store.Rows[1].CommitSha!;
        (await git.OriginAsync("rev-parse", PocGitRig.Branch)).Should().Be(sha);
        context.Pipeline.Get<string>(ContextKeys.PocSourceCommitSha).Should().Be(sha);
        (await git.OriginAsync("show", "-s", "--format=%s", PocGitRig.Branch)).Should().Be("poc todo r1");
        result.Message.Should().Contain($"on {PocGitRig.Branch}");
    }

    [Fact]
    public async Task Commit_AProjectWhoseFirstRepoIsAnother_CommitsToTheTargetsSourceRepo()
    {
        await using var git = await PocGitRig.CreateAsync();
        if (git is null) return;
        Passed(1);
        var other = new RepoConnection { Name = "elsewhere", Type = RepoType.GitHub, Url = "/nonexistent/elsewhere.git", DefaultBranch = "main" };
        var context = new PocSourceCommitContext(new PipelineContext(), new ResolvedProject { Name = "poc-ann", Repos = [other, git.Repo] },
            new PocSeeds(7, 1, "ann-sub", false, null, []));

        var result = await Handler(git).ExecuteAsync(context, default);

        result.IsSuccess.Should().BeTrue(result.Message);
        (await git.OriginAsync("rev-parse", PocGitRig.Branch)).Should().Be(_scan.Store.Rows[1].CommitSha);
    }

    // 2026-12-01-b518a: the incident — the repo's connection says develop, the repo holds only main.
    [Fact]
    public async Task Commit_ARepoConfiguredWithABranchItLacks_CutsThePocBranchFromItsOwnDefault()
    {
        await using var git = await PocGitRig.CreateAsync();
        if (git is null) return;
        Passed(1);

        var result = await Handler(git, git.Repo with { DefaultBranch = "develop" }).ExecuteAsync(Context(git, 1), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        (await git.OriginAsync("rev-parse", PocGitRig.Branch)).Should().Be(_scan.Store.Rows[1].CommitSha);
        (await git.OriginAsync("merge-base", PocGitRig.Branch, "main")).Should().Be(await git.OriginAsync("rev-parse", "main"));
    }

    [Fact]
    public async Task Commit_ARetriedOlderRevision_ChangesNothing_AndNamesTheLatest()
    {
        await using var git = await PocGitRig.CreateAsync();
        if (git is null) return;
        Passed(1);
        Passed(2);

        var result = await Handler(git).ExecuteAsync(Context(git, 1), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("older than r2");
        git.Sandboxes.Should().BeEmpty();
    }

    [Fact]
    public async Task Commit_ARevisionWithACommitSha_ReusesItWithoutAClone()
    {
        await using var git = await PocGitRig.CreateAsync();
        if (git is null) return;
        Passed(1);
        _scan.Store.Rows[1].CommitSha = "abc123";
        var context = Context(git, 1);

        (await Handler(git).ExecuteAsync(context, default)).IsSuccess.Should().BeTrue();

        git.Sandboxes.Should().BeEmpty();
        context.Pipeline.Get<string>(ContextKeys.PocSourceCommitSha).Should().Be("abc123");
    }

    private void Passed(int revision)
    {
        _scan.Revision(revision, PocZips.App(("app/static/.gitignore", PocZips.Text("*\n"))));
        _scan.Store.Rows[revision].VerdictJson = new PocScanVerdict([], []).ToJson();
    }

    // 2026-12-01-ebf3a: the target 'main' names the rig's origin as its source repo.
    private PocSourceCommitHandler Handler(PocGitRig git, RepoConnection? catalogued = null)
    {
        var config = new AgentSmithConfig
        {
            Pocs = new PocsConfig { Targets = [new PocTargetConfig { Name = "main", SourceRepo = "poc-src" }] },
            Repos = new Dictionary<string, RepoConnection> { ["poc-src"] = catalogued ?? git.Repo },
        };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        return new(_scan.Store, _scan.Files(), git.Writer(), source, new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()),
            NullLogger<PocSourceCommitHandler>.Instance);
    }

    private static PocSourceCommitContext Context(PocGitRig git, int revision) =>
        new(new PipelineContext(), new ResolvedProject { Name = "poc-ann", Repos = [git.Repo] }, new PocSeeds(7, revision, "ann-sub", false, null, []));

    public ValueTask DisposeAsync() => _scan.DisposeAsync();
}
