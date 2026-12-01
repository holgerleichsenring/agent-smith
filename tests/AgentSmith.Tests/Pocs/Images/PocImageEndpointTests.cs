using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Images;

/// <summary>
/// 2026-12-01-b518c, over HTTP on an enforcing server: the owner gives a PoC a picture, the list and detail carry its version,
/// GET answers the bytes; another person gets the empty 404; a person-granted admin replaces it; a remove brings the icon
/// back; a GIF and an over-bound body are refused naming why.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocImageEndpointTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task Owner_PutsAPicture_ListAndDetailCarryItsVersion_GetAnswersTheBytes()
    {
        var poc = await SeedAsync("pic-owner");

        var put = await PutAsync(Ann, poc.Id, PocImageRulesTests.Png);

        put.StatusCode.Should().Be(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        var version = (await Json(put)).GetProperty("imageVersion").GetString();
        (await Json(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}"))).GetProperty("imageVersion").GetString().Should().Be(version);
        var item = (await Json(await _client.CallAsync(Ann, HttpMethod.Get, "/api/pocs"))).GetProperty("pocs").EnumerateArray()
            .Single(p => p.GetProperty("id").GetInt64() == poc.Id);
        item.GetProperty("imageVersion").GetString().Should().Be(version);
        var get = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}/image");
        get.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await get.Content.ReadAsByteArrayAsync()).Should().Equal(PocImageRulesTests.Png);
    }

    [Fact]
    public async Task AnotherPerson_GetsTheEmpty404_AnAdminReplaces_ARemoveBringsTheIconBack()
    {
        var poc = await SeedAsync("pic-admin");

        (await PutAsync(Bob, poc.Id, PocImageRulesTests.Png)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await PutAsync(GrantedAdmin, poc.Id, PocImageRulesTests.Png)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _client.CallAsync(Ann, HttpMethod.Delete, $"/api/pocs/{poc.Id}/image")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}/image")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Json(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}"))).GetProperty("imageVersion").ValueKind
            .Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task AGifAndAnOverBoundBody_AreRefusedNamingWhy()
    {
        var poc = await SeedAsync("pic-refused");

        var gif = await PutAsync(Ann, poc.Id, [.. "GIF89a"u8, 1, 2]);
        var large = await PutAsync(Ann, poc.Id, [.. PocImageRulesTests.Png, .. new byte[513 * 1024]]);

        gif.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await gif.Content.ReadAsStringAsync()).Should().Contain("image/gif");
        large.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await large.Content.ReadAsStringAsync()).Should().Contain("pocs.display.image_max_kb");
    }

    private async Task<HttpResponseMessage> PutAsync(string group, long pocId, byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return await _client.SendContentAsync(group, HttpMethod.Put, $"/api/pocs/{pocId}/image", content);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private Task<Poc> SeedAsync(string name) => _client.ReadAsync(async db =>
    {
        var poc = PocRows.Poc(name, "poc-ann");
        (poc.Owner, poc.State) = ("ann-person", PocStates.Ready);
        return await PocRows.AddAsync(db, poc);
    });
}
