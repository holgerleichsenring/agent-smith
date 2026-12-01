using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Build;

/// <summary>2026-12-01-ebf3b: Install's Azure DevOps pipeline — created when absent, updated when it runs our file,
/// repointed only from another file codeably wrote, and refused otherwise, naming why.</summary>
public sealed class PocPipelineDefinitionTests
{
    private const string Path = "pocs/azure-pipelines.poc-build.yml";
    private static readonly RepoConnection Repo = new() { Name = "poc-src", Type = RepoType.AzureDevOps, Url = "https://dev.azure.com/example/pocs/_git/poc-src" };
    private static readonly Dictionary<string, string> Push = new() { ["POC_REGISTRY_USER"] = "u", ["POC_REGISTRY_PASSWORD"] = "p" };
    private readonly Mock<IPipelineDefinitions> _definitions = new();
    private readonly Mock<ISourceProvider> _provider = new();

    public PocPipelineDefinitionTests()
    {
        _definitions.Setup(d => d.RepositoryIdAsync(It.IsAny<CancellationToken>())).ReturnsAsync("repo-1");
        _provider.Setup(p => p.GetDefaultBranchAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new BranchName("main"));
        _provider.Setup(p => p.TryReadFileAsync("poc-template/azure-pipelines.poc-build.yml", It.IsAny<BranchName>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PocPipelineTemplate.Marker + "\n");
        _provider.Setup(p => p.TryReadFileAsync("other.yml", It.IsAny<BranchName>(), It.IsAny<CancellationToken>())).ReturnsAsync("trigger: none\n");
    }

    [Fact]
    public async Task Ensure_None_CreatesAndSetsTheVariables()
    {
        Found();
        _definitions.Setup(d => d.CreateAsync("poc-build-main", Path, "repo-1", It.IsAny<CancellationToken>())).ReturnsAsync(9);

        var (ok, said) = await Sut().EnsureAsync(Repo, Target(), Path, Push, default);

        (ok, said.Contains("is created")).Should().Be((true, true));
        _definitions.Verify(d => d.UpdateAsync(9, Path, Push, It.IsAny<CancellationToken>()));
    }

    [Theory]
    [InlineData(Path, true, "is updated")]
    [InlineData("poc-template/azure-pipelines.poc-build.yml", true, "is repointed from poc-template/azure-pipelines.poc-build.yml")]
    [InlineData("other.yml", false, "runs other.yml, which codeably did not write")]
    public async Task Ensure_OneOfThisRepository_UpdatesRepointsOrRefuses(string yaml, bool expected, string sentence)
    {
        Found(new HostPipelineDefinition(4, "poc-build-main", "\\", "repo-1", yaml));

        var (ok, said) = await Sut().EnsureAsync(Repo, Target(), Path, Push, default);

        ok.Should().Be(expected);
        said.Should().Contain(sentence);
    }

    [Fact]
    public async Task Ensure_AnotherRepositorysOrTwo_IsRefusedNamingIt()
    {
        Found(new HostPipelineDefinition(4, "poc-build-main", "\\", "repo-2", Path));
        (await Sut().EnsureAsync(Repo, Target(), Path, Push, default)).Sentence.Should().Contain("another repository");

        Found(new HostPipelineDefinition(4, "poc-build-main", "\\", "repo-1", Path), new HostPipelineDefinition(5, "poc-build-main", "\\ops", "repo-1", Path));
        (await Sut().EnsureAsync(Repo, Target(), Path, Push, default)).Sentence.Should().Contain("2 pipelines named 'poc-build-main'");
        _definitions.Verify(d => d.UpdateAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Ensure_AHostWithoutDefinitions_HasNothingToSetUp() =>
        (await new PocPipelineDefinition(Mock.Of<IPipelineDefinitionsFactory>(), Mock.Of<ISourceProviderFactory>(),
            NullLogger<PocPipelineDefinition>.Instance).EnsureAsync(Repo with { Type = RepoType.GitHub }, Target(), Path, Push, default))
            .Should().Be((true, string.Empty));

    private void Found(params HostPipelineDefinition[] found) =>
        _definitions.Setup(d => d.FindAsync("poc-build-main", It.IsAny<CancellationToken>())).ReturnsAsync(found);

    private static PocTargetConfig Target() => new() { Name = "main", SourceRepo = "poc-src" };

    private PocPipelineDefinition Sut() => new(Mock.Of<IPipelineDefinitionsFactory>(f => f.Create(It.IsAny<RepoConnection>()) == _definitions.Object),
        Mock.Of<ISourceProviderFactory>(f => f.Create(It.IsAny<RepoConnection>()) == _provider.Object), NullLogger<PocPipelineDefinition>.Instance);
}
