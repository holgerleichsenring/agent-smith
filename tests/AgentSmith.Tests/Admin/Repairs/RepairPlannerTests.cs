using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin.Repairs;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Series;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Repairs;
using AgentSmith.Contracts.Series;
using AgentSmith.Contracts.Services;
using AgentSmith.Tests.Series;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: the repair kinds behind the planner — each previews the state it would act on, and acts only on the
/// confirmed digest; a stale digest acts on nothing and answers the new preview.
/// </summary>
public sealed class RepairPlannerTests
{
    private static readonly DateTimeOffset T = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly InMemorySeriesRunStore _series = new();
    private readonly Mock<ICapacityQueue> _queue = new();
    private readonly Mock<ICapacityQueueDrop> _drop = new();
    private readonly Mock<IRunOutcomeReader> _outcomes = new();
    private readonly Mock<IRunCancelStateReader> _cancels = new();
    private readonly Mock<IConversationTranscripts> _transcripts = new();

    private RepairPlanner Planner() => new([
        new QueueDropRepair(_queue.Object, _drop.Object, _outcomes.Object, _cancels.Object),
        new QueueRequeueRepair(_queue.Object),
        new SeriesStopRepair(_series, TimeProvider.System),
        new SeriesDeleteRepair(_series),
        new TranscriptCleanRepair(_series, _transcripts.Object, _outcomes.Object),
    ]);

    [Fact]
    public async Task Repair_AStaleDigest_ActsOnNothingAndAnswersTheNewPreview()
    {
        await OpenAsync("sr-1", SeriesRunStates.Running);
        var target = new RepairTarget(SeriesId: "sr-1");
        var first = await Planner().PreviewAsync(RepairKinds.SeriesStop, target, default);
        await _series.UpdateAsync("sr-1", r => r with { State = SeriesRunStates.Paused }, default);

        var report = await Planner().ApplyAsync(Request(RepairKinds.SeriesStop, target, first.Preview!.Digest), default);

        report.Acted.Should().BeFalse();
        report.Preview!.Digest.Should().NotBe(first.Preview.Digest);
        report.Line.Should().Contain("nothing was acted on");
        _series.Records["sr-1"].State.Should().Be(SeriesRunStates.Paused);
    }

    [Fact]
    public async Task Repair_SeriesStop_TheConfirmedDigest_StopsTheSeries()
    {
        await OpenAsync("sr-2", SeriesRunStates.Running);
        var target = new RepairTarget(SeriesId: "sr-2");
        var preview = await Planner().PreviewAsync(RepairKinds.SeriesStop, target, default);

        var report = await Planner().ApplyAsync(Request(RepairKinds.SeriesStop, target, preview.Preview!.Digest), default);

        report.Acted.Should().BeTrue();
        report.Line.Should().Contain("Stopped series sr-2").And.Contain("Acted on: series sr-2 of alpha running");
        _series.Records["sr-2"].State.Should().Be(SeriesRunStates.Stopped);
    }

    [Fact]
    public async Task Repair_QueueDrop_AnEntryWithoutStartContext_IsDroppedByThePumpsDrop()
    {
        var entry = Entry(context: null);
        _queue.Setup(q => q.FindAsync("alpha", "7", It.IsAny<CancellationToken>())).ReturnsAsync(entry);
        _outcomes.Setup(o => o.ReadAsync("run-7", It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome("queued", false, null, []));
        var target = new RepairTarget("alpha", "7");
        var preview = await Planner().PreviewAsync(RepairKinds.QueueDrop, target, default);

        var report = await Planner().ApplyAsync(Request(RepairKinds.QueueDrop, target, preview.Preview!.Digest), default);

        report.Acted.Should().BeTrue();
        _drop.Verify(d => d.DropAsync(entry, It.Is<string>(r => r.Contains("ada") && r.Contains("stuck")), It.IsAny<CancellationToken>(), null), Times.Once);
    }

    [Fact]
    public async Task Repair_QueueDrop_AnEntryWhoseRunStillQueues_NamesControlRunCancel()
    {
        _queue.Setup(q => q.FindAsync("alpha", "7", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(context: "{}"));
        _outcomes.Setup(o => o.ReadAsync("run-7", It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome("queued", false, null, []));

        var report = await Planner().PreviewAsync(RepairKinds.QueueDrop, new RepairTarget("alpha", "7"), default);

        report.Preview.Should().BeNull();
        report.Line.Should().Contain("control_run cancel");
        _drop.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Repair_QueueDrop_AnEntryWhoseRunFinished_IsDroppable()
    {
        _queue.Setup(q => q.FindAsync("alpha", "7", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(context: "{}"));
        _outcomes.Setup(o => o.ReadAsync("run-7", It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome("cancelled", true, null, []));
        _cancels.Setup(c => c.IsStartRefusedAsync("run-7", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var report = await Planner().PreviewAsync(RepairKinds.QueueDrop, new RepairTarget("alpha", "7"), default);

        report.Preview!.Changes.Should().ContainSingle().Which.Should().Contain("drop alpha/7");
    }

    [Fact]
    public async Task Repair_SeriesDelete_ARunningSeries_AsksToStopFirst()
    {
        await OpenAsync("sr-3", SeriesRunStates.Running);

        var report = await Planner().PreviewAsync(RepairKinds.SeriesDelete, new RepairTarget(SeriesId: "sr-3"), default);

        report.Preview.Should().BeNull();
        report.Line.Should().Contain("stop it first with repair series_stop");
    }

    [Fact]
    public async Task Repair_SeriesDelete_AStoppedSeries_IsDeleted()
    {
        await OpenAsync("sr-4", SeriesRunStates.Stopped);
        var target = new RepairTarget(SeriesId: "sr-4");
        var preview = await Planner().PreviewAsync(RepairKinds.SeriesDelete, target, default);

        (await Planner().ApplyAsync(Request(RepairKinds.SeriesDelete, target, preview.Preview!.Digest), default)).Acted.Should().BeTrue();

        _series.Records.Should().NotContainKey("sr-4");
    }

    [Fact]
    public async Task Repair_TranscriptClean_MidTurn_IsRefused()
    {
        _transcripts.Setup(t => t.ReadAsync("s-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConversationTranscript("s-1", [new("user", "hi"), new("assistant", "hello")], MidTurn: true));

        var report = await Planner().PreviewAsync(RepairKinds.TranscriptClean, new RepairTarget(SessionId: "s-1", Entries: [1]), default);

        report.Preview.Should().BeNull();
        report.Line.Should().Contain("in the middle of a turn");
    }

    [Fact]
    public async Task Repair_TranscriptClean_RemovesOnlyTheNamedEntries()
    {
        await OpenAsync("sr-5", SeriesRunStates.Running, SeriesThread.Append(SeriesThread.Append("[]", "p0", "a0"), "p1", "a1"));
        var target = new RepairTarget(SeriesId: "sr-5", Entries: [1, 2]);
        var preview = await Planner().PreviewAsync(RepairKinds.TranscriptClean, target, default);

        var report = await Planner().ApplyAsync(Request(RepairKinds.TranscriptClean, target, preview.Preview!.Digest), default);

        report.Acted.Should().BeTrue();
        preview.Preview.Changes.Should().Equal("remove #1 assistant, 2 characters", "remove #2 user, 2 characters");
        SeriesThread.Entries(_series.Records["sr-5"].ThreadJson).Select(e => e.Text).Should().Equal("p0", "a1");
    }

    [Fact]
    public async Task Repair_TranscriptClean_TheSeriesMasterInABeat_IsRefused()
    {
        await OpenAsync("sr-6", SeriesRunStates.Running, SeriesThread.Append("[]", "p0", "a0"), beat: "beat-1");
        _outcomes.Setup(o => o.ReadAsync("beat-1", It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome("running", false, null, []));

        var report = await Planner().PreviewAsync(RepairKinds.TranscriptClean, new RepairTarget(SeriesId: "sr-6", Entries: [0]), default);

        report.Line.Should().Contain("in a beat (run beat-1)");
    }

    [Fact]
    public async Task Repair_TheRun_RecordsPersonKindTargetReasonAndOutcome()
    {
        await OpenAsync("sr-7", SeriesRunStates.Running);
        var target = new RepairTarget(SeriesId: "sr-7");
        var preview = await Planner().PreviewAsync(RepairKinds.SeriesStop, target, default);
        var pipeline = new PipelineContext();
        var slot = new ActSlot<RepairReport>();
        pipeline.Set(ContextKeys.RepairRequest, Request(RepairKinds.SeriesStop, target, preview.Preview!.Digest));
        pipeline.Set(ContextKeys.RepairReport, slot);

        var result = await new ApplyRepairHandler(Planner()).ExecuteAsync(new ApplyRepairContext(pipeline), default);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("ada").And.Contain("series-stop on series sr-7").And.Contain("because stuck")
            .And.Contain("Stopped series sr-7").And.Contain("Acted on: series sr-7 of alpha running");
        slot.Value!.Acted.Should().BeTrue();
    }

    [Fact]
    public void RepairDigest_TheStateMoved_DiffersAndASameStateMatches()
    {
        var target = new RepairTarget(SeriesId: "x");

        RepairDigest.Of("k", target, ["a"]).Should().Be(RepairDigest.Of("k", target, ["a"]));
        RepairDigest.Of("k", target, ["a"]).Should().NotBe(RepairDigest.Of("k", target, ["b"]));
    }

    [Fact]
    public async Task SeriesStop_StopsTheSeriesAndStampsItsFinish()
    {
        await OpenAsync("sr-8", SeriesRunStates.Paused);

        var stopped = await new SeriesStop(_series).StopAsync("sr-8", T, default);

        stopped!.State.Should().Be(SeriesRunStates.Stopped);
        stopped.FinishedAt.Should().Be(T);
    }

    private Task OpenAsync(string id, string state, string thread = "[]", string? beat = null) =>
        _series.OpenAsync(new SeriesRunRecord(id, $"conv-{id}", "alpha", "operator", true, state, [], T)
            { ThreadJson = thread, BeatRunId = beat }, default);

    private static RepairRequest Request(string kind, RepairTarget target, string digest) => new(kind, target, "stuck", "ada", digest);

    private static CapacityQueueEntry Entry(string? context) =>
        new("alpha", "7", "code", "github", "run-7", "waiting", T, context, null, false);
}
