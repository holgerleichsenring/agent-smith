using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2b: the protected-resource document exists only with an authority and a public address.</summary>
public sealed class McpResourceMetadataTests
{
    private const string Authority = "https://login.example.test/tenant/v2.0";

    [Fact]
    public void Document_AnAuthorityAndADashboardUrl_NameTheResourceAndTheIssuer()
    {
        var metadata = Metadata(Authority, "https://dashboard.example.test/");

        metadata.Document()!.Resource.Should().Be("https://dashboard.example.test/api/mcp");
        metadata.Document()!.AuthorizationServers.Should().Equal(Authority);
        metadata.DocumentUrl().Should().Be("https://dashboard.example.test/api/mcp/oauth-protected-resource");
    }

    [Theory]
    [InlineData(null, "https://dashboard.example.test")]
    [InlineData(Authority, null)]
    [InlineData(Authority, "")]
    public void Document_WithoutAnAuthorityOrADashboardUrl_IsNone(string? authority, string? dashboardUrl)
    {
        var metadata = Metadata(authority, dashboardUrl);

        metadata.Document().Should().BeNull();
        metadata.DocumentUrl().Should().BeNull("a challenge then names no document");
    }

    private static McpResourceMetadata Metadata(string? authority, string? dashboardUrl)
    {
        var config = ProjectScopeUnderTest.Configured();
        config.Dialogue.DashboardUrl = dashboardUrl;
        return new McpResourceMetadata(new TokenAuthorityConfig { Authority = authority },
            new ProjectScopeUnderTest.FixedLoader(config), new ServerContext("agentsmith.yml"));
    }
}
