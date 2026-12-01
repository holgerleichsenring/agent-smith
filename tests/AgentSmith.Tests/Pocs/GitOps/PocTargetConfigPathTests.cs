using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-f674: where a PoC lives in the GitOps repo — one file, and the folder of the folder-per-PoC model
/// only below a deploy_root that is not the root.</summary>
public sealed class PocTargetConfigPathTests
{
    [Theory]
    [InlineData("deploy", "deploy/shop.yaml", "deploy/shop")]
    [InlineData("deploy/", "deploy/shop.yaml", "deploy/shop")]
    [InlineData(" pocs/live ", "pocs/live/shop.yaml", "pocs/live/shop")]
    [InlineData("", "shop.yaml", null)]
    [InlineData(null, "shop.yaml", null)]
    public void DeployFile_AndLegacyDeployFolder_FollowDeployRoot(string? root, string file, string? legacy)
    {
        var target = new PocTargetConfig { DeployRoot = root! };

        (target.DeployFile("shop"), target.LegacyDeployFolder("shop")).Should().Be((file, legacy));
    }

    [Fact]
    public void PocDeployPaths_Of_TakesBothFromTheTarget() =>
        PocDeployPaths.Of(new PocTargetConfig { DeployRoot = "deploy" }, "shop").Should().Be(new PocDeployPaths("shop", "deploy/shop.yaml", "deploy/shop"));
}
