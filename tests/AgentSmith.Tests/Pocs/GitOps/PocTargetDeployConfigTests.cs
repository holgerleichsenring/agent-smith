using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: the shared-repo rule and pocs.gitops attached to the pocs block; 2026-12-01-ebf3c: the gateway
/// rule (the ingress, auth, network, quota and container rules are retired with their keys).</summary>
public sealed class PocTargetDeployConfigTests
{
    private static PocsConfig Sound() => PocsConfigTests.Sound();

    // 2026-11-30-c7d6: the cluster may own routing and the rollout. 2026-12-01-ebf3c: the gateway is optional too.
    [Fact]
    public void Problems_EnabledWithoutGatewayOrArgo_HasNoProblemForThem()
    {
        var pocs = Sound();
        pocs.Targets[0].Gateway = new PocGatewayConfig();
        pocs.Targets[0].Argo = null;

        pocs.Problems().Should().BeEmpty();
    }

    [Theory]
    [InlineData("gw.example", "gateway-system", null)]
    [InlineData("Gateway", "gateway-system", "gateway.name of target 'main' is 'Gateway'")]
    [InlineData("gw", "gateway.system", "gateway.namespace of target 'main' is 'gateway.system'")]
    [InlineData("gw", "", "gateway.namespace of target 'main' is empty while")]
    [InlineData("", "gateway-system", "gateway.name of target 'main' is empty while")]
    public void Problems_TheGateway_IsADnsSubdomainInADnsLabel_SetTogether(string name, string ns, string? problem)
    {
        var pocs = Sound();
        pocs.Targets[0].Gateway = new PocGatewayConfig { Name = name, Namespace = ns };

        if (problem is null) pocs.Problems().Should().BeEmpty();
        else pocs.Problems().Should().ContainSingle().Which.Should().Contain(problem);
    }

    [Fact]
    public void SharedRepo_ADeployRootEqualToAnotherTargetsRoot_IsABlockingFindingNamingBoth()
    {
        var pocs = Sound();
        pocs.Targets.Add(Second(t => t.DeployRoot = "pocs"));

        pocs.Problems().Should().Contain(p => p.Contains("deploy_root of target 'second'") && p.Contains("root of target 'main'"));
    }

    [Fact]
    public void SharedRepo_TwoTargetsSharingATemplatePath_IsABlockingFindingNamingBoth()
    {
        var pocs = Sound();
        pocs.Targets.Add(Second(t => t.TemplatePath = "poc-template"));

        pocs.Problems().Should().ContainSingle(p => p.Contains("template_path of targets 'main' and 'second'"));
    }

    // 2026-12-01-ebf3a: each folder is compared on its own repo.
    [Fact]
    public void SharedRepo_TwoTargetsOnOneGitOpsRepoWithOtherSourceRepos_MayShareARootName()
    {
        var pocs = Sound();
        pocs.Targets[0].GitopsRepo = "gl/ops";
        pocs.Targets.Add(Second(t => (t.SourceRepo, t.GitopsRepo, t.Root) = ("gh/other-src", "gl/ops", "pocs")));

        pocs.Problems().Should().NotContain(p => p.Contains("shared repo"));
    }

    [Fact]
    public void SharedRepo_AnEqualDeployRootOnOneGitOpsRepo_IsRefusedNamingThatRepo()
    {
        var pocs = Sound();
        pocs.Targets[0].GitopsRepo = "gl/ops";
        pocs.Targets.Add(Second(t => (t.SourceRepo, t.GitopsRepo, t.DeployRoot) = ("gh/other-src", "gl/ops", "deploy")));

        pocs.Problems().Should().ContainSingle(p => p.Contains("deploy_root of target 'main'") && p.Contains("shared GitOps repo 'gl/ops'"));
    }

    [Fact]
    public void Gitops_AbsentReadsTheDefaults_AndZeroAttemptsIsRefused()
    {
        var pocs = Sound();
        (pocs.Gitops.CommitAttempts, pocs.Gitops.MaxFolderFiles).Should().Be((3, 500));

        pocs.Gitops.CommitAttempts = 0;

        pocs.Problems().Should().ContainSingle().Which.Should().Contain("pocs.gitops.commit_attempts");
    }

    private static PocTargetConfig Second(Action<PocTargetConfig> change)
    {
        var target = Sound().Targets[0];
        target.Name = "second";
        target.Root = "second-src";
        target.DeployRoot = "second-deploy";
        target.TemplatePath = "second-template";
        change(target);
        return target;
    }
}
