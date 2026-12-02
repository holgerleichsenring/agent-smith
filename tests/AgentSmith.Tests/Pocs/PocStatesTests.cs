using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-11-23-933da: the one definition of a live PoC — 2026-12-02-765fb: every state but refused, an undeployed one
/// too; a deleted PoC has no row.</summary>
public sealed class PocStatesTests
{
    [Fact]
    public void IsLive_EveryStateButRefused()
    {
        PocStates.All.Where(PocStates.IsLive).Should().Equal(
            PocStates.Importing, PocStates.Blocked, PocStates.Ready, PocStates.Failed, PocStates.Stopped, PocStates.Undeployed);
        PocStates.IsLive(PocStates.Refused).Should().BeFalse();
        PocStates.All.Should().NotContain("deleted");
    }

    [Fact]
    public void PocActs_All_NamesTheThirteenActs() =>
        PocActs.All.Should().HaveCount(13).And.OnlyHaveUniqueItems().And.Contain(PocActs.RolledBack).And.Contain(PocActs.Transferred) // 2026-12-01-bfd2a
            .And.Contain(PocActs.OwnerChanged); // 2026-12-01-9351b

    // 2026-12-01-b518b: an import whose last run failed reads failed. 2026-12-02-d5ff: also once the GitOps commit put a
    // revision on the row — the header reads the same last run the story does.
    [Fact]
    public void Shown_IsFailedForAnImportWhoseLastRunFailed()
    {
        var at = DateTimeOffset.UnixEpoch;
        var failed = new PocLastRun("r", "poc-deploy", "failed", at);
        var cancelled = failed with { Status = "cancelled" };

        PocStates.Shown(PocStates.Importing, failed).Should().Be(PocStates.Failed);
        PocStates.Shown(PocStates.Importing, cancelled).Should().Be(PocStates.Failed);
        PocStates.Shown(PocStates.Importing, failed with { FinishedAt = null }).Should().Be(PocStates.Importing, "still under way");
        PocStates.Shown(PocStates.Importing, failed with { Status = "success" }).Should().Be(PocStates.Importing);
        PocStates.Shown(PocStates.Importing, null).Should().Be(PocStates.Importing);
        PocStates.Shown(PocStates.Blocked, failed).Should().Be(PocStates.Blocked);
        PocStates.Shown(PocStates.Ready, failed).Should().Be(PocStates.Ready);
    }

    // 2026-12-02-d5ff: a ready PoC whose running revision Argo CD did not follow reads 'deployed' until its address answered.
    [Theory]
    [InlineData(PocRolloutStates.Unfollowed, null, PocStates.Deployed)]
    [InlineData(PocRolloutStates.Refused, null, PocStates.Deployed)]
    [InlineData(PocRolloutStates.Refused, "http://todo.poc.example.internal", PocStates.Ready)]
    [InlineData(PocRolloutStates.Healthy, null, PocStates.Ready)]
    [InlineData(null, null, PocStates.Ready)]
    public void Shown_ReadyButNotFollowed_IsDeployedUntilTheAddressAnswered(string? rollout, string? liveUrl, string shown) =>
        PocStates.Shown(PocStates.Ready, null, new PocRunningRollout(rollout, liveUrl)).Should().Be(shown);

    [Fact]
    public void Shown_AStoppedPocThatWasNotFollowed_StaysStopped() =>
        PocStates.Shown(PocStates.Stopped, null, new PocRunningRollout(PocRolloutStates.Unfollowed, null)).Should().Be(PocStates.Stopped);

    [Fact]
    public void UrlOf_PrefersTheAddressThatAnswered()
    {
        PocRunningRollout.UrlOf("todo.poc.example.internal", new PocRunningRollout(PocRolloutStates.Unfollowed, "http://todo.poc.example.internal"))
            .Should().Be("http://todo.poc.example.internal");
        PocRunningRollout.UrlOf("todo.poc.example.internal", null).Should().Be("https://todo.poc.example.internal");
        PocRunningRollout.UrlOf(null, null).Should().BeNull();
    }

    [Fact]
    public void HasFailed_FailedAndCancelled_NotSuccessShortfallOrUnfinished()
    {
        var run = new PocLastRun("r", "poc-deploy", "failed", DateTimeOffset.UnixEpoch);

        run.HasFailed.Should().BeTrue();
        (run with { Status = "cancelled" }).HasFailed.Should().BeTrue();
        (run with { Status = "success" }).HasFailed.Should().BeFalse();
        (run with { Status = "shortfall" }).HasFailed.Should().BeFalse();
        (run with { Status = "queued", FinishedAt = null }).HasFailed.Should().BeFalse();
    }
}
