using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace AgentSmith.Tests.Sandbox;

public sealed class AgentImageResolverTests
{
    [Fact]
    public void Resolve_GlobalVersionSet_ReturnsRegistryNameVersion()
    {
        Sut("ghcr.io/codeably-ai", "0.48.0").Resolve(new ResolvedProject())
            .Should().Be("ghcr.io/codeably-ai/codeably-sandbox-agent:0.48.0");
    }

    [Fact]
    public void Resolve_PerProjectRegistryOverride_WinsOverGlobal()
    {
        var project = new ResolvedProject
        {
            Sandbox = new SandboxConfig { AgentRegistry = "corp-mirror" }
        };

        Sut("ghcr.io/codeably-ai", "0.48.0").Resolve(project)
            .Should().Be("corp-mirror/codeably-sandbox-agent:0.48.0");
    }

    [Fact]
    public void Resolve_PerProjectVersionOverride_WinsOverGlobal()
    {
        var project = new ResolvedProject
        {
            Sandbox = new SandboxConfig { AgentVersion = "0.49.0-beta" }
        };

        Sut("ghcr.io/codeably-ai", "0.48.0").Resolve(project)
            .Should().Be("ghcr.io/codeably-ai/codeably-sandbox-agent:0.49.0-beta");
    }

    [Fact]
    public void Resolve_VersionMissingEverywhere_ThrowsClearMessage()
    {
        var act = () => Sut("ghcr.io/codeably-ai", "", serverVersion: null).Resolve(new ResolvedProject());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*sandbox.agent_version*");
    }

    // 2026-12-02-cd21: a cleared Settings field stores "" — that is "not set", never a bare
    // name Docker reads as docker.io/library/codeably-sandbox-agent.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_BlankGlobalRegistry_UsesTheDefaultRegistry(string registry)
    {
        Sut(registry, version: "1.0.0").Resolve(new ResolvedProject())
            .Should().Be("ghcr.io/codeably-ai/codeably-sandbox-agent:1.0.0");
    }

    [Fact]
    public void Resolve_BlankProjectAndGlobalRegistry_UsesTheDefaultRegistry()
    {
        var project = new ResolvedProject { Sandbox = new SandboxConfig { AgentRegistry = " " } };

        Sut("  ", "1.0.0").Resolve(project)
            .Should().Be("ghcr.io/codeably-ai/codeably-sandbox-agent:1.0.0");
    }

    [Fact]
    public void Resolve_BlankProjectRegistry_FallsThroughToTheGlobalOne()
    {
        var project = new ResolvedProject { Sandbox = new SandboxConfig { AgentRegistry = " " } };

        Sut("corp-mirror", "1.0.0").Resolve(project)
            .Should().Be("corp-mirror/codeably-sandbox-agent:1.0.0");
    }

    // 2026-08-25-0d01: nothing declares a version, so the tag follows the server. The
    // reference an operator would previously have had to keep aligned by hand.
    [Fact]
    public void Resolve_NoVersionDeclared_NamesTheServersOwnRelease()
    {
        Sut("ghcr.io/codeably-ai", version: "", serverVersion: "0.135.0").Resolve(new ResolvedProject())
            .Should().Be("ghcr.io/codeably-ai/codeably-sandbox-agent:0.135.0");
    }

    /// <summary>2026-12-02-01f0a: with no registry configured the carrier comes from ghcr.io/codeably-ai.</summary>
    [Fact]
    public void Default_IsGhcrCodeably()
    {
        var global = Options.Create(new SandboxGlobalConfig());
        new AgentImageResolver(global, new AgentVersionResolver(global, new BuildIdentity("abc123", "0.251.0")))
            .Resolve(new ResolvedProject())
            .Should().Be("ghcr.io/codeably-ai/codeably-sandbox-agent:0.251.0");
    }

    private static AgentImageResolver Sut(string registry, string version, string? serverVersion = "0.135.0")
    {
        var global = Options.Create(new SandboxGlobalConfig
        {
            AgentRegistry = registry,
            AgentVersion = version
        });
        return new AgentImageResolver(
            global, new AgentVersionResolver(global, new BuildIdentity("abc123", serverVersion)));
    }
}
