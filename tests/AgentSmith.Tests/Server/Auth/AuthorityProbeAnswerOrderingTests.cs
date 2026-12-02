using System.Net;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Server.Services.Startup;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server.Auth;

/// <summary>
/// 2026-12-02-b4ac: after a restart the token handler's first key fetch can land while the probe's first pass
/// is still waiting. That pass then fails on what it saw before the answer, and recording it would put back
/// the finding the answer had just lifted, with nothing to lift it again before the next pass.
/// </summary>
public sealed class AuthorityProbeAnswerOrderingTests
{
    private const string Authority = "http://127.0.0.1:1";

    private readonly StartupFindings _findings = new();

    [Fact]
    public async Task AuthProbe_AnsweredDuringAFailingPass_RecordsNothing()
    {
        AuthorityReachabilityProbe? probe = null;
        probe = Probe(new AnsweredMidPass(() => probe!.Answered()));

        await probe.ProbeAsync(CancellationToken.None);

        _findings.All.Should().BeEmpty("the authority answered after this pass began");
        probe.IsUnreachable.Should().BeFalse();
    }

    [Fact]
    public async Task AuthProbe_AnsweredBeforeThePass_TheFailureIsRecorded()
    {
        var probe = Probe(new AnsweredMidPass(() => { }));
        probe.Answered();

        await probe.ProbeAsync(CancellationToken.None);

        _findings.All.Should().ContainSingle("an answer from before the pass began says nothing about it");
        probe.IsUnreachable.Should().BeTrue();
    }

    private AuthorityReachabilityProbe Probe(IHttpClientFactory clients) =>
        new(new TokenAuthorityConfig { Authority = Authority, Enforce = true },
            _findings, clients, NullLogger<AuthorityReachabilityProbe>.Instance);

    /// <summary>Runs <paramref name="meanwhile"/> while the pass waits, and the pass then fails with a 503.</summary>
    private sealed class AnsweredMidPass(Action meanwhile) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Failing(meanwhile));

        private sealed class Failing(Action meanwhile) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                meanwhile();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }
        }
    }
}
