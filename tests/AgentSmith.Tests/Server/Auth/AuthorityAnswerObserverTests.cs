using System.Net;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Startup;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server.Auth;

/// <summary>
/// 2026-12-02-b4ac: the token handler's own fetch of the authority's keys is evidence that the authority
/// answers. Without it the auth finding stood until the next probe pass, although sign-in already worked.
/// </summary>
public sealed class AuthorityAnswerObserverTests
{
    /// <summary>A loopback port nothing listens on, so the probe's own pass fails.</summary>
    private const string Authority = "http://127.0.0.1:1/tenant-a/";

    private readonly StartupFindings _findings = new();

    private readonly IHttpClientFactory _clients = new ServiceCollection()
        .AddHttpClient().BuildServiceProvider().GetRequiredService<IHttpClientFactory>();

    [Fact]
    public async Task AuthorityAnswer_TheKeyFetchSucceeds_LiftsTheFinding()
    {
        var probe = await UnreachableProbeAsync();

        await Fetch(probe, "http://127.0.0.1:1/common/discovery/keys", HttpStatusCode.OK);

        _findings.All.Should().BeEmpty("the authority just answered this server");
        probe.IsUnreachable.Should().BeFalse();
    }

    [Fact]
    public async Task AuthorityAnswer_TheAuthorityFails_LiftsNothing()
    {
        var probe = await UnreachableProbeAsync();

        await Fetch(probe, Authority + ".well-known/openid-configuration", HttpStatusCode.ServiceUnavailable);

        _findings.All.Should().ContainSingle();
        probe.IsUnreachable.Should().BeTrue();
    }

    [Fact]
    public async Task AuthorityAnswer_AnotherHostAnswers_LiftsNothing()
    {
        var probe = await UnreachableProbeAsync();

        await Fetch(probe, "http://127.0.0.2:1/tenant-a/.well-known/openid-configuration", HttpStatusCode.OK);

        _findings.All.Should().ContainSingle("an answer from somewhere else says nothing about the authority");
    }

    private async Task<AuthorityReachabilityProbe> UnreachableProbeAsync()
    {
        var probe = new AuthorityReachabilityProbe(new TokenAuthorityConfig { Authority = Authority, Enforce = true },
            _findings, _clients, NullLogger<AuthorityReachabilityProbe>.Instance);
        await probe.ProbeAsync(CancellationToken.None);
        _findings.All.Should().ContainSingle("the probe must have recorded the finding for its lifting to mean anything");
        return probe;
    }

    private static async Task Fetch(AuthorityReachabilityProbe probe, string url, HttpStatusCode status)
    {
        using var client = new HttpClient(new AuthorityAnswerObserver(probe, Authority) { InnerHandler = new Answering(status) });
        using var _ = await client.GetAsync(url);
    }

    private sealed class Answering(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status));
    }
}
