using AgentSmith.Contracts.Naming;
using FluentAssertions;

namespace AgentSmith.Tests.Naming;

/// <summary>2026-12-02-01f0b: the server's file is CONFIG_PATH when set, else /app/config/codeably.yml; agentsmith.yml
/// is no longer looked for.</summary>
public sealed class ProductConfigFileTests
{
    [Fact]
    public void ConfigPathSet_Wins() =>
        ProductConfigFile.ForServer(name => name == "CONFIG_PATH" ? "/etc/x.yml" : null).Should().Be("/etc/x.yml");

    [Fact]
    public void Default_IsCodeably() =>
        ProductConfigFile.ForServer(_ => null).Should().Be("/app/config/codeably.yml");

    [Fact]
    public void EmptyConfigPath_Default() =>
        ProductConfigFile.ForServer(_ => "").Should().Be(ProductConfigFile.ServerDefault);
}
