using AgentSmith.Application.Services.Configuration;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Build;

/// <summary>2026-11-23-933dd: the pinned Trivy image and the wall-time finding. 2026-12-01-ebf3b: the build's timings
/// are fixed (PocBuildDefaults), so only the scan, rollout and run budget keys move the sum.</summary>
public sealed class PocBuildWallTimeTests
{
    [Fact]
    public void Problems_ATagOnlyTrivyImage_IsRefusedNamingTheKey() =>
        new PocScanConfig { TrivyImage = "aquasec/trivy:0.58.1" }.Problems().Should().ContainSingle()
            .Which.Should().Contain(PocScanConfig.TrivyImageKey).And.Contain("by digest");

    [Fact]
    public void WallTime_TheDefaults_Pass() =>
        PocBuildWallTime.Findings(new AgentSmithConfig { Pocs = PocsConfigTests.Sound() })
            .Should().BeEmpty("2026-11-23-c81ec: 23 x 60 + 300 + 600 + 120 = 2400 < 2700");

    [Fact]
    public void WallTime_ARolloutDeadlineOf900_IsBlockingNamingTheFixedBuildTimeTheSumAndThePocBudget()
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Rollout.DeadlineSeconds = 900;

        var finding = PocBuildWallTime.Findings(new AgentSmithConfig { Pocs = pocs }).Should().ContainSingle().Subject;

        finding.IsBlocking.Should().BeTrue();
        finding.Reason.Should().Contain("23 min = 1380 s").And.Contain("is 2700 s").And.Contain("pocs.rollout.deadline_seconds (900 s)")
            .And.Contain("raise pocs.run_wall_time_seconds (2700 s)");
    }

    [Fact]
    public void WallTime_TheOrchestratorCeiling_NoLongerBindsAPocTarget() =>
        PocBuildWallTime.Findings(new AgentSmithConfig { Pocs = PocsConfigTests.Sound(), Orchestrator = new() { MaxRunWallTimeSeconds = 600 } })
            .Should().BeEmpty("a PoC run is held to pocs.run_wall_time_seconds");

    [Fact]
    public void PipelineName_IsNamedPerTarget() => PocBuildDefaults.PipelineName("main").Should().Be("poc-build-main");
}
