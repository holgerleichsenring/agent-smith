using System.Net;
using AgentSmith.Server.Security;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Theme;

/// <summary>
/// 2026-12-03-2ab4d: on a booted server that names no admin agent, the theme read is refused before the upload is read,
/// naming dialogue.admin_agent; a caller without config.write is refused before that.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(TestSupport.EnvVarCollection.Name)]
public sealed class ThemeReadWithoutAgentTests(ThemeAuthorityFixture fixture) : IClassFixture<ThemeAuthorityFixture>
{
    [Fact]
    public async Task Read_NoAdminAgent_Is400NamingTheKey()
    {
        var response = await ThemeReadEndpointTests.Send(
            fixture, ThemeReadEndpointTests.Upload(ThemeReadEndpointTests.Png), Permissions.ConfigWrite);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("dialogue.admin_agent");
    }

    [Fact]
    public async Task Read_WithoutConfigWrite_IsForbidden() =>
        (await ThemeReadEndpointTests.Send(fixture, ThemeReadEndpointTests.Upload(ThemeReadEndpointTests.Png), Permissions.ConfigRead))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
}
