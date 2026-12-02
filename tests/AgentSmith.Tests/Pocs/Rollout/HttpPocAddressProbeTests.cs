using System.Net;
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
