using AgentSmith.Tests.TestHelpers;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Sandbox;

/// <summary>
/// p0161a: SandboxLanguageResolver.ResolveAllAsync discovers contexts on a
/// remote repo via ISourceProvider (pre-sandbox). Each
/// .codeably/contexts/&lt;name&gt;/context.yaml produces one
/// RemoteContextDiscovery; empty discovery → one synthetic
/// ("default", ".", null).
/// </summary>
public sealed class SandboxLanguageResolverTests
{
    private readonly Mock<ISourceProviderFactory> _sourceFactoryMock = new();
    private readonly Mock<ISourceProvider> _sourceProviderMock = new();
    private readonly Mock<IContextYamlParser> _parserMock = new();
    private readonly RepoConnection _source = new() { Url = "https://example.com/repo.git" };
    private readonly SandboxLanguageResolver _sut;

    public SandboxLanguageResolverTests()
    {
        _sourceFactoryMock.Setup(f => f.Create(It.IsAny<RepoConnection>())).Returns(_sourceProviderMock.Object);
        _sut = TestSandboxLanguageResolver.Create(_sourceFactoryMock.Object, _parserMock.Object);
    }

    [Fact]
    public async Task ResolveAllAsync_RemoteFanout_ReturnsPerContext()
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "server", "client", "docs" });
        SetupContextYaml("server", "src/Server", "csharp");
        SetupContextYaml("client", "src/Client", "typescript");
        SetupContextYaml("docs", "docs", "markdown");

        var result = await _sut.ResolveAllAsync(_source, ContextReadBranches.None, CancellationToken.None);

        result.Should().BeEquivalentTo(new[]
        {
            new RemoteContextDiscovery("server", "src/Server", "csharp"),
            new RemoteContextDiscovery("client", "src/Client", "typescript"),
            new RemoteContextDiscovery("docs", "docs", "markdown"),
        }, o => o.Excluding(d => d.Provenance));
        result[0].Provenance.Should().Be(".codeably/contexts/server/context.yaml read on the default branch");
    }

    [Fact]
    public async Task ResolveAllAsync_CarriesPrerequisitesFromContextYaml()
    {
        // p0202a: prerequisites is read here (with language) and carried
        // on the discovery so it reaches the early EnsurePrerequisites step.
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "node" });
        var yaml = "yaml-content-node";
        _sourceProviderMock.Setup(p => p.TryReadFileAsync(
                ".codeably/contexts/node/context.yaml", It.IsAny<CancellationToken>()))
            .ReturnsAsync(yaml);
        _parserMock.Setup(p => p.Parse(yaml))
            .Returns(ContextYamlParseResult.Ok(new ContextYamlSummary("frontend", "node", "npm ci")));

        var result = await _sut.ResolveAllAsync(_source, ContextReadBranches.None, CancellationToken.None);

        result.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new RemoteContextDiscovery("node", "frontend", "node", "npm ci"), o => o.Excluding(d => d.Provenance));
    }

    [Fact]
    public async Task ResolveAllAsync_NoContextsDir_FallbackDefault()
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<string>());

        var result = await _sut.ResolveAllAsync(_source, ContextReadBranches.None, CancellationToken.None);

        result.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new RemoteContextDiscovery("default", ".", null), o => o.Excluding(d => d.Provenance));
    }

    [Fact]
    public async Task ResolveAllAsync_RemoteThrows_FallbackDefault()
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("connection refused"));

        var result = await _sut.ResolveAllAsync(_source, ContextReadBranches.None, CancellationToken.None);

        result.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new RemoteContextDiscovery("default", ".", null), o => o.Excluding(d => d.Provenance));
    }

    [Fact]
    public async Task ResolveAllAsync_AllSubDirsFailToParse_FallbackDefault()
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "garbage" });
        _sourceProviderMock.Setup(p => p.TryReadFileAsync(".codeably/contexts/garbage/context.yaml", It.IsAny<CancellationToken>()))
            .ReturnsAsync("not-yaml");
        _parserMock.Setup(p => p.Parse("not-yaml"))
            .Returns(ContextYamlParseResult.Error("(Line: 1, Col: 1): mock parse failure"));

        var result = await _sut.ResolveAllAsync(_source, ContextReadBranches.None, CancellationToken.None);

        result.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new RemoteContextDiscovery("default", ".", null), o => o.Excluding(d => d.Provenance));
    }

    [Fact]
    public async Task ResolveAllAsync_EmptyUrl_FallbackDefault()
    {
        var emptyRepo = new RepoConnection { Url = null };

        var result = await _sut.ResolveAllAsync(emptyRepo, ContextReadBranches.None, CancellationToken.None);

        result.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new RemoteContextDiscovery("default", ".", null), o => o.Excluding(d => d.Provenance));
    }

    [Fact]
    public async Task ListContextsAsync_RemoteThrows_ReportsUnreadableInsteadOfEmpty()
    {
        // 2026-08-31-f634: ResolveAllAsync answers this case and the empty-directory case
        // with the same synthetic default, on purpose — a run needs a sandbox either way.
        // The listing must keep them apart, or a report built on it tells an operator whose
        // credential failed to go and declare verification stages.
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("401 Unauthorized"));

        var listing = await _sut.ListContextsAsync(_source, ContextReadBranches.None, CancellationToken.None);

        listing.IsUnreadable.Should().BeTrue();
        listing.UnreadableReason.Should().Contain("401 Unauthorized");
        listing.Contexts.Should().BeEmpty();
    }

    [Fact]
    public async Task ListContextsAsync_NoContextsDir_ReportsAnEmptyReadableListing()
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<string>());

        var listing = await _sut.ListContextsAsync(_source, ContextReadBranches.None, CancellationToken.None);

        listing.IsUnreadable.Should().BeFalse();
        listing.Contexts.Should().BeEmpty();
    }

    [Fact]
    public async Task ListContextsAsync_DeclaredVerifyStages_ReachTheListing()
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "api" });
        _sourceProviderMock.Setup(p => p.TryReadFileAsync(
                ".codeably/contexts/api/context.yaml", It.IsAny<CancellationToken>()))
            .ReturnsAsync("yaml-content-api");
        _parserMock.Setup(p => p.Parse("yaml-content-api"))
            .Returns(ContextYamlParseResult.Ok(new ContextYamlSummary(
                "src/Api", "csharp", Verify: [new ContextYamlVerifyStage("build", "dotnet build")])));

        var listing = await _sut.ListContextsAsync(_source, ContextReadBranches.None, CancellationToken.None);

        listing.Contexts.Should().ContainSingle()
            .Which.Verify.Should().ContainSingle().Which.Label.Should().Be("build");
    }

    [Fact]
    public async Task ResolveContextAsync_NamedContext_ReadsThatContextYaml()
    {
        // p0261: `--context api` pins to exactly that context, reading its toolchain.
        SetupContextYaml("api", "src/Api", "csharp");

        var result = await _sut.ResolveContextAsync(_source, "api", ContextReadBranches.None, CancellationToken.None);

        result.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new RemoteContextDiscovery("api", "src/Api", "csharp"), o => o.Excluding(d => d.Provenance));
    }

    [Fact]
    public async Task ResolveContextAsync_Unreadable_NamedSyntheticNotDefault()
    {
        // Falls back to a NAMED synthetic so the probe hits contexts/api/, never
        // the misleading "default".
        _sourceProviderMock.Setup(p => p.TryReadFileAsync(
                ".codeably/contexts/api/context.yaml", It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);

        var result = await _sut.ResolveContextAsync(_source, "api", ContextReadBranches.None, CancellationToken.None);

        result.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new RemoteContextDiscovery("api", ".", null), o => o.Excluding(d => d.Provenance));
    }

    [Fact]
    public async Task ResolveContextAsync_LocalSourceEmptyUrl_StillResolvesNamedContext()
    {
        // The exact bug the flag fixes: ResolveAllAsync short-circuits to "default"
        // when Url is empty (a local --source-path checkout), never discovering the
        // real contexts. The override path must NOT short-circuit — it reads the
        // named context directly so a local monorepo can target one of its contexts.
        var localSource = new RepoConnection { Url = null };
        SetupContextYaml("api", "src/Api", "csharp");

        var result = await _sut.ResolveContextAsync(localSource, "api", ContextReadBranches.None, CancellationToken.None);

        result.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new RemoteContextDiscovery("api", "src/Api", "csharp"), o => o.Excluding(d => d.Provenance));
    }

    /// <summary>2026-11-30-de1eb: re-running init is the migration, so an unmoved repository's contexts are the
    /// operator's own — the run's prior art and sandbox grouping come from the retired directory.</summary>
    [Fact]
    public async Task InitRun_UnmovedRepo_ListsRetiredContexts()
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<string>());
        SetupRetiredContexts(("api", "src/Api", "csharp"), ("web", "web", "typescript"));

        var listing = await _sut.ListContextsAsync(
            _source, ContextReadBranches.None with { ReadsRetiredRoot = true }, CancellationToken.None);

        listing.Presence.Should().Be(MetaRootPresence.RetiredOnly);
        listing.Contexts.Select(c => (c.ContextName, c.Workdir, c.Language)).Should().Equal(
            ("api", "src/Api", "csharp"), ("web", "web", "typescript"));
        listing.Contexts[0].Provenance.Should().StartWith(".agentsmith/contexts/api/context.yaml");
    }

    /// <summary>2026-11-30-de1eb: no compatibility read — any other run lists nothing from the retired directory and
    /// reports it, so the preflight refuses with re-init as the remedy.</summary>
    [Fact]
    public async Task CodeRun_UnmovedRepo_ListsNone_FlagsRetired()
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<string>());
        SetupRetiredContexts(("api", "src/Api", "csharp"));

        var listing = await _sut.ListContextsAsync(_source, ContextReadBranches.None, CancellationToken.None);

        listing.Contexts.Should().BeEmpty();
        listing.Presence.Should().Be(MetaRootPresence.RetiredOnly);
    }

    [Fact]
    public async Task ListContexts_BothDirectories_FlagsBoth_ListsTheCurrentOnly()
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".codeably/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "server" });
        SetupContextYaml("server", "src/Server", "csharp");
        SetupRetiredContexts(("api", "src/Api", "csharp"));

        var listing = await _sut.ListContextsAsync(
            _source, ContextReadBranches.None with { ReadsRetiredRoot = true }, CancellationToken.None);

        listing.Presence.Should().Be(MetaRootPresence.Both);
        listing.Contexts.Should().ContainSingle().Which.ContextName.Should().Be("server");
    }

    private void SetupRetiredContexts(params (string Name, string Workdir, string Language)[] contexts)
    {
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".agentsmith/contexts", It.IsAny<CancellationToken>()))
            .ReturnsAsync(contexts.Select(c => c.Name).ToArray());
        _sourceProviderMock.Setup(p => p.ListDirectoryAsync(".agentsmith", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "contexts" });
        foreach (var (name, workdir, language) in contexts)
        {
            var yaml = $"retired-yaml-{name}";
            _sourceProviderMock.Setup(p => p.TryReadFileAsync(
                    $".agentsmith/contexts/{name}/context.yaml", It.IsAny<CancellationToken>()))
                .ReturnsAsync(yaml);
            _parserMock.Setup(p => p.Parse(yaml))
                .Returns(ContextYamlParseResult.Ok(new ContextYamlSummary(workdir, language)));
        }
    }

    private void SetupContextYaml(string contextName, string workdir, string language)
    {
        var yaml = $"yaml-content-{contextName}";
        _sourceProviderMock.Setup(p => p.TryReadFileAsync(
                $".codeably/contexts/{contextName}/context.yaml", It.IsAny<CancellationToken>()))
            .ReturnsAsync(yaml);
        _parserMock.Setup(p => p.Parse(yaml))
            .Returns(ContextYamlParseResult.Ok(new ContextYamlSummary(workdir, language)));
    }
}
