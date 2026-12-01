using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Build;

/// <summary>2026-12-01-86a1: a target's build jobs run on its named agent pool, or on the host's ubuntu-latest when none
/// is named; a value that would break out of its YAML scalar is refused at load and at render.</summary>
public sealed class PocAgentPoolTests
{
    private static PocPipelineValues Values(string? pool) =>
        PocPipelineValues.Of(new PocTargetConfig { Name = "main", Root = "pocs", Registry = PocsConfigTests.SoundRegistry(), AgentPool = pool },
            new PocScanConfig { TrivyImage = PocsConfigTests.PinnedTrivyImage });

    private static string Render(RepoType host, string? pool) =>
        PocPipelineTemplateTests.Template().Render(host, Values(pool)).File!.Content;

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Render_Azure_NoPool_RunsEveryJobOnTheHostedImage(string? pool)
    {
        var yaml = Render(RepoType.AzureDevOps, pool);

        yaml.Split("vmImage: ubuntu-latest").Length.Should().Be(4);
        yaml.Should().NotContain("name: '");
    }

    [Fact]
    public void Render_Azure_APool_RunsAllThreeJobsOnIt()
    {
        var yaml = Render(RepoType.AzureDevOps, " k8s-build-pool ");

        yaml.Split("    pool:\n      name: 'k8s-build-pool'\n").Length.Should().Be(4);
        yaml.Should().NotContain("vmImage");
        var read = () => new YamlDotNet.Serialization.DeserializerBuilder().Build().Deserialize<object>(yaml);
        read.Should().NotThrow();
    }

    [Fact]
    public void Render_GitHub_APool_IsEveryJobsRunsOnLabel()
    {
        Render(RepoType.GitHub, "build pool.1").Split("runs-on: 'build pool.1'").Length.Should().Be(4);
        Render(RepoType.GitHub, null).Split("runs-on: ubuntu-latest").Length.Should().Be(4);
    }

    [Theory]
    [InlineData("pool'\n    steps: []")]
    [InlineData("pool: x")]
    [InlineData("$(System.AccessToken)")]
    public void Render_AnInjectedPool_IsRefused(string pool)
    {
        var (file, problem) = PocPipelineTemplateTests.Template().Render(RepoType.AzureDevOps, Values(pool));

        file.Should().BeNull();
        problem.Should().Contain("agent_pool");
    }

    [Fact]
    public void Problems_AnInvalidPool_NamesTheKey()
    {
        var target = new PocTargetConfig { Name = "main", SourceRepo = "r", Registry = PocsConfigTests.SoundRegistry(), AgentPool = "a\"b" };

        target.Problems().Should().ContainSingle().Which.Should().Contain("pocs.targets[].agent_pool of target 'main'").And.Contain("pool name");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("k8s-build-pool")]
    [InlineData("Default Pool_2.x")]
    public void Problems_AValidOrEmptyPool_Passes(string? pool) =>
        new PocTargetConfig { Name = "main", SourceRepo = "r", Registry = PocsConfigTests.SoundRegistry(), AgentPool = pool }
            .Problems().Should().BeEmpty();
}
