using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Commit;

/// <summary>2026-12-01-ebf3a: a deleted PoC's source branch is deleted with the tip codeably last committed; an absent
/// branch, a refusal, an error or a host without branch deletes is said and never fails.</summary>
public sealed class PocSourceBranchDeleteTests
{
    private const string Branch = "poc/main/poc-ann/todo";
    private static readonly RepoConnection Repo = new() { Name = "poc-src", Type = RepoType.GitHub, Url = "https://github.com/example/poc-src" };
    private readonly Mock<ISourceProvider> _provider = new();
    private readonly Mock<IWorkBranchCleanup> _host;

    public PocSourceBranchDeleteTests() => _host = _provider.As<IWorkBranchCleanup>();

    [Fact]
    public async Task Delete_AnExistingBranch_DeletesItWithTheTip()
    {
        Exists(true);
        _host.Setup(h => h.DeleteBranchAsync(It.IsAny<WorkBranchTip>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var said = await Sut().DeleteAsync(Repo, Branch, "abc", default);

        said.Should().Be($"Its source branch {Branch} is deleted in poc-src.");
        _host.Verify(h => h.DeleteBranchAsync(new WorkBranchTip(Branch, "abc"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Delete_AnAbsentBranch_SaysSo_AndDeletesNothing()
    {
        Exists(false);

        (await Sut().DeleteAsync(Repo, Branch, "abc", default)).Should().Contain("already gone");

        _host.Verify(h => h.DeleteBranchAsync(It.IsAny<WorkBranchTip>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_ARefusalOrAnError_LeavesTheBranch_AndSaysWhy()
    {
        Exists(true);
        _host.SetupSequence(h => h.DeleteBranchAsync(It.IsAny<WorkBranchTip>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false).ThrowsAsync(new HttpRequestException("403 protected"));

        (await Sut().DeleteAsync(Repo, Branch, null, default)).Should().Contain("stays").And.Contain("refused");
        (await Sut().DeleteAsync(Repo, Branch, null, default)).Should().Contain("stays").And.Contain("403 protected");
    }

    [Fact]
    public async Task Delete_OnAHostWithoutBranchDeletes_SaysTheBranchStays()
    {
        var plain = new Mock<ISourceProvider>();
        var sut = new PocSourceBranchDelete(Mock.Of<ISourceProviderFactory>(f => f.Create(It.IsAny<RepoConnection>()) == plain.Object),
            NullLogger<PocSourceBranchDelete>.Instance);

        (await sut.DeleteAsync(Repo with { Type = RepoType.Local }, Branch, "abc", default)).Should().Contain("stays");
    }

    private void Exists(bool exists) =>
        _provider.Setup(p => p.BranchExistsAsync(new BranchName(Branch), It.IsAny<CancellationToken>())).ReturnsAsync(exists);

    private PocSourceBranchDelete Sut() =>
        new(Mock.Of<ISourceProviderFactory>(f => f.Create(It.IsAny<RepoConnection>()) == _provider.Object), NullLogger<PocSourceBranchDelete>.Instance);
}
