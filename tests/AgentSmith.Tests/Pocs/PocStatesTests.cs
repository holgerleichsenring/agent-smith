using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-11-23-933da: the one definition of a live PoC — a blocked one counts toward the per-person limit until
/// c81ee's removal sets it deleted.</summary>
public sealed class PocStatesTests
{
    [Fact]
    public void IsLive_EveryStateButRefusedAndDeleted()
    {
        PocStates.All.Where(PocStates.IsLive).Should().Equal(
            PocStates.Importing, PocStates.Blocked, PocStates.Ready, PocStates.Failed, PocStates.Stopped);
        PocStates.IsLive(PocStates.Refused).Should().BeFalse();
        PocStates.IsLive(PocStates.Deleted).Should().BeFalse();
    }

    [Fact]
    public void PocActs_All_NamesTheThirteenActs() =>
        PocActs.All.Should().HaveCount(13).And.OnlyHaveUniqueItems().And.Contain(PocActs.RolledBack).And.Contain(PocActs.Transferred) // 2026-12-01-bfd2a
            .And.Contain(PocActs.OwnerChanged); // 2026-12-01-9351b

    // 2026-12-01-b518b: an import that failed before deploying reads failed; nothing else changes what is shown.
    [Fact]
    public void Shown_IsFailedOnlyForAnImportWithoutRevisionWhoseLastRunFailed()
    {
        var at = DateTimeOffset.UnixEpoch;
        var failed = new PocLastRun("r", "poc-deploy", "failed", at);
        var cancelled = failed with { Status = "cancelled" };

        PocStates.Shown(PocStates.Importing, null, failed).Should().Be(PocStates.Failed);
        PocStates.Shown(PocStates.Importing, null, cancelled).Should().Be(PocStates.Failed);
        PocStates.Shown(PocStates.Importing, null, failed with { FinishedAt = null }).Should().Be(PocStates.Importing, "still under way");
        PocStates.Shown(PocStates.Importing, null, failed with { Status = "success" }).Should().Be(PocStates.Importing);
        PocStates.Shown(PocStates.Importing, null, null).Should().Be(PocStates.Importing);
        PocStates.Shown(PocStates.Importing, 1, failed).Should().Be(PocStates.Importing, "something was deployed");
        PocStates.Shown(PocStates.Blocked, null, failed).Should().Be(PocStates.Blocked);
        PocStates.Shown(PocStates.Ready, 1, failed).Should().Be(PocStates.Ready);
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
