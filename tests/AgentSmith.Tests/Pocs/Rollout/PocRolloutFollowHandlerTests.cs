using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Pocs.Argo;
using AgentSmith.Tests.Pocs.Build;
using AgentSmith.Tests.Pocs.GitOps;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Rollout;

/// <summary>2026-11-23-c81ec: the follow step — its deadline, what it writes on settle and on failure, and its lines.</summary>
public sealed class PocRolloutFollowHandlerTests
{
    private static readonly ArgoApplicationState Healthy = new("Synced", "Healthy", null, "Succeeded", null);
    private static readonly ArgoApplicationState Progressing = new("Synced", "Progressing", null, "Running", null);

    private readonly FakeArgoCd _argo = new();
    private readonly FakeRolloutStore _store = new();
    private readonly FakeAddressProbe _probe = new();
    private readonly SkippingClock _clock = new();
    private readonly List<L1StepDetailEvent> _lines = [];
    private readonly FakeGitOpsStore _pocs = new()
    {
        Poc = new PocGitOpsSubject(7, "todo", "poc-ann", "main", 1, 2, PocRolloutVerdictTests.Digest, null, null, null, "todo") { Branch = "poc/main/todo" },
    };

    [Fact]
    public async Task Execute_ThisRenderSettles_WritesHealthyAndReady_AndShowsEachReadingAsALine()
    {
        _argo.Readings.Add((Progressing, PocRolloutVerdictTests.Live(image: PocRolloutVerdictTests.OldImage)));
        _argo.Readings.Add((Healthy, PocRolloutVerdictTests.Live()));

        var result = await Handler().ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("Synced and Healthy").And.Contain("https://todo.poc.example.internal");
        _store.Outcomes.Should().ContainSingle().Which.Should().Match<PocRolloutOutcome>(o =>
            o.Revision == 2 && o.RolloutState == PocRolloutStates.Healthy && o.PocState == PocStates.Ready);
        _lines.Should().HaveCount(2).And.OnlyContain(l => l.Origin == PocRolloutLines.Origin);
        _argo.Refreshed.Should().Equal("poc-todo");
        _store.Commits.Should().Equal("c0ffee");
    }

    [Fact]
    public async Task Execute_DesiredZero_SettlesStopped()
    {
        _pocs.Poc = _pocs.Poc with { Replicas = 0 };
        _argo.Readings.Add((Healthy, PocRolloutVerdictTests.Live(replicas: 0, ready: 0, updated: 0)));

        (await Handler().ExecuteAsync(Context(), default)).IsSuccess.Should().BeTrue();

        _store.Outcomes.Single().PocState.Should().Be(PocStates.Stopped);
    }

    [Fact]
    public async Task Execute_AFirstRolloutThatFails_SetsThePocFailed()
    {
        _argo.Readings.Add((new ArgoApplicationState("Synced", "Degraded", "CrashLoopBackOff", null, null), PocRolloutVerdictTests.Live(ready: 0)));

        var result = await Handler().ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("CrashLoopBackOff").And.Contain("never ran");
        _store.Outcomes.Single().Should().Match<PocRolloutOutcome>(o => o.RolloutState == PocRolloutStates.Failed && o.PocState == PocStates.Failed);
    }

    [Fact]
    public async Task Execute_AFailureWithAnEarlierHealthyRevision_KeepsTheState()
    {
        _store.HealthyBefore = true;
        _argo.Readings.Add((new ArgoApplicationState("Synced", "Degraded", "CrashLoopBackOff", null, null), PocRolloutVerdictTests.Live(ready: 0)));

        var result = await Handler().ExecuteAsync(Context(), default);

        result.Message.Should().Contain("the previous version keeps serving (maxUnavailable 0)");
        _store.Outcomes.Single().PocState.Should().BeNull();
    }

    [Fact]
    public async Task Execute_TheRemainingWallTimeIsSmaller_IsTheDeadline_AndTheFailureNamesTheBudget()
    {
        _store.StartedAt = _clock.GetUtcNow().AddSeconds(-2500);
        _argo.Readings.Add((Progressing, PocRolloutVerdictTests.Live(ready: 0)));

        var result = await Handler().ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("pocs.run_wall_time_seconds (2700 s)").And.Contain("pocs.rollout.end_margin_seconds (60 s)")
            .And.Contain("never ran");
        _clock.Waits.Should().BeLessThanOrEqualTo(15, "2700 - 2500 - 60 = 140 s at 10 s per poll, not the 600 s deadline");
        _store.Outcomes.Single().RolloutState.Should().Be(PocRolloutStates.Failed);
    }

    [Fact]
    public async Task Execute_ModelWaitsDoNotCountAsSpentWallTime()
    {
        _store.StartedAt = _clock.GetUtcNow().AddSeconds(-2500);
        var slots = new Mock<IModelRunSlots>();
        slots.Setup(s => s.WaitedAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, TimeSpan> { ["run-1"] = TimeSpan.FromSeconds(2000) });
        _argo.Readings.Add((Progressing, PocRolloutVerdictTests.Live(ready: 0)));

        var result = await Handler(slots.Object).ExecuteAsync(Context(), default);

        result.Message.Should().Contain("pocs.rollout.deadline_seconds (600 s)", "the run has spent 500 s, so its own deadline is the smaller");
    }

    [Fact]
    public async Task Execute_ARetriedFollow_SettlesOnItsFirstPoll()
    {
        _argo.Readings.Add((Healthy, PocRolloutVerdictTests.Live()));

        (await Handler().ExecuteAsync(Context(), default)).IsSuccess.Should().BeTrue();

        (_argo.Polls, _clock.Waits).Should().Be((1, 0));
    }

    // 2026-12-02-d5ff: a refusal is a warning, not a failure — the commit is done; the address decides Live.
    [Fact]
    public async Task Execute_ArgoRefusesTheToken_EndsDeployedAsRefused_AndChecksTheAddress()
    {
        _argo.Refusal = new AgentSmith.Contracts.Exceptions.ArgoCdException(
            "Argo CD https://argocd.poc.example.internal answered status 403 for api/v1/applications/poc-todo; either the token's role lacks "
            + "'applications, get' or the application does not exist", isRefusal: true);
        _probe.Status = url => url.Scheme == "https" ? 200 : null;

        var result = await Handler().ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("refused to show the rollout").And.Contain("403").And.Contain("application does not exist")
            .And.Contain("https://todo.poc.example.internal/ answered (status 200)").And.NotContain("may not be running");
        _store.Outcomes.Single().Should().Match<PocRolloutOutcome>(o => o.RolloutState == PocRolloutStates.Refused
            && o.PocState == PocStates.Ready && o.LiveUrl == "https://todo.poc.example.internal" && o.WritesLiveUrl);
        _store.Commits.Should().Equal("c0ffee");
    }

    [Fact]
    public async Task Execute_ArgoRefuses_AndTheAddressNeverAnswers_SaysItMayNotRun_ButDoesNotFail()
    {
        _argo.Refusal = new AgentSmith.Contracts.Exceptions.ArgoCdException("answered status 401", isRefusal: true);

        var result = await Handler().ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("pocs.rollout.address_wait_seconds (180 s)").And.Contain("may not be running");
        _store.Outcomes.Single().Should().Match<PocRolloutOutcome>(o => o.RolloutState == PocRolloutStates.Refused && o.LiveUrl == null);
    }

    [Fact]
    public async Task Execute_AnArgoErrorThatIsNoRefusal_StillFailsAndRecordsNothing()
    {
        _argo.Refusal = new AgentSmith.Contracts.Exceptions.ArgoCdException("Argo CD https://argocd.poc.example.internal answered no JSON");

        var result = await Handler().ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("Nothing was recorded");
        _store.Outcomes.Should().BeEmpty();
    }

    // 2026-11-30-c7d6 / 2026-12-02-d5ff: a target without argo follows nothing; the PoC takes the committed state, the
    // revision reads unfollowed, and an address that answers over http only is the PoC's link.
    [Fact]
    public async Task Execute_NoArgo_EndsUnfollowed_AndRecordsTheAddressThatAnswered()
    {
        _probe.Status = url => url.Scheme == "http" ? 200 : null;

        var result = await Handler(argo: false).ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("Argo CD is not connected (pocs.targets[].argo is not set)")
            .And.Contain("http://todo.poc.example.internal/ answered (status 200)");
        _store.Outcomes.Single().Should().Match<PocRolloutOutcome>(o => o.RolloutState == PocRolloutStates.Unfollowed
            && o.PocState == PocStates.Ready && o.LiveUrl == "http://todo.poc.example.internal");
        _store.Commits.Should().Equal("c0ffee");
        _argo.Polls.Should().Be(0);
    }

    // 2026-12-02-ceb4: the gateway's 404 for a host with no route is an answer, not the app — no LiveUrl, no failure.
    [Fact]
    public async Task Execute_NoArgo_ThePocAnswers404_IsNotLive_AndSaysNothingIsRouted()
    {
        _probe.Status = _ => 404;

        var result = await Handler(argo: false).ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("did not confirm the app").And.Contain("nothing is routed there yet (404)");
        _store.Outcomes.Single().Should().Match<PocRolloutOutcome>(o => o.RolloutState == PocRolloutStates.Unfollowed
            && o.PocState == PocStates.Ready && o.LiveUrl == null && o.WritesLiveUrl);
    }

    [Fact]
    public async Task Execute_ArgoWithoutToken_IsNotConnected()
    {
        _probe.Status = _ => 200;

        var result = await Handler(token: false).ExecuteAsync(Context(), default);

        result.Message.Should().Contain("pocs.targets[].argo.token_secret is empty");
        _store.Outcomes.Single().RolloutState.Should().Be(PocRolloutStates.Unfollowed);
        _argo.Polls.Should().Be(0);
    }

    [Fact]
    public async Task Execute_NoArgo_AStop_ClearsTheAddress_AndLeavesTheRolloutState()
    {
        _pocs.Poc = _pocs.Poc with { Replicas = 0 };
        var context = Context();
        context.Pipeline.Set(ContextKeys.PocAct, PocActKinds.Stop);

        (await Handler(argo: false).ExecuteAsync(context, default)).IsSuccess.Should().BeTrue();

        _store.Outcomes.Single().Should().Match<PocRolloutOutcome>(o => o.RolloutState == null && o.PocState == PocStates.Stopped
            && o.LiveUrl == null && o.WritesLiveUrl);
        _probe.Probed.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_NoArgo_ADelete_RecordsThePocUndeployed()
    {
        var context = Context();
        context.Pipeline.Set(ContextKeys.PocRolloutAbsent, true);

        var result = await Handler(argo: false).ExecuteAsync(context, default);

        result.Message.Should().Contain("not followed").And.Contain("is not deployed");
        _store.Undeployed.Should().Equal(7L);
    }

    // 2026-12-01-7adec: a delete that committed nothing (the file was already gone) deletes the PoC without asking Argo CD —
    // a refusing Argo would otherwise fail a PoC that never deployed.
    [Fact]
    public async Task Execute_ADeleteThatCommittedNothing_DeletesThePoc_WithoutReadingArgo()
    {
        var context = Context();
        context.Pipeline.Set(ContextKeys.PocRolloutAbsent, true);
        context.Pipeline.Set(ContextKeys.PocCommitSha, string.Empty);
        _argo.Refusal = new AgentSmith.Contracts.Exceptions.ArgoCdException("answered status 403");

        var result = await Handler().ExecuteAsync(context, default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("already gone").And.Contain("is not deployed");
        _store.Undeployed.Should().Equal(7L);
        (_argo.Polls, _argo.Refreshed.Count).Should().Be((0, 0));
    }

    [Fact]
    public async Task Execute_ACommittedDelete_ApplicationAnswers404_DeletesThePoc()
    {
        var context = Context();
        context.Pipeline.Set(ContextKeys.PocRolloutAbsent, true);

        var result = await Handler().ExecuteAsync(context, default); // no reading: the Application answers 404 (null)

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("is gone");
        _store.Undeployed.Should().Equal(7L);
    }

    [Fact]
    public async Task Execute_ACommittedDelete_ArgoRefuses403_FailsAndDeletesNothing()
    {
        var context = Context();
        context.Pipeline.Set(ContextKeys.PocRolloutAbsent, true);
        _argo.Refusal = new AgentSmith.Contracts.Exceptions.ArgoCdException("answered status 403", isRefusal: true);

        var result = await Handler().ExecuteAsync(context, default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("403");
        _store.Undeployed.Should().BeEmpty();
    }

    // 2026-12-02-7754: Delete PoC's deletion commit is done, so a follow Argo CD refuses goes on to delete the PoC, saying
    // the prune is not confirmed; the deployment is not recorded undeployed — the row goes in the next step.
    [Fact]
    public async Task Execute_ACommittedRemove_ArgoRefuses403_GoesOn_SayingThePruneIsNotConfirmed()
    {
        var context = Context();
        context.Pipeline.Set(ContextKeys.PocRolloutAbsent, true);
        context.Pipeline.Set(ContextKeys.PocAct, PocActKinds.Remove);
        _argo.Refusal = new AgentSmith.Contracts.Exceptions.ArgoCdException("answered status 403", isRefusal: true);

        var result = await Handler().ExecuteAsync(context, default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("403").And.Contain("not confirmed").And.Contain("deleted next");
        _store.Undeployed.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_ACommittedRemove_AnArgoErrorThatIsNoRefusal_StillFails()
    {
        var context = Context();
        context.Pipeline.Set(ContextKeys.PocRolloutAbsent, true);
        context.Pipeline.Set(ContextKeys.PocAct, PocActKinds.Remove);
        _argo.Refusal = new AgentSmith.Contracts.Exceptions.ArgoCdException("Argo CD https://argocd.poc.example.internal answered no JSON");

        (await Handler().ExecuteAsync(context, default)).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Execute_NoChecksumPlaced_SettlesWhateverTheAnnotation()
    {
        var context = Context();
        context.Pipeline.Set(ContextKeys.PocChecksumPlaced, false);
        _argo.Readings.Add((Healthy, PocRolloutVerdictTests.Live(checksum: "other")));

        (await Handler().ExecuteAsync(context, default)).IsSuccess.Should().BeTrue();
    }

    private PocRolloutFollowContext Context()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PocId, "7");
        pipeline.Set(ContextKeys.RunId, "run-1");
        pipeline.Set(ContextKeys.PocCommitSha, "c0ffee");
        pipeline.Set(ContextKeys.PocSeal, new PocSealResult(true, [], null, "sha256:c1"));
        return new PocRolloutFollowContext(pipeline, new ResolvedProject { Name = "poc-ann" }, PocSeeds.From(pipeline));
    }

    private PocRolloutFollowHandler Handler(IModelRunSlots? slots = null, bool argo = true, bool token = true)
    {
        var config = new AgentSmithConfig { Pocs = PocsConfigTests.Sound() };
        if (!argo) config.Pocs.Targets[0].Argo = null;
        if (!token) config.Pocs.Targets[0].Argo!.TokenSecret = string.Empty;
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        var events = new Mock<IEventPublisher>();
        events.Setup(e => e.PublishAsync(It.IsAny<RunEvent>(), It.IsAny<CancellationToken>()))
            .Callback<RunEvent, CancellationToken>((e, _) => { if (e is L1StepDetailEvent line) _lines.Add(line); }).Returns(Task.CompletedTask);
        var lines = new PocRolloutLines(events.Object, Mock.Of<IRunContextAccessor>(), NullLogger<PocRolloutLines>.Instance);
        return new PocRolloutFollowHandler(_pocs, _store, source, _argo, new PocRolloutExpectation(), new PocRolloutDeadline(_store, _clock, slots),
            new PocRolloutWatch(new PocRolloutVerdict(), lines, _clock, NullLogger<PocRolloutWatch>.Instance), new PocRolloutRecord(_store, _clock),
            new PocNotFollowedRecord(_store, new PocAddressWatch(_probe, lines, _clock), new PocRolloutRecord(_store, _clock), _clock),
            NullLogger<PocRolloutFollowHandler>.Instance);
    }
}
