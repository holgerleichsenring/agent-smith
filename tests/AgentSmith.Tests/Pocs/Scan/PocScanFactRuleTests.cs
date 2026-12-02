using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Revisions;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Scan;

/// <summary>2026-12-02-765fe: each scan stage of a revision is told from what is recorded — the verdicts, the block stage,
/// the lifted ids and its step in the revision's run — never guessed: passed, blocked, overruled, running, failed, no
/// report and not run, with when and how long and the counts.</summary>
public sealed class PocScanFactRuleTests
{
    private static readonly PocScanFinding Finding = new("osv:1", PocScanFindingKinds.Vulnerability, "osv", "a.txt", 1, "A finding", "why", null, "fix", []);
    private static readonly string Clean = new PocScanVerdict([], [Finding with { Id = "n1", Kind = PocScanFindingKinds.Note }]).ToJson();
    private static readonly string Blocking = new PocScanVerdict([Finding], []).ToJson();
    private readonly PocScanFactRule _rule = new();

    private static PocRevision Row(string state = PocRevisionStates.Validated, string? code = null, string? image = null,
        string? blockedAt = null, string? digest = null, string? lifted = null) => new()
    {
        PocId = 1, Number = 2, State = state, VerdictJson = code, ImageVerdictJson = image, BlockedStage = blockedAt, Digest = digest,
        OverruledIdsJson = lifted, RunId = "run-1",
    };

    [Fact]
    public void Of_BuiltWithBothVerdicts_PassesBoth_WithTimeAndCounts()
    {
        var row = Row(PocRevisionStates.Built, Clean, Clean, digest: "sha256:aa");
        (row.CodeScannedAtTicks, row.CodeScanMs, row.ImageScannedAtTicks) = (new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero).UtcTicks, 4_600, 1);

        var facts = _rule.Of(row, null, null);

        facts.Code.Should().Be(new PocScanFact(PocScanStatuses.Passed, new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero), 5, 0, 1, 0));
        (facts.Image.Status, facts.Image.Notes, facts.Image.Seconds).Should().Be((PocScanStatuses.Passed, 1, null));
    }

    [Fact]
    public void Of_BlockedAtTheCodeScan_TheImageScanDidNotRun()
    {
        var facts = _rule.Of(Row(PocRevisionStates.Blocked, Blocking, blockedAt: PocScanStages.Code), new PocScanStep("failed", true), null);

        (facts.Code.Status, facts.Code.Blocks).Should().Be((PocScanStatuses.Blocked, 1));
        facts.Image.Status.Should().Be(PocScanStatuses.NotRun);
    }

    [Fact]
    public void Of_BlockedAtTheImageScan_CodePassed()
    {
        var facts = _rule.Of(Row(PocRevisionStates.Blocked, Clean, Blocking, PocScanStages.Image), null, new PocScanStep("failed", true));

        (facts.Code.Status, facts.Image.Status, facts.Image.Blocks).Should().Be((PocScanStatuses.Passed, PocScanStatuses.Blocked, 1));
    }

    [Fact]
    public void Of_LiftedIds_AreOverruled_PerStage_WithTheCount()
    {
        var lifted = PocOverruledIds.Empty.Append(PocScanStages.Image, ["osv:1", "osv:2"]).ToJson();

        var facts = _rule.Of(Row(PocRevisionStates.Built, Clean, Clean, digest: "sha256:aa", lifted: lifted), null, null);

        (facts.Code.Status, facts.Image.Status, facts.Image.Lifted).Should().Be((PocScanStatuses.Passed, PocScanStatuses.Overruled, 2));
    }

    [Fact]
    public void Of_LiftedIds_ButBlockedAgainOrRescanning_AreBlockedOrRunning_NotOverruled()
    {
        var lifted = PocOverruledIds.Empty.Append(PocScanStages.Image, ["osv:1"]).Append(PocScanStages.Code, ["osv:2"]).ToJson();

        _rule.Of(Row(PocRevisionStates.Blocked, Clean, Blocking, PocScanStages.Image, lifted: lifted), null, null).Image.Status
            .Should().Be(PocScanStatuses.Blocked, "a new finding after the overrule blocks it again");
        _rule.Of(Row(PocRevisionStates.Blocked, Clean, Blocking, PocScanStages.Image, lifted: lifted), null, new PocScanStep("running", false))
            .Image.Status.Should().Be(PocScanStatuses.Running, "the overrule's rebuild is under way");
        _rule.Of(Row(PocRevisionStates.Blocked, Blocking, blockedAt: PocScanStages.Code, lifted: lifted), new PocScanStep("running", false), null)
            .Code.Status.Should().Be(PocScanStatuses.Running);
    }

    [Fact]
    public void Of_BuiltWithoutAnImageReport_SaysNoReport()
    {
        _rule.Of(Row(PocRevisionStates.Built, Clean, null, digest: "sha256:aa"), null, null).Image.Status.Should().Be(PocScanStatuses.NoReport);
    }

    [Fact]
    public void Of_StepsOfTheRun_RunningWhileItRuns_FailedOnceItEndedWithTheStepRunning()
    {
        _rule.Of(Row(), new PocScanStep("running", false), null).Code.Status.Should().Be(PocScanStatuses.Running);
        _rule.Of(Row(), new PocScanStep("running", true), null).Code.Status.Should().Be(PocScanStatuses.Failed);
        _rule.Of(Row(code: Clean), null, new PocScanStep("running", false)).Image.Status.Should().Be(PocScanStatuses.Running);
        _rule.Of(Row(code: Clean), null, new PocScanStep("failed", true)).Image.Status
            .Should().Be(PocScanStatuses.NotRun, "a build that failed before an image existed never ran the scan");
        _rule.Of(Row(), null, null).Code.Status.Should().Be(PocScanStatuses.NotRun);
    }
}
