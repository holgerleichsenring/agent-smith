using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Configuration.Theme;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Theme;

/// <summary>
/// 2026-12-03-2ab4b: on a booted server with enforcement on, a theme saved through the settings PUT is answered by the
/// two theme reads to a caller with no token at all — resolved, never as its DESIGN.md — and the check judges a draft
/// for a config.read holder without saving it. Cases in this class share one server and save the theme they read.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(TestSupport.EnvVarCollection.Name)]
public sealed class ThemeEndpointTests(ThemeAuthorityFixture fixture) : IClassFixture<ThemeAuthorityFixture>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    [Fact]
    public async Task Theme_NoneSaved_AnswersInactive_WithoutACaller()
    {
        (await SaveAsync(new { designMd = "" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var answer = await fixture.Server.Client.GetFromJsonAsync<JsonElement>("/api/theme");

        answer.GetProperty("active").GetBoolean().Should().BeFalse();
        (await fixture.Server.Client.GetAsync("/api/theme/logo")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Theme_ALightOnlyTheme_AnswersTheLightVariantWithItsStates_AndNoDark()
    {
        (await SaveAsync(new { designMd = ThemeSamples.Design(light: ThemeSamples.Light()), productName = "Works" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await fixture.Server.Client.GetAsync("/api/theme");
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();

        response.Headers.CacheControl!.NoCache.Should().BeTrue();
        answer.GetProperty("active").GetBoolean().Should().BeTrue();
        answer.GetProperty("productName").GetString().Should().Be("Works");
        var variants = answer.GetProperty("variants");
        variants.TryGetProperty("dark", out _).Should().BeFalse();
        variants.GetProperty("light").GetProperty("colors").GetProperty("app-needs").GetString().Should().Be("#946200");
        variants.GetProperty("light").GetProperty("brandSidebar").ValueKind.Should().Be(JsonValueKind.Null);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("Prose the theme ignores");
    }

    [Fact]
    public async Task Logo_IsTypedFromItsBytes_Sniffless_WithAnETagThatMovesWithTheLogo()
    {
        var design = ThemeSamples.Design(ThemeSamples.Dark());
        (await SaveAsync(new { designMd = design, logo = Convert.ToBase64String(Png) })).StatusCode.Should().Be(HttpStatusCode.OK);

        var first = await fixture.Server.Client.GetAsync("/api/theme/logo");
        var again = await fixture.Server.Client.GetAsync("/api/theme/logo");
        await SaveAsync(new { designMd = design, logo = Convert.ToBase64String([.. Png, 5]) });
        var moved = await fixture.Server.Client.GetAsync("/api/theme/logo");

        first.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        first.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        first.Headers.GetValues("Content-Security-Policy").Should().Equal("sandbox");
        (await first.Content.ReadAsByteArrayAsync()).Should().Equal(Png);
        again.Headers.ETag.Should().Be(first.Headers.ETag);
        moved.Headers.ETag.Should().NotBe(first.Headers.ETag);
        var revalidate = new HttpRequestMessage(HttpMethod.Get, "/api/theme");
        revalidate.Headers.IfNoneMatch.Add(moved.Headers.ETag!);
        (await fixture.Server.Client.SendAsync(revalidate)).StatusCode.Should().Be(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task Save_TextIllegibleOnItsGround_Is400NamingBothKeysAndTheRatio()
    {
        var light = ThemeSamples.Light();
        (light["app-ground"], light["app-text"]) = ("#ffffff", "#777777");

        var response = await SaveAsync(new { designMd = ThemeSamples.Design(light: light) });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("app-text-light #777777 on app-ground-light #ffffff is 4.48:1");
    }

    [Fact]
    public async Task Check_AnIllegibleDraft_AnswersItsProblems_AndSavesNothing()
    {
        var dark = ThemeSamples.Dark();
        dark["app-text"] = "#2a2a2a";
        var before = await SendAsync(HttpMethod.Get, "/api/config/settings/theme", null, Permissions.ConfigRead);

        var check = await SendAsync(HttpMethod.Post, "/api/config/settings/theme/check",
            new { designMd = ThemeSamples.Design(dark) }, Permissions.ConfigRead);
        var after = await SendAsync(HttpMethod.Get, "/api/config/settings/theme", null, Permissions.ConfigRead);

        check.StatusCode.Should().Be(HttpStatusCode.OK);
        (await check.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("problems")[0].GetString().Should().Contain("app-text #2a2a2a");
        (await after.Content.ReadAsStringAsync()).Should().Be(await before.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Check_WithoutConfigRead_IsForbidden() =>
        (await SendAsync(HttpMethod.Post, "/api/config/settings/theme/check", new { designMd = "" }, Permissions.RunsRead))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

    private Task<HttpResponseMessage> SaveAsync(object doc) =>
        SendAsync(HttpMethod.Put, "/api/config/settings/theme", doc, Permissions.ConfigWrite);

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string route, object? body, params string[] permissions)
    {
        var request = new HttpRequestMessage(method, route) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", fixture.Issuer.Token(AuthorityFixture.Audience, permissions));
        return fixture.Server.Client.SendAsync(request);
    }
}
