using AgentSmith.Sandbox.Wire;
using FluentAssertions;

namespace AgentSmith.Tests.Naming;

/// <summary>2026-12-02-ab71c: CODEABLY_ first, the AGENTSMITH_ spelling while it is unset or empty.</summary>
public sealed class ProductEnvironmentTests
{
    private static Func<string, string?> Env(params (string Name, string Value)[] vars) =>
        name => vars.FirstOrDefault(v => v.Name == name).Value;

    [Fact]
    public void NewSet_NewRead() =>
        ProductEnvironment.Get("CODEABLY_TRACE", Env(("CODEABLY_TRACE", "true"))).Should().Be("true");

    [Fact]
    public void OnlyRetired_RetiredRead() =>
        ProductEnvironment.Get("CODEABLY_TRACE", Env(("AGENTSMITH_TRACE", "true"))).Should().Be("true");

    [Fact]
    public void Both_NewWins() =>
        ProductEnvironment.Get("CODEABLY_TRACE", Env(("CODEABLY_TRACE", "false"), ("AGENTSMITH_TRACE", "true")))
            .Should().Be("false");

    [Fact]
    public void NewEmpty_RetiredRead() =>
        ProductEnvironment.Get("CODEABLY_TRACE", Env(("CODEABLY_TRACE", ""), ("AGENTSMITH_TRACE", "true"))).Should().Be("true");

    [Fact]
    public void OtherName_NoFallback() =>
        ProductEnvironment.Get("REDIS_URL", Env(("AGENTSMITH_REDIS_URL", "x"))).Should().BeNull();

    [Fact]
    public void RetiredInUse_ListsOnlyUnshadowed()
    {
        var env = Env(("AGENTSMITH_TRACE", "1"), ("AGENTSMITH_ADMIN_GRANT", "x"), ("CODEABLY_ADMIN_GRANT", "y"),
            ("AGENTSMITH_SECRET_617069__DB_PASSWORD", "s"), ("AGENTSMITH_MUSL_LIB", "/lib"));

        ProductEnvironment.RetiredInUse(env).Should().Equal(("AGENTSMITH_TRACE", "CODEABLY_TRACE"));
        ProductEnvironment.Warning(env).Should().Contain("AGENTSMITH_TRACE -> CODEABLY_TRACE").And.Contain("2027-03-01");
    }

    [Fact]
    public void NothingRetired_NoWarning() =>
        ProductEnvironment.Warning(Env(("CODEABLY_TRACE", "1"))).Should().BeNull();
}
