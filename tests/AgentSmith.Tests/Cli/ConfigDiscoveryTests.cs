using AgentSmith.Cli;
using AgentSmith.Contracts.Services;
using FluentAssertions;

namespace AgentSmith.Tests.Cli;

/// <summary>
/// 2026-11-30-de1ed (fix of a de1eb regression): the home-directory config is a host path; only the working-directory
/// lookup follows the methodology directory. 2026-12-02-ab71b: each slot is codeably.yml, agentsmith.yml the fallback,
/// and the home slot is ~/.codeably/ with ~/.agentsmith/ read while the new one is missing.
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
    public void RetiredOnly_Found()
    {
        var old = Path.Combine(Home, ".agentsmith", "agentsmith.yml");
        var warnings = new List<string>();

        ConfigDiscovery.Find(path => path == old, warnings.Add).Should().Be(old);
        warnings.Should().ContainSingle().Which.Should().Contain("codeably.yml");
    }

    [Fact]
    public void Nothing_RelativeDefault() =>
        ConfigDiscovery.Find(_ => false, _ => { }).Should().Be("config/codeably.yml");
}
