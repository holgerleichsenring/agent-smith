using AgentSmith.Cli;
using AgentSmith.Contracts.Services;
using FluentAssertions;

namespace AgentSmith.Tests.Cli;

/// <summary>
/// 2026-11-30-de1ed (fix of a de1eb regression): the home-directory config is a host path and stays under
/// ~/.agentsmith/; only the working-directory lookup follows the methodology directory.
/// </summary>
public sealed class ConfigDiscoveryTests
{
    [Fact]
    public void Paths_HomeLookup_StaysUnderAgentsmith()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        ConfigDiscovery.Paths[^1].Should().Be(Path.Combine(home, ".agentsmith/agentsmith.yml"));
        ConfigDiscovery.Paths[0].Should().EndWith(ProjectMetaPaths.ConfigYaml, "the working-directory lookup follows the methodology directory");
    }
}
