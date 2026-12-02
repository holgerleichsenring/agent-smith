using AgentSmith.Contracts.Naming;
using FluentAssertions;

namespace AgentSmith.Tests.Naming;

/// <summary>2026-12-02-ab71b: the new name wins, the old one is read when the new one is missing, nothing moves.</summary>
public sealed class RenamedPathTests
{
    private const string New = "/app/config/codeably.yml";
    private const string Old = "/app/config/agentsmith.yml";

    [Fact]
    public void OnlyCurrent_NoWarning() =>
        RenamedPath.Resolve(New, [Old], p => p == New).Should().Be(new ResolvedPath(New, null));

    [Fact]
    public void OnlyRetired_ReadWithRenameWarning()
    {
        var resolved = RenamedPath.Resolve(New, [Old], p => p == Old);

        resolved.Path.Should().Be(Old);
        resolved.Warning.Should().Contain("rename it to " + New).And.Contain(RenamedPath.RetiredUntil);
    }

    [Fact]
    public void Both_CurrentWins_IgnoredWarning()
    {
        var resolved = RenamedPath.Resolve(New, [Old], _ => true);

        resolved.Path.Should().Be(New);
        resolved.Warning.Should().Contain(Old + " beside it is ignored");
    }

    [Fact]
    public void Neither_Current() =>
        RenamedPath.Resolve(New, [Old], _ => false).Should().Be(new ResolvedPath(New, null));
}

/// <summary>2026-12-02-ab71b: the server's file and the relative default under the new name.</summary>
public sealed class ProductConfigFileTests
{
    [Fact]
    public void ConfigPathSet_Wins() =>
        ProductConfigFile.ForServer(name => name == "CONFIG_PATH" ? "/etc/x.yml" : null, _ => true)
            .Should().Be(new ResolvedPath("/etc/x.yml", null));

    [Fact]
    public void RetiredMounted_Read()
    {
        var resolved = ProductConfigFile.ForServer(_ => null, p => p == "/app/config/agentsmith.yml");

        resolved.Path.Should().Be("/app/config/agentsmith.yml");
        resolved.Warning.Should().Contain("/app/config/codeably.yml");
    }

    [Fact]
    public void RelativeRetired_Read() =>
        ProductConfigFile.In("config", p => p == "config/agentsmith.yml").Path.Should().Be("config/agentsmith.yml");

    [Fact]
    public void NothingMounted_NewDefault() =>
        ProductConfigFile.ForServer(_ => null, _ => false).Path.Should().Be(ProductConfigFile.ServerDefault);
}
