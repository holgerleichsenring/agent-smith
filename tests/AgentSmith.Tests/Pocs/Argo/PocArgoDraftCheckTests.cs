using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services.Providers.DraftChecks;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Argo;

/// <summary>2026-11-23-c81ec: the studio's Test of an argo block — values, the catalog token, its expiry and the probe
/// (2026-12-01-f674: no ApplicationSet step; a transport line for http off the cluster).</summary>
public sealed class PocArgoDraftCheckTests
{
    private readonly FakeArgoCd _argo = new();

    [Fact]
    public async Task Run_ASoundDraft_WalksEveryStep()
    {
        var report = await Check(FakeArgoHost.Jwt(null)).RunAsync(new PocArgoCheckRequest("main", PocsConfigTests.SoundArgo()), default);

        report.Steps.Select(s => s.Key).Should().Equal("secret", "token", "scope");
        report.Steps[1].Detail.Should().Be("The token has no expiry.");
        report.Ok.Should().BeTrue();
    }

    // 2026-12-01-f674 (operator): plain http off the cluster is accepted, and the check says what it costs.
    [Theory]
    [InlineData("http://argocd.test.example.internal", true)]
    [InlineData("http://argocd-server.argocd.svc", false)]
    [InlineData("https://argocd.example.internal", false)]
    public async Task Run_AnHttpUrlOffTheCluster_AddsAPassingTransportLine(string url, bool said)
    {
        var argo = PocsConfigTests.SoundArgo();
        argo.Url = url;

        var report = await Check(FakeArgoHost.Jwt(null)).RunAsync(new PocArgoCheckRequest("main", argo), default);

        report.Ok.Should().BeTrue();
        var transport = report.Steps.Where(s => s.Key == "transport").ToList();
        transport.Should().HaveCount(said ? 1 : 0);
        if (said) transport[0].Detail.Should().Contain("travels unencrypted");
    }

    [Fact]
    public async Task Run_ATokenThatIsNoJwt_StopsAtTheTokenStep()
    {
        var report = await Check("plain-token").RunAsync(new PocArgoCheckRequest("main", PocsConfigTests.SoundArgo()), default);

        report.Steps.Last().Should().Match<DraftCheckStep>(s => s.Key == "token" && !s.Ok);
    }

    [Fact]
    public async Task Run_ABadDraft_IsRefusedBeforeAnyRequest()
    {
        var argo = PocsConfigTests.SoundArgo();
        argo.Url = "argocd";

        var report = await Check(FakeArgoHost.Jwt(null)).RunAsync(new PocArgoCheckRequest("main", argo), default);

        report.Steps.Should().ContainSingle().Which.Key.Should().Be("values");
    }

    private PocArgoDraftCheck Check(string token) =>
        new(Mock.Of<ISecretValues>(s => s.Resolve("poc_argo_token") == token), _argo, new DraftCheckCollector(), TimeProvider.System,
            NullLogger<PocArgoDraftCheck>.Instance);
}
