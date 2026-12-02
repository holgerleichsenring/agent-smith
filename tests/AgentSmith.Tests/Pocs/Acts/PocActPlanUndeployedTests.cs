using AgentSmith.Application.Services.Pocs.Acts;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Acts;

/// <summary>2026-12-02-765fb: the acts from an undeployed PoC — only the redeploy (a rollback with one replica), refused while
/// expired or without an address — and remove, admitted from every state.</summary>
public sealed class PocActPlanUndeployedTests
{
    private readonly PocActPlan _plan = new();

    private static readonly PocActRevision Deployed = new(1, PocActPlanTests.Older, "abc", PocRolloutStates.Healthy);

    private static PocActSubject Undeployed(int replicas = 0, int? revision = null) =>
        PocActPlanTests.Row(PocStates.Undeployed, replicas, revision, revision is null ? null : PocActPlanTests.Current);

    [Fact]
    public void Decide_RollbackFromUndeployed_RedeploysTheRevisionWithOneReplica() =>
        _plan.Decide(new PocActOrder(PocActKinds.Rollback, 1), Undeployed(), Deployed, 256).Desired
            .Should().Be(new PocDesiredState(1, 1, PocActPlanTests.Older, "/health"));

    [Fact]
    public void Decide_RollbackFromUndeployed_ToTheRevisionAFailedRedeployLeft_IsAdmitted() =>
        _plan.Decide(new PocActOrder(PocActKinds.Rollback, 1), Undeployed(revision: 1), Deployed, 256).Refusal.Should().BeNull();

    [Fact]
    public void Decide_RollbackFromUndeployed_WhileExpired_IsRefusedUntilExtended()
    {
        var expired = Undeployed() with { ExpiredOn = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero) };

        _plan.Decide(new PocActOrder(PocActKinds.Rollback, 1), expired, Deployed, 256).Refusal
            .Should().Contain("expired on 2026-11-30").And.Contain("extend it first");
    }

    [Fact]
    public void Decide_RollbackFromUndeployed_WithoutAnAddress_IsRefused() =>
        _plan.Decide(new PocActOrder(PocActKinds.Rollback, 1), Undeployed() with { HoldsAddress = false }, Deployed, 256).Refusal
            .Should().Contain("change the address first");

    [Theory]
    [InlineData(PocActKinds.Stop)]
    [InlineData(PocActKinds.Start)]
    [InlineData(PocActKinds.Apply)]
    [InlineData(PocActKinds.Delete)]
    public void WhyNot_FromUndeployed_RefusesEveryActButTheRedeploy(string act) =>
        _plan.WhyNot(act, Undeployed()).Should().Match(why => why.Contains("not deployed") || why.Contains("no deployment to delete"));

    [Fact]
    public void WhyNot_DeleteFromUndeployed_AfterAFailedRedeployCommittedARevision_IsAdmitted() =>
        _plan.WhyNot(PocActKinds.Delete, Undeployed(revision: 1)).Should().BeNull();

    [Theory]
    [InlineData(PocStates.Importing)]
    [InlineData(PocStates.Refused)]
    [InlineData(PocStates.Blocked)]
    [InlineData(PocStates.Ready)]
    [InlineData(PocStates.Failed)]
    [InlineData(PocStates.Stopped)]
    [InlineData(PocStates.Undeployed)]
    public void Decide_Remove_WantsTheAbsence_FromEveryState(string state) =>
        _plan.Decide(new PocActOrder(PocActKinds.Remove), PocActPlanTests.Row(state), null, 256).Absent.Should().BeTrue();
}
