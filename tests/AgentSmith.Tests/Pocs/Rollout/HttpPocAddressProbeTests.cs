using System.Net;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Services.Pocs;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Rollout;

/// <summary>2026-12-02-d5ff: the probe reads only the status; below 500 answers, a 5xx or a failed send does not; the dial
/// refuses loopback and link-local addresses.</summary>
public sealed class HttpPocAddressProbeTests
{
    private static readonly Uri Url = new("https://todo.poc.example.internal/");

    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.MovedPermanently, true)]
    [InlineData(HttpStatusCode.NotFound, true)]
    [InlineData(HttpStatusCode.BadGateway, false)]
    public async Task Probe_AStatus_AnswersBelow500(HttpStatusCode status, bool answered)
    {
        var answer = await Probe(new Answering(_ => new HttpResponseMessage(status))).ProbeAsync(Url, TimeSpan.FromSeconds(5), default);

        (answer.Status, answer.Answered).Should().Be(((int)status, answered));
    }

    // 2026-12-02-ceb4: what confirms the app — 2xx/3xx, 401/403 on '/' only; a 404 or another 4xx answers but does not.
    [Theory]
    [InlineData("https://todo.poc.example.internal/", 200, true)]
    [InlineData("https://todo.poc.example.internal/", 301, true)]
    [InlineData("https://todo.poc.example.internal/", 401, true)]
    [InlineData("https://todo.poc.example.internal/", 403, true)]
    [InlineData("https://todo.poc.example.internal/healthz", 401, false)]
    [InlineData("https://todo.poc.example.internal/healthz", 204, true)]
    [InlineData("https://todo.poc.example.internal/", 404, false)]
    [InlineData("https://todo.poc.example.internal/", 400, false)]
    [InlineData("https://todo.poc.example.internal/", 502, false)]
    public void Confirms_ByStatusAndPath(string url, int status, bool confirms) =>
        new PocAddressAnswer(new Uri(url), status).Confirms.Should().Be(confirms);

    [Theory]
    [InlineData("https://todo.poc.example.internal/", false)]
    [InlineData("https://other.example.internal/", true)]
    [InlineData("http://todo.poc.example.internal/login", true)]
    public void Confirms_AnHttpRedirect_NotWhenItOnlyUpgradesToHttpsOnTheSameHost(string location, bool confirms) =>
        new PocAddressAnswer(new Uri("http://todo.poc.example.internal/"), 308, Location: new Uri(location)).Confirms.Should().Be(confirms);

    [Fact]
    public async Task Probe_ARedirect_ReturnsItsLocation_ResolvedAgainstTheUrl()
    {
        var answer = await Probe(new Answering(_ => new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("/login", UriKind.Relative) } }))
            .ProbeAsync(Url, TimeSpan.FromSeconds(5), default);

        answer.Location.Should().Be(new Uri("https://todo.poc.example.internal/login"));
    }

    [Fact]
    public async Task Probe_ASendThatFails_IsNoAnswer_WithTheReason()
    {
        var answer = await Probe(new Answering(_ => throw new HttpRequestException(HttpRequestError.ConnectionError, "refused")))
            .ProbeAsync(Url, TimeSpan.FromSeconds(5), default);

        answer.Status.Should().BeNull();
        answer.Said.Should().Be("ConnectionError");
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("169.254.169.254", true)]
    [InlineData("::1", true)]
    [InlineData("fe80::1", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("10.1.2.3", false)]
    [InlineData("203.0.113.7", false)]
    public void Dial_RefusesLoopbackAndLinkLocal_NotPrivateRanges(string address, bool refused) =>
        PocAddressDial.IsRefused(IPAddress.Parse(address)).Should().Be(refused);

    private static HttpPocAddressProbe Probe(HttpMessageHandler handler)
    {
        var clients = Mock.Of<IHttpClientFactory>(f => f.CreateClient(HttpPocAddressProbe.ClientName) == new HttpClient(handler));
        return new HttpPocAddressProbe(clients, NullLogger<HttpPocAddressProbe>.Instance);
    }

    private sealed class Answering(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
