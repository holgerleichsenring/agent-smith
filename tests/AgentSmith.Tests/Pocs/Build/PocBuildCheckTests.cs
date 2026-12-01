using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Build;

/// <summary>2026-12-01-ebf3b: the build section's status of a saved target — the pipeline file, then on Azure DevOps the
/// pipeline and its push variables; read-only, stopping at the first failure.</summary>
public sealed class PocBuildCheckTests
{
    private readonly Mock<ISourceProvider> _provider = new();
    private readonly Mock<IPipelineDefinitions> _definitions = new();
    private readonly Dictionary<string, string> _held = new(StringComparer.Ordinal);

    public PocBuildCheckTests()
    {
        _provider.Setup(p => p.GetDefaultBranchAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new BranchName("main"));
        _provider.Setup(p => p.TryReadFileAsync(It.IsAny<string>(), It.IsAny<BranchName>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string path, BranchName _, CancellationToken _) => _held.GetValueOrDefault(path));
        _definitions.Setup(d => d.RepositoryIdAsync(It.IsAny<CancellationToken>())).ReturnsAsync("repo-1");
    }

    [Fact]
    public async Task Run_GitHub_StopsAfterTheFile()
    {
        _held[".github/workflows/poc-build.yml"] = Rendered(RepoType.GitHub);

        var report = await Sut(RepoType.GitHub).RunAsync(new PocBuildCheckRequest("main"), default);

        report.Steps.Should().ContainSingle().Which.Should().Match<DraftCheckStep>(s => s.Ok && s.Key == DraftCheckStep.PipelineFile);
    }

    [Fact]
    public async Task Run_AnUnmarkedFile_FailsTheFileStep()
    {
        _held[".github/workflows/poc-build.yml"] = "on: push\n";

        var report = await Sut(RepoType.GitHub).RunAsync(new PocBuildCheckRequest("main"), default);

        report.Ok.Should().BeFalse();
        report.Steps.Single().Detail.Should().Contain("was not written by codeably");
    }

    [Fact]
    public async Task Run_AzureDevOpsWithoutThePushVariables_FailsNamingThem()
    {
        _held["pocs/azure-pipelines.poc-build.yml"] = Rendered(RepoType.AzureDevOps);
        _definitions.Setup(d => d.FindAsync("poc-build-main", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new HostPipelineDefinition(4, "poc-build-main", "\\", "repo-1", "pocs/azure-pipelines.poc-build.yml")]);
        _definitions.Setup(d => d.VariablesAsync(4, It.IsAny<CancellationToken>())).ReturnsAsync(["POC_REGISTRY_USER"]);

        var report = await Sut(RepoType.AzureDevOps).RunAsync(new PocBuildCheckRequest("main"), default);

        report.Steps.Select(s => (s.Key, s.Ok)).Should().Equal((DraftCheckStep.PipelineFile, true), (DraftCheckStep.Pipeline, true),
            (DraftCheckStep.PushVariables, false));
        report.Steps[^1].Detail.Should().Contain("lacks POC_REGISTRY_PASSWORD");
    }

    [Fact]
    public async Task Run_AMarkedFileThatDiffersFromTheRender_FailsNamingInstall()
    {
        _held["pocs/azure-pipelines.poc-build.yml"] = Rendered(RepoType.AzureDevOps);
        _pool = "k8s-build-pool"; // 2026-12-01-86a1: the setting changed after the last Install

        var report = await Sut(RepoType.AzureDevOps).RunAsync(new PocBuildCheckRequest("main"), default);

        report.Steps.Should().ContainSingle().Which.Should().Match<DraftCheckStep>(s => !s.Ok && s.Key == DraftCheckStep.PipelineFile);
        report.Steps.Single().Detail.Should().Contain("differs from what Install writes now").And.Contain("run Install");
    }

    [Fact]
    public async Task Run_AnUnsavedTarget_IsNamed() =>
        (await Sut(RepoType.GitHub).RunAsync(new PocBuildCheckRequest("other"), default)).Steps.Single().Detail.Should().Contain("no saved PoC target");

    private string? _pool;

    private string Rendered(RepoType host) =>
        PocPipelineTemplateTests.Template().Render(host, PocPipelineValues.Of(Target(), new PocScanConfig())).File!.Content;

    private PocTargetConfig Target() => new() { Name = "main", SourceRepo = "poc-src", AgentPool = _pool };

    private PocBuildCheck Sut(RepoType host)
    {
        var config = new AgentSmithConfig
        {
            Pocs = new PocsConfig { Targets = [Target()] },
            Repos = new() { ["poc-src"] = new RepoConnection { Name = "poc-src", Type = host, Url = "https://dev.azure.com/example/pocs/_git/poc-src" } },
        };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        var definitions = new Mock<IPipelineDefinitionsFactory>();
        definitions.Setup(f => f.Create(It.Is<RepoConnection>(r => r.Type == RepoType.AzureDevOps))).Returns(_definitions.Object);
        return new PocBuildCheck(source, new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()),
            Mock.Of<ISourceProviderFactory>(f => f.Create(It.IsAny<RepoConnection>()) == _provider.Object), definitions.Object,
            PocPipelineTemplateTests.Template(), NullLogger<PocBuildCheck>.Instance);
    }
}
