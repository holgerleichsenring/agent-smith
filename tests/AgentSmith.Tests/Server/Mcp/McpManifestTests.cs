using System.Net;
using System.Security.Claims;
using System.Text.Json;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2g: GET {endpoint}/manifest over the real composition — the hashes tools/list publishes to the same
/// caller, the endpoint's permission, and the pinned hash of every tool.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class McpManifestTests(McpAuthorityFixture fixture) : IClassFixture<McpAuthorityFixture>
{
    [Theory]
    [InlineData(McpResourceMetadata.EndpointPath, "identity.read")]
    [InlineData(McpAdminHostExtensions.EndpointPath, "admin.assistant")]
    public async Task McpManifest_AnswersTheHashesToolsListPublishes(string endpoint, string permission)
    {
        var listed = (await McpWire.ResultAsync(await SendAsync(McpWire.Request("tools/list", null, Bearer(Admins), endpoint))))
            .GetProperty("tools").EnumerateArray()
            .Select(t => (t.GetProperty("name").GetString(), t.GetProperty("_meta").GetProperty(McpToolHash.MetaKey).GetString()))
            .ToList();

        var manifest = await ManifestAsync(endpoint, Bearer(Admins));

        manifest.GetProperty("endpoint").GetString().Should().Be(endpoint);
        manifest.GetProperty("permission").GetString().Should().Be(permission);
        var build = fixture.Server.Services.GetRequiredService<BuildIdentity>();
        Optional(manifest, "revision").Should().Be(build.Revision, "the manifest names the build that serves it");
        Optional(manifest, "version").Should().Be(build.Version);
        manifest.GetProperty("tools").EnumerateArray()
            .Select(t => (t.GetProperty("name").GetString(), t.GetProperty("sha256").GetString()))
            .Should().Equal(listed).And.NotBeEmpty();
        listed.Select(t => $"{endpoint}\t{t.Item1}\t{t.Item2}").Should().BeSubsetOf(McpToolPins.Pinned(),
            "a client compares what it was offered against the release's pin file");
    }

    [Fact]
    public async Task McpManifest_TheAdminManifest_RefusesAnOperator()
    {
        var response = await fixture.Server.Client.SendAsync(Get(McpAdminHostExtensions.EndpointPath, Bearer(AlphaTeam)));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, "the manifest needs its endpoint's permission");
    }

    private async Task<JsonElement> ManifestAsync(string endpoint, string bearer)
    {
        var response = await fixture.Server.Client.SendAsync(Get(endpoint, bearer));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static string? Optional(JsonElement document, string name) =>
        document.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static HttpRequestMessage Get(string endpoint, string bearer) =>
        new(HttpMethod.Get, endpoint + "/manifest") { Headers = { Authorization = new("Bearer", bearer) } };

    private string Bearer(string group) =>
        fixture.Issuer.Token(AuthorityFixture.Audience, extra: [new Claim("groups", group)], subject: $"{group}-person");

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request) => fixture.Server.Client.SendAsync(request);
}
