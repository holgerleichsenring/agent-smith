using AgentSmith.Application.Services.Pocs.Lifetime;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Runs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Lifetime;

/// <summary>2026-11-23-c81ee: what the lifetime pass does for one PoC, decided in memory. 2026-12-02-765fc: an expired PoC
/// with a deployment gets its deployment deleted, seen or not; nothing else is ever due.</summary>
public sealed class PocLifetimePlanTests
{
    private static readonly DateTimeOffset Created = PocLifetimeTests.Created;
    private static readonly DateTimeOffset Expiry = Created.AddDays(90);
    private static readonly PocTargetConfig Target = new() { Name = "main", LifetimeDays = 90, ReminderDays = [14, 7, 1] };
    private readonly PocLifetimePlan _plan = new();

    internal static PocLifetimeSubject Subject(
        string state = PocStates.Ready, int replicas = 1, int? revision = 1, DateTimeOffset? seen = null, long? expiresAt = null) =>
        new(7, "shop", "main", state, replicas, revision, new PocLifetimeFacts(Created, expiresAt, seen?.UtcTicks, 0), "run-1");

    private string? Case(PocLifetimeSubject poc, DateTimeOffset now) => _plan.CaseOf(poc, new PocLifetime().Of(poc.Lifetime, Target, now));

    [Fact]
    public void CaseOf_ExpiredWithADeployment_DeletesTheDeployment_SeenOrNot()
    {
        Case(Subject(seen: Expiry.AddDays(-1)), Expiry.AddHours(1)).Should().Be(PocLifetimeCases.Expiry);
        Case(Subject(), Expiry.AddHours(1)).Should().Be(PocLifetimeCases.Expiry);
        Case(Subject(PocStates.Stopped, 0), Expiry.AddHours(1)).Should().Be(PocLifetimeCases.Expiry);
    }

    [Fact]
    public void CaseOf_NotExpired_Nothing()
    {
        Case(Subject(), Expiry.AddDays(-1)).Should().BeNull();
        Case(Subject(expiresAt: Expiry.AddDays(90).UtcTicks), Expiry.AddDays(40)).Should().BeNull("extended");
    }

    [Fact]
    public void CaseOf_WithoutADeployment_Nothing_EvenExpired()
    {
        Case(Subject(PocStates.Undeployed, revision: null), Expiry.AddDays(10)).Should().BeNull();
        Case(Subject(PocStates.Blocked, revision: null), Expiry.AddDays(10)).Should().BeNull("only Delete PoC removes it");
        Case(Subject(PocStates.Importing, revision: null), Expiry.AddDays(200)).Should().BeNull();
    }

    [Fact]
    public void Skips_ALiveRun_AFailedDeleteOfTwoHours_NotOneOf25Hours_NorAFailedStopOrDeploy()
    {
        var now = Expiry.AddDays(1);
        PocLastRun Failed(string pipeline, double hours) => new("run-1", pipeline, RunStatuses.Failed, now.AddHours(-hours));

        _plan.Skips(null, true, now).Should().BeTrue();
        _plan.Skips(Failed(PipelinePresets.PocDeleteName, 2), false, now).Should().BeTrue();
        _plan.Skips(Failed(PipelinePresets.PocDeleteName, 25), false, now).Should().BeFalse();
        _plan.Skips(Failed(PipelinePresets.PocStopName, 2), false, now).Should().BeFalse("an owner's failed stop never holds back the expiry");
        _plan.Skips(Failed(PipelinePresets.PocDeployName, 2), false, now).Should().BeFalse();
        _plan.Skips(null, false, now).Should().BeFalse();
    }

    [Fact]
    public void Reasons_SayTheDeploymentGoes_AndWhetherTheReminderWasSeen()
    {
        var reasons = new PocLifetimeReasons();

        reasons.Of(PocLifetimeCases.Expiry, true).Should().Be(
            new PocAuditAct(PocActs.Expired, "deployment deleted on expiry, reminder seen; the PoC stays"));
        reasons.Of(PocLifetimeCases.Expiry, false).Reason.Should().Contain("reminder not seen");
    }
}
