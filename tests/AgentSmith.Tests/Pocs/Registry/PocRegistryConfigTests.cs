using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Registry;

/// <summary>
/// 2026-11-23-933de: a target's registry block states its own rule and every target needs one. 2026-12-01-3515a: it only
/// names where the images live — a registry host and a path — and holds no credential.
/// </summary>
public sealed class PocRegistryConfigTests
{
    [Theory]
    [InlineData("")]
    [InlineData("localhost")]
    [InlineData("Poc.azurecr.io")]
    [InlineData("https://registry.example.internal")]
    [InlineData("registry.example.internal/pocs")]
    public void PocRegistryConfig_BadLoginServer_Refused(string loginServer)
    {
        var registry = PocsConfigTests.SoundRegistry();
        registry.LoginServer = loginServer;

        registry.Problems().Should().ContainSingle().Which.Should()
            .StartWith($"pocs.targets[].registry.login_server is '{loginServer}'");
    }

    [Theory]
    [InlineData("pocregistry.azurecr.io")]
    [InlineData("pocregistry-e4cqa8ewdcfyabhc.azurecr.io")]
    [InlineData("registry.example.internal")]
    [InlineData("registry.example.internal:5000")]
    public void PocRegistryConfig_AnyRegistryHost_Accepted(string loginServer)
    {
        var registry = PocsConfigTests.SoundRegistry();
        registry.LoginServer = loginServer;

        registry.Problems().Should().BeEmpty();
    }

    [Fact]
    public void PocRegistryConfig_BadRepository_RefusedNamingKey()
    {
        var registry = PocsConfigTests.SoundRegistry();
        registry.Repository = "Pocs/../x";

        registry.Problems().Should().ContainSingle().Which.Should().StartWith("pocs.targets[].registry.repository is 'Pocs/../x'");
    }

    // 2026-12-01-ebf3b: a push user with whitespace is refused; none passes (only an Azure DevOps target needs one).
    [Fact]
    public void PocRegistryConfig_APushUserWithASpace_IsRefused()
    {
        new PocRegistryConfig { LoginServer = "registry.example.internal" }.Problems().Should().BeEmpty();
        new PocRegistryConfig { LoginServer = "registry.example.internal", PushUser = "push er" }.Problems()
            .Should().ContainSingle().Which.Should().Contain("push_user is 'push er'");
    }

    [Fact]
    public void Reference_FormsLoginServerRepositoryPocAndTag()
    {
        var registry = PocsConfigTests.SoundRegistry();

        registry.Reference("todo", "abc123").ToString().Should().Be("pocregistry.azurecr.io/pocs/todo:abc123");
    }

    [Fact]
    public void PocsConfig_TargetWithoutRegistry_RefusedNamingKey()
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Targets[0].Registry = null;

        pocs.Problems().Should().ContainSingle().Which.Should().StartWith("pocs.targets[].registry of target 'main' is missing");
    }

    [Fact]
    public void PocsConfig_ABadRegistryBlock_IsRefusedNamingTheTarget()
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Targets[0].Registry!.Repository = "";

        pocs.Problems().Should().ContainSingle().Which.Should().EndWith("(target 'main')");
    }

    [Fact]
    public void SettingsBlockRule_ImportOfABadRegistryBlock_IsRefused()
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Targets[0].Registry!.LoginServer = "localhost";

        var import = () => SettingsBlockRule.Validate(new RawAgentSmithConfig { Pocs = pocs });

        import.Should().Throw<ConfigurationException>().WithMessage("*pocs.targets[].registry.login_server*");
    }

    [Fact]
    public void Load_ARegistryBlockWithRetiredPullKeys_BindsTheTwoFieldsAndIgnoresTheRest()
    {
        var file = Path.Combine(Path.GetTempPath(), $"agentsmith-registry-{Guid.NewGuid():N}.yml");
        try
        {
            File.WriteAllText(file, "projects: {}\npocs:\n  targets:\n    - name: main\n      source_repo: gh/poc-src\n"
                + "      registry:\n        type: acr\n        login_server: pocregistry.azurecr.io\n        pull_user: poc-pull\n"
                + "        pull_auth: poc_pull_token\n        pull_mode: cluster_pulls\n");
            var registry = PocsConfigTests.LoadFile(file).Pocs.Targets.Single().Registry!;

            (registry.LoginServer, registry.Repository).Should().Be(("pocregistry.azurecr.io", "pocs"));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
