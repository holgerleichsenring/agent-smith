using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-11-30-4b84d: https anywhere, plain http only to a Kubernetes service name.</summary>
public sealed class PocServiceUrlTests
{
    [Theory]
    [InlineData("https://argocd.example.internal", true)]
    [InlineData("http://argocd-server.argocd.svc", true)]
    [InlineData("http://x.y.svc.cluster.local:8080", true)]
    [InlineData("HTTP://ARGOCD-SERVER.ARGOCD.SVC", true)]
    [InlineData("http://argocd.example.internal", false)]
    [InlineData("http://sealed-secrets.sealed-secrets:8080", false)]
    [InlineData("ftp://x.y.svc", false)]
    [InlineData("argocd-server.argocd.svc", false)]
    [InlineData("", false)]
    public void Accepts_HttpsOrHttpToAClusterService(string value, bool accepted) =>
        PocServiceUrl.Accepts(value).Should().Be(accepted);
}
