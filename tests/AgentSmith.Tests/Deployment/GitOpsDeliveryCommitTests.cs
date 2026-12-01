using AgentSmith.Application.Services.Deployment;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Reviews;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Deployment;

/// <summary>
/// 2026-11-23-c81ea: GitOps delivery's pull-request mode writes one file onto the order's branch and opens a pull request.
/// 2026-12-01-d644a: the commit mode is gone — a PoC's GitOps commit goes through git (PocGitOpsSession).
/// </summary>
public sealed class GitOpsDeliveryCommitTests
{
    private static readonly RepoConnection Repo = new() { Name = "gitops", Url = "https://stub.test/gitops" };

    private readonly Mock<ISourceProvider> _provider = new();
    private readonly Queue<BranchWriteResult> _answers = new();
    private readonly List<(BranchName Branch, IReadOnlyList<RepoFile> Files, string Message)> _writes = [];

    public GitOpsDeliveryCommitTests()
    {
        _provider.Setup(p => p.WriteFilesToBranchAsync(It.IsAny<BranchName>(), It.IsAny<IReadOnlyList<RepoFile>>(),
                It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<BranchName?>()))
            .Callback<BranchName, IReadOnlyList<RepoFile>, string, CancellationToken, BranchName?>((b, f, m, _, _) => _writes.Add((b, f, m)))
            .ReturnsAsync(() => _answers.Dequeue());
    }

    [Fact]
    public async Task DeliverAsync_Unchanged_OneReplaceOnTheOrderBranchAndAPullRequest()
    {
        _answers.Enqueue(BranchWriteResult.Ok("c1"));
        _provider.Setup(p => p.CreatePullRequestAsync(It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>(), It.IsAny<bool>(), It.IsAny<BranchName?>()))
            .ReturnsAsync("https://stub.test/gitops/pull/1");
        var order = new GitOpsOrder(Repo, "deploy/k.yaml", "tag: v2", new BranchName("deploy/v2"), "Deploy v2", "body",
            Approval: true, BranchProtection.Respect, new CiReadRequest(null, 0, 0), "v2");

        var (opened, _, url) = await Sut().DeliverAsync(order, CancellationToken.None);

        opened.Should().BeTrue();
        url.Should().Be("https://stub.test/gitops/pull/1");
        _writes.Should().ContainSingle();
        _writes[0].Branch.Value.Should().Be("deploy/v2");
        _writes[0].Files.Should().Equal(new RepoFile("deploy/k.yaml", "tag: v2"));
        _writes[0].Files[0].Delete.Should().BeFalse();
        _provider.Verify(p => p.GetDefaultBranchAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private GitOpsDelivery Sut()
    {
        var sources = new Mock<ISourceProviderFactory>();
        sources.Setup(f => f.Create(It.IsAny<RepoConnection>())).Returns(_provider.Object);
        return new GitOpsDelivery(sources.Object, new DeployCiStatus(NullLogger<DeployCiStatus>.Instance));
    }
}
