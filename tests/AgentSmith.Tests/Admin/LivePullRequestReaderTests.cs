using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Reviews;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Admin.Read;
using AgentSmith.Server.Services.Rework;
using AgentSmith.Server.Services.Tickets;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Admin;

/// <summary>
/// 2026-11-29-c7c2d: the live pull-request read — through the readers the repository's provider implements, written
/// nowhere, and a URL outside that repository refused before the host is called.
/// </summary>
public sealed class LivePullRequestReaderTests
{
    private const string RepoUrl = "https://dev.azure.com/org/Shop/_git/api";
    private const string PrUrl = RepoUrl + "/pullrequest/42";
    private static readonly DateTimeOffset At = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    private readonly Mock<ISourceProvider> _provider = new();

    [Fact]
    public async Task LivePullRequest_AnAzureRepo_AnswersStateDecisionsAndCi()
    {
        var decision = new PrReviewDecision("vote:1", null, false, "approved", At, "");
        _provider.As<IPrReviewStateReader>().Setup(s => s.ReadAsync(PrUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PrReviewState("42", PrReviewStates.Open, At, [decision], "abc")
                { IsDraft = true, HasConflicts = false, AutoCompleteArmed = true, ApprovalRequired = true });
        _provider.As<IPullRequestCiReader>().Setup(c => c.ReadCiAsync(PrUrl, It.Is<CiReadRequest>(r => r.HeadSha == "abc"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PullRequestCi(CiStates.Red, "abc", At, [new CiFailure("build", null, "failed")]));

        var answer = await Reader().ReadAsync("shop", "api", PrUrl, CancellationToken.None);

        answer.Status.Should().Be(200);
        answer.View!.Readable.Should().BeTrue();
        answer.View.State!.Decisions.Should().ContainSingle().Which.Decision.Should().Be("approved");
        answer.View.State.IsDraft.Should().BeTrue();
        answer.View.State.ApprovalRequired.Should().BeTrue();
        answer.View.Ci!.State.Should().Be(CiStates.Red);
        answer.View.Ci.Failures.Should().ContainSingle().Which.Name.Should().Be("build");
    }

    [Fact]
    public async Task LivePullRequest_AProviderWithoutTheReaders_SaysSo()
    {
        var answer = await Reader().ReadAsync("shop", "api", PrUrl, CancellationToken.None);

        answer.Status.Should().Be(200);
        answer.View!.Readable.Should().BeFalse();
        answer.View.Note.Should().Contain("reads no pull request state");
    }

    [Theory]
    [InlineData("https://dev.azure.com/org/Shop/_git/other/pullrequest/42")]
    [InlineData("https://evil.example/org/Shop/_git/api/pullrequest/42")]
    [InlineData("https://dev.azure.com/org/Shop/_git/api/pullrequest/42/../../../other/pullrequest/1")]
    [InlineData("https://dev.azure.com/org/Shop/_git/api/pullrequest/42?api=x")]
    [InlineData("not a url")]
    public async Task LivePullRequest_AUrlOfAnotherRepository_IsRefusedBeforeTheHostIsCalled(string url)
    {
        var states = _provider.As<IPrReviewStateReader>();

        var answer = await Reader().ReadAsync("shop", "api", url, CancellationToken.None);

        answer.Status.Should().Be(400);
        answer.Reason.Should().Contain("not a pull request of repository 'api'");
        states.Verify(s => s.ReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LivePullRequest_AnUnknownProjectOrRepo_Is404()
    {
        (await Reader().ReadAsync("nowhere", "api", PrUrl, CancellationToken.None)).Status.Should().Be(404);
        (await Reader().ReadAsync("shop", "web", PrUrl, CancellationToken.None)).Status.Should().Be(404);
    }

    [Theory]
    [InlineData(RepoType.GitHub, "https://github.com/o/api", "https://github.com/o/api/pull/7", true)]
    [InlineData(RepoType.GitHub, "https://github.com/o/api.git", "https://github.com/O/API/pull/7/", true)]
    [InlineData(RepoType.GitLab, "https://gitlab.com/g/api", "https://gitlab.com/g/api/-/merge_requests/3", true)]
    [InlineData(RepoType.AzureDevOps, "https://dev.azure.com/o/My Shop/_git/api", "https://dev.azure.com/o/My%20Shop/_git/api/pullrequest/3", true)]
    [InlineData(RepoType.AzureDevOps, "https://dev.azure.com/o/p/_git/api", "https://dev.azure.com/o/p/_git/api/pull/3", false)]
    [InlineData(RepoType.GitHub, "https://github.com/o/api", "https://github.com/o/api-other/pull/7", false)]
    [InlineData(RepoType.GitHub, "https://github.com/o/api", "https://github.com:8443/o/api/pull/7", false)]
    [InlineData(RepoType.GitHub, "https://github.com/o/api", "https://user@github.com/o/api/pull/7", false)]
    [InlineData(RepoType.GitHub, "https://github.com/o/api", "https://github.com/o/api/issues/7", false)]
    [InlineData(RepoType.GitHub, "https://github.com/o/api", "https://github.com/o/api/pull/1/../7", false)]
    [InlineData(RepoType.GitHub, "https://github.com/o/api", "https://github.com/o/api%2Fpull/7", false)]
    [InlineData(RepoType.GitHub, "https://github.com/o/api", "https://github.com/o/api/pull/1\\..\\7", false)]
    public void PullRequestOfRepository_MatchesOnlyThatRepositorysPullRequests(RepoType type, string repo, string url, bool matches) =>
        new PullRequestOfRepository().Matches(new RepoConnection { Name = "api", Type = type, Url = repo }, url).Should().Be(matches);

    private LivePullRequestReader Reader()
    {
        var project = new ResolvedProject
        {
            Name = "shop", Repos = [new RepoConnection { Name = "api", Type = RepoType.AzureDevOps, Url = RepoUrl }],
        };
        var loader = new Mock<IConfigurationLoader>();
        loader.Setup(l => l.LoadConfig(It.IsAny<string>())).Returns(new AgentSmithConfig
        {
            Projects = new Dictionary<string, ResolvedProject> { ["shop"] = project },
        });
        var sources = new Mock<ISourceProviderFactory>();
        sources.Setup(s => s.Create(It.IsAny<RepoConnection>())).Returns(() => _provider.Object);
        return new LivePullRequestReader(new TicketProjects(loader.Object, new ServerContext("x")), new PrHostReaders(sources.Object),
            new PullRequestOfRepository());
    }
}
