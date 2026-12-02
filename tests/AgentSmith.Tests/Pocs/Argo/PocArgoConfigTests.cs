using AgentSmith.Application.Services.Configuration;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Argo;

/// <summary>2026-11-23-c81ec: the argo and rollout blocks' values, the PoC run budget, and the shared-Argo finding.</summary>
public sealed class PocArgoConfigTests
{
    [Fact]
    public void Sound_HasNoProblems() => PocsConfigTests.Sound().Problems().Should().BeEmpty();

    [Fact]
    public void Problems_AnEnabledTargetWithoutArgo_HasNoProblem()
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Targets[0].Argo = null;

        pocs.Problems().Should().BeEmpty("2026-11-30-c7d6: argo is optional; without it no rollout is followed");
    }

    // 2026-12-02-d5ff: Argo CD is optional — an empty block and a url without a token are no problem, only not connected.
    [Fact]
    public void Problems_AnEmptyBlockOrAMissingToken_IsNoProblem_ButNotConnected()
    {
        var argo = new PocArgoConfig();

        argo.Problems("main").Should().BeEmpty();
        argo.IsConnected.Should().BeFalse();
        argo.Url = "https://argocd.example.internal";
        argo.Problems("main").Should().BeEmpty("a token may come later");
        argo.IsConnected.Should().BeFalse();
        argo.TokenSecret = "poc_argo_token";
        argo.Problems("main").Should().BeEmpty("2026-12-01-f674: the project is optional, the ApplicationSet keys are retired");
        argo.IsConnected.Should().BeTrue();
    }

    [Fact]
    public void Problems_ATokenWithoutUrl_NamesTheUrl()
    {
        var argo = new PocArgoConfig { TokenSecret = "poc_argo_token" };

        argo.Problems("main").Should().ContainSingle().Which.Should().Contain(".url of target");
    }

    // 2026-11-30-4b84d, reversed in part by 2026-12-01-f674 (operator): http to any host is accepted.
    [Theory]
    [InlineData("http://argocd-server.argocd.svc")]
    [InlineData("http://argocd.test.example.internal")]
    public void Problems_AnHttpUrl_HasNoUrlProblem(string url)
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Targets[0].Argo!.Url = url;

        pocs.Problems().Should().BeEmpty();
    }

    [Theory]
    [InlineData("url", "ftp://argocd.example.internal", "an absolute http or https URL")]
    [InlineData("url", "argocd.example.internal", "an absolute http or https URL")]
    [InlineData("token_warn_days", "-1", "two weeks leaves time")]
    public void Problems_ABadArgoValue_NamesKeyValueAndReason(string key, string value, string reason)
    {
        var argo = PocsConfigTests.SoundArgo();
        if (key == "url") argo.Url = value;
        else argo.TokenWarnDays = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

        argo.Problems("main").Should().ContainSingle().Which.Should().Contain($"pocs.targets[].argo.{key} of target 'main'").And.Contain(reason);
    }

    [Fact]
    public void Problems_RolloutAndBudget_NameValueAndKey()
    {
        var pocs = PocsConfigTests.Sound();
        (pocs.Rollout.PollSeconds, pocs.Rollout.DeadlineSeconds, pocs.Rollout.EndMarginSeconds, pocs.Rollout.CommitAllowanceSeconds) = (0, 30, 10, -1);
        pocs.RunWallTimeSeconds = 10;

        pocs.Problems().Should().HaveCount(5).And.Contain(p => p.Contains("pocs.rollout.poll_seconds is 0"))
            .And.Contain(p => p.Contains("pocs.rollout.deadline_seconds is 30")).And.Contain(p => p.Contains("30 s kill grace"))
            .And.Contain(p => p.Contains("pocs.rollout.commit_allowance_seconds is -1")).And.Contain(p => p.Contains("pocs.run_wall_time_seconds is 10"));
    }

    // 2026-12-01-f674: nothing keeps two targets' Applications poc-<name> apart on one Argo CD any more.
    [Fact]
    public void Problems_TwoTargetsOnOneArgo_AreBlockingNamingBoth()
    {
        var pocs = PocsConfigTests.Sound();
        var second = PocsConfigTests.Sound().Targets[0];
        (second.Name, second.SourceRepo) = ("second", "gh/poc-src-2");
        second.Argo!.Url = "https://ARGOCD.poc.example.internal/";
        pocs.Targets.Add(second);

        var finding = PocsConfigValidator.Findings(new AgentSmithConfig { Pocs = pocs }).Should().ContainSingle().Subject;

        finding.IsBlocking.Should().BeTrue();
        finding.Reason.Should().Contain("targets 'main' and 'second'").And.Contain("pocs.targets[].argo.url").And.Contain("unique only per target");
    }

    [Fact]
    public void Problems_TwoTargetsOnTwoArgos_AreFine()
    {
        var pocs = PocsConfigTests.Sound();
        var second = PocsConfigTests.Sound().Targets[0];
        (second.Name, second.SourceRepo, second.Argo!.Url) = ("second", "gh/poc-src-2", "https://argocd-2.example.internal");
        pocs.Targets.Add(second);

        pocs.Problems().Should().BeEmpty();
    }
}
