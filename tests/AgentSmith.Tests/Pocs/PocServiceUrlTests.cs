using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-11-30-4b84d, reversed in part by 2026-12-01-f674 (operator): an absolute http or https URL to any host;
/// plain http off the cluster is said, not refused.</summary>
public sealed class PocServiceUrlTests
{
    [Theory]
    [InlineData("https://argocd.example.internal", true)]
    [InlineData("http://argocd-server.argocd.svc", true)]
    [InlineData("http://x.y.svc.cluster.local:8080", true)]
    [InlineData("HTTP://ARGOCD-SERVER.ARGOCD.SVC", true)]
    [InlineData("http://argocd.example.internal", true)]
    [InlineData("http://sealed-secrets.sealed-secrets:8080", true)]
    [InlineData("ftp://x.y.svc", false)]
    [InlineData("argocd-server.argocd.svc", false)]
    [InlineData("", false)]
    public void Accepts_AnAbsoluteHttpOrHttpsUrl(string value, bool accepted) =>
        PocServiceUrl.Accepts(value).Should().Be(accepted);

    [Theory]
    [InlineData("http://argocd.example.internal", true)]
    [InlineData("http://sealed-secrets.sealed-secrets:8080", true)]
    [InlineData("http://argocd-server.argocd.svc", false)]
    [InlineData("http://x.y.svc.cluster.local:8080", false)]
    [InlineData("https://argocd.example.internal", false)]
    [InlineData("not a url", false)]
    public void IsUnencryptedOffCluster_IsPlainHttpToANonServiceHost(string value, bool off) =>
        PocServiceUrl.IsUnencryptedOffCluster(value).Should().Be(off);
}
