using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Runs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Revisions;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-12-01-7adeb: which revision a retry may start again — the latest, neither refused nor blocked, whose
/// poc-deploy run is the PoC's last and failed, with its upload kept unless it was committed already.</summary>
public sealed class PocRetryRuleTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void WhyNot_TheLatestValidatedRevisionWhoseDeployFailed_IsRetried()
    {
        PocRetryRule.WhyNot(Row(), 1, "run-1", Failed(), uploadKept: true).Should().BeNull();
    }

    [Fact]
    public void WhyNot_ACommittedRevision_NeedsNoUpload()
    {
        PocRetryRule.WhyNot(Row(commit: "22a3e7b"), 1, "run-1", Failed(), uploadKept: false).Should().BeNull();
    }

    [Theory]
    [InlineData("older", "older than r2")]
    [InlineData("refused", "was refused")]
    [InlineData("blocked", "blocked by the scan")]
    [InlineData("other-run", "is not the poc-deploy run")]
    [InlineData("other-pipeline", "is not the poc-deploy run")]
    [InlineData("live", "did not fail")]
    [InlineData("success", "did not fail")]
    [InlineData("purged", "upload of revision 1 is gone")]
    public void WhyNot_RefusesNamingWhy(string what, string said)
    {
        var (row, latest, lastRunId, last, kept) = what switch
        {
            "older" => (Row(), 2, "run-1", Failed(), true),
            "refused" => (Row(PocRevisionStates.Refused), 1, "run-1", Failed(), true),
            "blocked" => (Row(PocRevisionStates.Blocked), 1, "run-1", Failed(), true),
            "other-run" => (Row(), 1, "run-2", Failed() with { Id = "run-2" }, true),
            "other-pipeline" => (Row(), 1, "run-1", Failed() with { Pipeline = PipelinePresets.PocStopName }, true),
            "live" => (Row(), 1, "run-1", Failed() with { Status = RunStatuses.Running, FinishedAt = null }, true),
            "success" => (Row(), 1, "run-1", Failed() with { Status = RunStatuses.Success }, true),
            _ => (Row(), 1, "run-1", Failed(), false),
        };

        PocRetryRule.WhyNot(row, latest, lastRunId, last, kept).Should().Contain(said);
    }

    private static PocRevision Row(string state = PocRevisionStates.Validated, string? commit = null) => new()
    {
        PocId = 7, Number = 1, State = state, RunId = "run-1", CommitSha = commit, UploadSession = "s", UploadId = "u", Actor = "ann",
    };

    private static PocLastRun Failed() => new("run-1", PipelinePresets.PocDeployName, RunStatuses.Failed, At);
}
