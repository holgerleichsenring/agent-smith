using AgentSmith.Application.Services.Series;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Series;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Series;

/// <summary>2026-11-17-0207d: the series check starts once every ticket landed, records each criterion (an unrecorded
/// one counts as not shown), files only failures not followed up before, reports once, and ends the series when it
/// found nothing new.</summary>
public sealed class SeriesVerifyTests
{
    private readonly InMemorySeriesRunStore _store = new();
    private readonly Mock<ISeriesRunLaunch> _launch = new();

    private static readonly SeriesCriterion[] Criteria =
        [new("SCRUM-43", "s-1", "requests persist"), new("SCRUM-44", "s-2", "expired requests are notified")];

    private SeriesProgress Progress => new(_store, _launch.Object);

    private async Task<SeriesBeat> BeatAsync(SeriesRunRecord record, bool allLanded = true)
    {
        await _store.OpenAsync(record, default);
        var facts = record.Tickets.Select(t => new SeriesTicketFact(t) { LandedAt = allLanded ? SeriesRecords.T : null, CostUsd = 10m }).ToList();
        return new SeriesBeat(record, facts, SeriesRecords.T.AddHours(4));
    }

    [Fact]
    public void VerdictTool_UnrecordedCriterion_CountsAsNotShown()
    {
        var tool = new SeriesVerdictTool(Criteria);
        tool.RecordCriterion(1, true, "dotnet test: 12 passed");

        tool.Results().Select(r => r.Passed).Should().Equal(true, false);
        tool.Results()[1].Evidence.Should().StartWith("not checked");
        tool.RecordCriterion(3, true, "x").Should().Contain("1 to 2");
    }

    // 2026-11-28-d1ffa: a criterion this environment cannot check is neither held nor failed, and says why.
    [Fact]
    public void VerdictTool_NotCheckable_IsNeitherHeldNorFailed()
    {
        var tool = new SeriesVerdictTool(Criteria);
        tool.RecordCriterion(1, true, "dotnet test: 12 passed");
        tool.RecordCriterion(2, true, "needs the database", "the disposable database connection string is not set")
            .Should().Contain("not checkable");

        var verdict = new SeriesVerdict("run-v", SeriesRecords.T, tool.Results());
        verdict.Results[1].Should().Match<SeriesCriterionResult>(r => !r.Passed && r.NotCheckable == "the disposable database connection string is not set");
        verdict.Failed.Should().BeEmpty();
        verdict.NotCheckable.Should().ContainSingle().Which.Criterion.Should().Be(Criteria[1].Cited);
    }

    [Fact]
    public void FollowUp_NotCheckableCriterion_FilesNothing()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T,
            [new(Criteria[0].Cited, false, "restore 401") { NotCheckable = "the feed still answers 401 after staging" }]);

        SeriesFollowUp.New(SeriesRecords.Running(), verdict).Should().BeEmpty();
    }

    [Fact]
    public async Task Summary_NotCheckable_ListedApart_FilesNothing()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T,
        [
            new(Criteria[0].Cited, true, "ok"),
            new(Criteria[1].Cited, false, "needs the database") { NotCheckable = "no disposable database connection string; set ConnectionStrings__Test" },
        ]);
        var beat = await BeatAsync(SeriesRecords.Running() with { State = SeriesRunStates.Verifying, VerifyRunId = "run-v", Verdicts = [verdict] });

        await Progress.MoveAsync(beat, default);

        var said = beat.Said.Single();
        said.Should().Contain("1 of 2 hold").And.NotContain("Failing:").And.NotContain("followed up before")
            .And.Contain($"- {Criteria[1].Cited}: not checkable here: no disposable database connection string; set ConnectionStrings__Test");
        _store.Records["sr-1"].State.Should().Be(SeriesRunStates.Done, "a not-checkable criterion files nothing, so the check found nothing new");
    }

    // 2026-11-28-d1ffc: the check says the outcome, the counts, the not-checkable ones, what waits and the final pull request in a
    // few lines; the failing criteria's evidence and the cost wait behind show all. A series that delivers next names its review.
    [Fact]
    public async Task Summary_IsShort_DetailsBehindAFence()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T,
        [
            new(Criteria[0].Cited, false, "dotnet test: RequestsPersist failed with a long stack trace"),
            new(Criteria[1].Cited, false, "needs the database") { NotCheckable = "no disposable database connection string" },
        ]);
        var record = SeriesRecords.Running() with
        {
            State = SeriesRunStates.Verifying, VerifyRunId = "run-v", Verdicts = [verdict], IntegrationBranch = "agent-smith/series/sr-1",
            FollowedUp = [Criteria[0].Cited], Deliveries = [new SeriesDelivery("api", "https://github.com/example/api/pull/90", "90")],
        };
        var beat = await BeatAsync(record);

        await Progress.MoveAsync(beat, default);

        var said = beat.Said.Single();
        var shown = SeriesSummaryText.Shown(said);
        shown.Should().StartWith("All 3 tickets landed. Series check on agent-smith/series/sr-1: 0 of 2 hold, 1 fail, 1 not checkable here.")
            .And.Contain($"- {Criteria[1].Cited}: not checkable here: no disposable database connection string")
            .And.Contain("- Final pull request of api: [#90](https://github.com/example/api/pull/90)")
            .And.Contain("Waiting on you: the failures were followed up before and still fail; the final pull request waits for your review.")
            .And.NotContain("long stack trace").And.NotContain("Total $");
        said.Should().Contain("````details").And.Contain("long stack trace").And.Contain("Total $30.0").And.EndWith("````");
        shown.Split('\n').Length.Should().BeLessThan(10, "the message is a few lines, not one line per finding");
    }

    [Fact]
    public async Task Summary_NothingNewOnASeriesBranch_WaitsOnTheFinalReview()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T, [new(Criteria[0].Cited, true, "ok")]);
        var beat = await BeatAsync(SeriesRecords.Running() with
        {
            State = SeriesRunStates.Verifying, VerifyRunId = "run-v", Verdicts = [verdict], IntegrationBranch = "agent-smith/series/sr-1",
        });

        await Progress.MoveAsync(beat, default);

        SeriesSummaryText.Shown(beat.Said.Single()).Should().EndWith("Waiting on you: your review of the final pull request.");
    }

    // 2026-11-30-eef1: a series without a branch that files nothing new is done with this check — its waiting question is moot,
    // so the summary never says it waits on you.
    [Fact]
    public async Task Summary_NoBranchSeriesEnds_NeverNamesItsWaitingQuestion()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T, [new(Criteria[0].Cited, true, "ok")]);
        var beat = await BeatAsync(SeriesRecords.Running() with
        {
            State = SeriesRunStates.Verifying, VerifyRunId = "run-v", Verdicts = [verdict],
            Question = SeriesQuestions.Ask("Which order?", ["a", "b"], null, SeriesRecords.T, null),
        });

        await Progress.MoveAsync(beat, default);

        SeriesSummaryText.Shown(beat.Said.Single()).Should().EndWith("Nothing waits on you.").And.NotContain("Which order?");
        _store.Records["sr-1"].Should().Match<SeriesRunRecord>(r => r.State == SeriesRunStates.Done && SeriesWaitingQuestion.Of(r) == null);
    }

    [Fact]
    public void FollowUp_OnlyFailuresNotFollowedUpBefore_OneWorkTicketNamingThem()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T, [new(Criteria[0].Cited, false, "no row"), new(Criteria[1].Cited, false, "silent")]);
        var record = SeriesRecords.Running() with { FollowedUp = [Criteria[0].Cited] };

        var fresh = SeriesFollowUp.New(record, verdict);
        var request = SeriesFollowUp.Request(record, fresh);

        fresh.Should().ContainSingle().Which.Criterion.Should().Be(Criteria[1].Cited);
        request.FollowUp!.Title.Should().Be("Series check: expired requests are notified");
        request.FollowUp.Body.Should().Contain("Found: silent");
        request.Principal.Should().Be("operator");
    }

    [Fact]
    public async Task Progress_EveryTicketLanded_StartsTheCheck()
    {
        _launch.Setup(l => l.LaunchAsync("sample", PipelinePresets.SeriesVerifyName, "sr-1", It.IsAny<CancellationToken>(), It.IsAny<string?>())).ReturnsAsync("run-v");
        var beat = await BeatAsync(SeriesRecords.Running());

        await Progress.MoveAsync(beat, default);

        _store.Records["sr-1"].Should().Match<SeriesRunRecord>(r => r.State == SeriesRunStates.Verifying && r.VerifyRunId == "run-v");
        beat.Said.Should().ContainSingle().Which.Should().Contain("series check on main runs now");
    }

    [Fact]
    public async Task Progress_VerdictWithAFollowUp_ReportsAndKeepsRunning()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T, [new(Criteria[0].Cited, true, "ok"), new(Criteria[1].Cited, false, "silent")])
        { FollowUpTicketId = "68" };
        var record = SeriesRecords.Running() with
        {
            Verdicts = [verdict], Tickets = [.. SeriesRecords.Running().Tickets, SeriesRecords.Ticket("68") with { FollowUp = true }],
        };
        var beat = await BeatAsync(record, allLanded: false);

        await Progress.MoveAsync(beat, default);

        SeriesSummaryText.Shown(beat.Said.Should().ContainSingle().Subject).Should().Contain("1 of 2 hold")
            .And.Contain("I filed SCRUM-68 for it in this series; it is running").And.EndWith("Nothing waits on you.");
        _store.Records["sr-1"].Should().Match<SeriesRunRecord>(r => r.State == SeriesRunStates.Running && r.Verdicts[0].Reported);
    }

    [Fact]
    public async Task Progress_VerdictWithNothingNew_EndsTheSeries()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T, [new(Criteria[0].Cited, true, "ok")]);
        var beat = await BeatAsync(SeriesRecords.Running() with { State = SeriesRunStates.Verifying, VerifyRunId = "run-v", Verdicts = [verdict] });

        await Progress.MoveAsync(beat, default);

        _store.Records["sr-1"].State.Should().Be(SeriesRunStates.Done);
        beat.Said.Single().Should().Contain("1 of 1 hold").And.Contain("Total $30.0, 4 h 00 min");
        SeriesSummaryText.Shown(beat.Said.Single()).Should().EndWith("Nothing waits on you.").And.NotContain("Total $30.0", "the cost is behind show all");
    }

    [Fact]
    public async Task Progress_CheckEndedWithoutVerdict_AsksTheMaster()
    {
        _launch.Setup(l => l.FinishedAsync("run-v", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var beat = await BeatAsync(SeriesRecords.Running() with { State = SeriesRunStates.Verifying, VerifyRunId = "run-v" });

        await Progress.MoveAsync(beat, default);

        beat.Reasons.Should().ContainSingle().Which.Should().Contain("check_series");
    }

    // 2026-11-19-1b72a: a verdict that arrives while the operator paused the check still ends the series.
    [Fact]
    public async Task Progress_VerdictArrivingDuringAPause_EndsTheSeries()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T, [new(Criteria[0].Cited, true, "ok")]);
        var beat = await BeatAsync(SeriesRecords.Running() with
        {
            State = SeriesRunStates.Paused, PausedFrom = SeriesRunStates.Verifying, VerifyRunId = "run-v", Verdicts = [verdict],
        });

        await Progress.MoveAsync(beat, default);

        _store.Records["sr-1"].Should().Match<SeriesRunRecord>(r => r.State == SeriesRunStates.Done && r.PausedFrom == null);
    }

    [Fact]
    public async Task CheckSeries_WhilePaused_StartsNoCheckAndKeepsThePause()
    {
        var beat = await BeatAsync(SeriesRecords.Running() with { State = SeriesRunStates.Paused, PausedFrom = SeriesRunStates.Running });

        (await Progress.CheckAsync(beat, default)).Should().Contain("paused");

        _store.Records["sr-1"].State.Should().Be(SeriesRunStates.Paused);
        _launch.VerifyNoOtherCalls();
    }

    // A pause pressed while this beat launched the check is kept; the check resumes into Verifying.
    [Fact]
    public async Task CheckSeries_PausePressedMidBeat_KeepsThePause()
    {
        _launch.Setup(l => l.LaunchAsync("sample", PipelinePresets.SeriesVerifyName, "sr-1", It.IsAny<CancellationToken>(), It.IsAny<string?>())).ReturnsAsync("run-v");
        var beat = await BeatAsync(SeriesRecords.Running());
        await _store.UpdateAsync("sr-1", r => r with { State = SeriesRunStates.Paused, PausedFrom = SeriesRunStates.Running }, default);

        await Progress.CheckAsync(beat, default);

        _store.Records["sr-1"].Should().Match<SeriesRunRecord>(r =>
            r.State == SeriesRunStates.Paused && r.PausedFrom == SeriesRunStates.Verifying && r.VerifyRunId == "run-v");
    }

    // 2026-11-24-f9c5b: a series with a branch is checked on that branch, and says so.
    [Fact]
    public async Task Progress_EveryTicketLandedOnTheSeriesBranch_ChecksThatBranch()
    {
        const string branch = "agent-smith/series/sr-1";
        _launch.Setup(l => l.LaunchAsync("sample", PipelinePresets.SeriesVerifyName, "sr-1", It.IsAny<CancellationToken>(), branch))
            .ReturnsAsync("run-v");
        var beat = await BeatAsync(SeriesRecords.Running() with { IntegrationBranch = branch });

        await Progress.MoveAsync(beat, default);

        _launch.Verify(l => l.LaunchAsync("sample", PipelinePresets.SeriesVerifyName, "sr-1", It.IsAny<CancellationToken>(), branch), Times.Once);
        beat.Said.Should().ContainSingle().Which.Should().Contain($"series check on {branch} runs now");
    }

    // 2026-11-24-f9c5e: a series with a branch is not ended by its verdict: its final pull requests merge next.
    [Fact]
    public async Task Progress_VerdictWithNothingNew_OnASeriesBranch_MovesToDelivering_AndKeepsAPause()
    {
        var verdict = new SeriesVerdict("run-v", SeriesRecords.T, [new(Criteria[0].Cited, true, "ok")]);
        var beat = await BeatAsync(SeriesRecords.Running() with
        {
            State = SeriesRunStates.Verifying, VerifyRunId = "run-v", Verdicts = [verdict], IntegrationBranch = "agent-smith/series/sr-1",
        });

        await Progress.MoveAsync(beat, default);

        _store.Records["sr-1"].Should().Match<SeriesRunRecord>(r => r.State == SeriesRunStates.Delivering && r.FinishedAt == null);
        _store.Records["sr-1"] = _store.Records["sr-1"] with
        {
            State = SeriesRunStates.Paused, PausedFrom = SeriesRunStates.Verifying, Verdicts = [verdict with { Reported = false }],
        };
        await Progress.MoveAsync(await BeatAsync(_store.Records["sr-1"]), default);
        _store.Records["sr-1"].Should().Match<SeriesRunRecord>(r => r.State == SeriesRunStates.Paused && r.PausedFrom == SeriesRunStates.Delivering);
    }
}
