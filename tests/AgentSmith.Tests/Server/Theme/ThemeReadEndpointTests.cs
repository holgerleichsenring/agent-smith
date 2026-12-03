using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Theme;

/// <summary>
/// 2026-12-03-2ab4d: on a booted server whose admin agent reads images, POST /api/config/theme/read refuses an upload
/// it cannot read with the reason, and answers a readable one with 202 and the run id while the run is still held.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(TestSupport.EnvVarCollection.Name)]
public sealed class ThemeReadEndpointTests(ThemeReadAuthorityFixture fixture) : IClassFixture<ThemeReadAuthorityFixture>
{
    internal const string Route = "/api/config/theme/read";
    internal static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    [Fact]
    public async Task Read_NoParts_Is400NamingTheCount()
    {
        var form = Upload();
        form.Add(new StringContent("no screenshot"), "note");

        await RefusedAsync(form, "this upload holds 0");
    }

    [Fact]
    public async Task Read_FiveParts_Is400NamingTheCeiling() =>
        await RefusedAsync(Upload(Png, Png, Png, Png, Png), "1 to 4 screenshots");

    [Fact]
    public async Task Read_AGif_Is400NamingThePart() =>
        await RefusedAsync(Upload("GIF89a-made-up-bytes"u8.ToArray()), "'shot-0.png' is not a PNG, JPEG or WebP image");

    [Fact]
    public async Task Read_APartOverTheImageBound_Is400NamingTheBound()
    {
        var large = new byte[TicketImageAttachment.MaxSizeBytes + 1];
        Png.CopyTo(large, 0);

        await RefusedAsync(Upload(large), "5 MB");
    }

    [Fact]
    public async Task Read_AValidUpload_Answers202WithTheRunId_BeforeTheRunEnds()
    {
        var response = await SendAsync(Upload(Png, Png), Permissions.ConfigWrite);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var runId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("runId").GetString();
        runId.Should().NotBeNullOrEmpty();
        var started = await fixture.Runs.FirstStarted.OrHang("the theme-read run to start");
        started.RunId.Should().Be(runId);
        started.Pipeline.Should().Be(PipelinePresets.ThemeReadName);
        ((IReadOnlyList<DialogImage>)started.Seeds[ContextKeys.ThemeReadImages]).Should().HaveCount(2)
            .And.OnlyContain(i => i.MediaType == "image/png");
        fixture.Runs.Release();
    }

    private async Task RefusedAsync(HttpContent upload, string reason)
    {
        var response = await SendAsync(upload, Permissions.ConfigWrite);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(reason);
    }

    internal static MultipartFormDataContent Upload(params byte[][] parts)
    {
        var content = new MultipartFormDataContent();
        for (var i = 0; i < parts.Length; i++)
        {
            var part = new ByteArrayContent(parts[i]);
            part.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            content.Add(part, "images", $"shot-{i}.png");
        }
        return content;
    }

    private Task<HttpResponseMessage> SendAsync(HttpContent content, params string[] permissions) =>
        Send(fixture, content, permissions);

    internal static Task<HttpResponseMessage> Send(AuthorityFixture on, HttpContent content, params string[] permissions)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Route) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", on.Issuer.Token(AuthorityFixture.Audience, permissions));
        return on.Server.Client.SendAsync(request);
    }
}
