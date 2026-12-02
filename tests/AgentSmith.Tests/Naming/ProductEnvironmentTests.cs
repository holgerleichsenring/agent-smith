using AgentSmith.Sandbox.Wire;
using FluentAssertions;

namespace AgentSmith.Tests.Naming;

/// <summary>2026-12-02-ab71c: the CODEABLY_ name is read. 2026-12-02-01f0b: the AGENTSMITH_ spelling is not.</summary>
public sealed class ProductEnvironmentTests
{
    private static Func<string, string?> Env(params (string Name, string Value)[] vars) =>
        name => vars.FirstOrDefault(v => v.Name == name).Value;

    [Fact]
    public void NewSet_NewRead() =>
        ProductEnvironment.Get("CODEABLY_TRACE", Env(("CODEABLY_TRACE", "true"))).Should().Be("true");

    [Fact]
    public void RetiredOnly_NotRead() =>
        ProductEnvironment.Get("CODEABLY_TRACE", Env(("AGENTSMITH_TRACE", "true"))).Should().BeNull();

    [Fact]
    public void Both_NewRead() =>
        ProductEnvironment.Get("CODEABLY_TRACE", Env(("CODEABLY_TRACE", "false"), ("AGENTSMITH_TRACE", "true")))
            .Should().Be("false");
}
