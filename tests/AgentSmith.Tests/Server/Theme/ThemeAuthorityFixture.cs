using AgentSmith.Tests.Server.Auth;

namespace AgentSmith.Tests.Server.Theme;

/// <summary>
/// 2026-12-03-2ab4b: an enforcing server with a migrated store, so a theme saved through the settings PUT is what the
/// anonymous reads answer.
/// </summary>
public sealed class ThemeAuthorityFixture : AuthorityFixture
{
    protected override bool MigratesStore => true;

    protected override string AuthYaml(string authority) => $"""
        auth:
          authority: {authority}
          audience: {Audience}
          enforce: true
        """;
}
