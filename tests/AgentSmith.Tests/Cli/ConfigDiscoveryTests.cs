using AgentSmith.Cli;
using AgentSmith.Contracts.Services;
using FluentAssertions;

namespace AgentSmith.Tests.Cli;

/// <summary>
/// 2026-11-30-de1ed (fix of a de1eb regression): the home-directory config is a host path; only the working-directory
/// lookup follows the methodology directory. 2026-12-02-01f0b: each slot is codeably.yml only, the home slot ~/.codeably/;
/// agentsmith.yml and ~/.agentsmith/ are no longer read.
/// </summary>
public sealed class ConfigDiscoveryTests
{
    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    [Fact]
    public void Paths_NewNames_HomeUnderCodeably()
    {
        ConfigDiscovery.Paths[^1].Should().Be(Path.Combine(Home, ".codeably", "codeably.yml"));
        ConfigDiscovery.Paths[0].Should().EndWith(ProjectMetaPaths.ConfigYaml, "the working-directory lookup follows the methodology directory");
    }

    [Fact]
    public void RetiredOnly_NotFound()
    {
        var old = Path.Combine(Home, ".agentsmith", "agentsmith.yml");

        ConfigDiscovery.Find(path => path == old || path.EndsWith("agentsmith.yml", StringComparison.Ordinal))
            .Should().Be("config/codeably.yml");
    }

    [Fact]
    public void HomeFile_Found()
    {
        var home = Path.Combine(Home, ".codeably", "codeably.yml");

        ConfigDiscovery.Find(path => path == home).Should().Be(home);
    }

    [Fact]
    public void Nothing_RelativeDefault() =>
        ConfigDiscovery.Find(_ => false).Should().Be("config/codeably.yml");
}
