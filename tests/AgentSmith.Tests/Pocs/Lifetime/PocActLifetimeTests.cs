using AgentSmith.Application.Services.Pocs.Acts;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Tests.Pocs.Acts;
using AgentSmith.Tests.Pocs.GitOps;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Lifetime;

/// <summary>2026-11-23-c81ee: c81ed's acts started by the lifetime pass — the run re-checks its case and records the audit
/// act 'expired' with its reason, or ends green doing nothing; a start of an expired PoC is refused until it is extended.
/// 2026-12-02-765fc: the one case is Delete deployment on expiry, seen or not.</summary>
public sealed class PocActLifetimeTests
{
    private readonly PocActRig _rig = new();

    private DateTimeOffset Now => _rig.Commit.Clock.Now;

    /// <summary>A row created 100 days ago on a 90-day target: expired ten days ago.</summary>
    private PocLifetimeFacts Expired(long? expiresAt = null, int createdDaysAgo = 100) => new(Now.AddDays(-createdDaysAgo), expiresAt, null, 0);

    private void Subject(string state, int replicas, int? revision, PocLifetimeFacts facts) =>
        _rig.Lifetimes.Subjects.Add(new PocLifetimeSubject(7, "shop", "main", state, replicas, revision, facts, "act-0"));

    [Fact]
    public async Task Expiry_DeletesTheDeployment_AndRecordsExpiredSayingThePocStays()
    {
        await _rig.DeployAsync();
        Subject(PocStates.Ready, 1, 2, Expired());

        var (act, commit, pipeline) = await _rig.RunAsync(PipelinePresets.PocDeleteName, runId: "expiry", lifetimeCase: PocLifetimeCases.Expiry);

        act.IsSuccess.Should().BeTrue(act.Message);
        commit!.IsSuccess.Should().BeTrue(commit.Message);
        (pipeline.Get<string>(ContextKeys.PocAct), pipeline.Get<bool>(ContextKeys.PocRolloutAbsent)).Should().Be((PocActKinds.Delete, true));
        _rig.Commit.Acted.Last().Should().Match<PocActedEvent>(e => e.Act == PocActKinds.Delete && e.AuditAct == PocActs.Expired
            && e.Reason == "deployment deleted on expiry, reminder not seen; the PoC stays" && e.RunId == "expiry");
    }

    [Fact]
    public async Task Expiry_OfAPocExtendedMeanwhile_EndsGreenDoingNothing()
    {
        await _rig.DeployAsync();
        Subject(PocStates.Ready, 1, 2, Expired(expiresAt: Now.AddDays(80).UtcTicks));

        var (act, commit, _) = await _rig.RunAsync(PipelinePresets.PocDeleteName, lifetimeCase: PocLifetimeCases.Expiry);

        act.Message.Should().Contain("is no longer expired");
        commit!.Message.Should().StartWith("Nothing to commit");
        _rig.Commit.Acted.Should().BeEmpty();
    }

    [Fact]
    public async Task Expiry_OfAPocWhoseDeploymentIsGoneAlready_EndsGreenDoingNothing()
    {
        Subject(PocStates.Undeployed, 1, null, Expired());

        var (act, commit, _) = await _rig.RunAsync(PipelinePresets.PocDeleteName, lifetimeCase: PocLifetimeCases.Expiry);

        act.IsSuccess.Should().BeTrue();
        act.Message.Should().Contain("is not deployed").And.Contain("nothing is done");
        commit!.Message.Should().StartWith("Nothing to commit");
        _rig.Commit.Acted.Should().BeEmpty();
    }

    [Fact]
    public async Task Start_OfAnExpiredStoppedPoc_IsRefusedNamingTheDateAndExtend_AfterAnExtensionItPasses()
    {
        await _rig.DeployAsync();
        await _rig.RunAsync(PipelinePresets.PocStopName, runId: "owner-stop");
        _rig.Acts.State = PocStates.Stopped;
        _rig.Acts.Lifetime = Expired();

        var (refused, _, _) = await _rig.RunAsync(PipelinePresets.PocStartName, runId: "start-1");
        _rig.Acts.Lifetime = Expired(expiresAt: Now.AddDays(90).UtcTicks);
        var (passed, _, _) = await _rig.RunAsync(PipelinePresets.PocStartName, runId: "start-2");

        refused.IsSuccess.Should().BeFalse();
        refused.Message.Should().Contain($"expired on {Now.AddDays(-10):yyyy-MM-dd}").And.Contain("extend it first");
        passed.IsSuccess.Should().BeTrue(passed.Message);
    }

    [Fact]
    public void Plan_StopNeedsReadyOrFailed_DeleteNeedsADeployment()
    {
        var plan = new PocActPlan();

        plan.WhyNot(PocActKinds.Stop, PocActPlanTests.Row(PocStates.Stopped, 0)).Should().Contain("stop needs it ready or failed");
        plan.WhyNot(PocActKinds.Start, PocActPlanTests.Row(PocStates.Stopped, 0) with { ExpiredOn = Now }).Should().Contain("extend it first");
        plan.WhyNot(PocActKinds.Delete, PocActPlanTests.Row(PocStates.Blocked, 1) with { Revision = null, ImageDigest = null })
            .Should().Contain("no deployment to delete");
    }
}
