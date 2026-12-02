using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Pocs.Build;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Rollout;

/// <summary>2026-12-02-d5ff: the address check after a follow without Argo CD — https first, http when https gets no
/// answer, any status below 500 settles it, and it gives up at the wait or the follow budget. 2026-12-02-ceb4: only a
/// confirming answer settles it; http is tried whenever https did not confirm.</summary>
public sealed class PocAddressWatchTests
{
    private readonly FakeAddressProbe _probe = new();
    private readonly SkippingClock _clock = new();

    [Fact]
    public async Task Watch_HttpsAnswers_SettlesOnTheFirstRound_WithTheReadinessPath()
    {
        _probe.Status = _ => 200;

        var check = await WatchAsync(path: "healthz");

        check.LiveUrl.Should().Be("https://todo.poc.example.internal");
        _probe.Probed.Should().Equal(new Uri("https://todo.poc.example.internal/healthz"));
    }

    [Fact]
    public async Task Watch_HttpsGivesNoAnswer_HttpAnswers_TakesHttp()
    {
        _probe.Status = url => url.Scheme == "http" ? 401 : null;

        (await WatchAsync()).LiveUrl.Should().Be("http://todo.poc.example.internal");
    }

    [Fact]
    public async Task Watch_A5xx_IsNoAnswer_UntilTheWaitEnds_ThenANote()
    {
        _probe.Status = url => url.Scheme == "https" ? 503 : null;

        var check = await WatchAsync(wait: 30);

        check.LiveUrl.Should().BeNull();
        check.Note.Should().Contain("only with a server error").And.Contain("pocs.rollout.address_wait_seconds (30 s)")
            .And.Contain("status 503");
        _clock.Waits.Should().Be(3, "polled every 10 s for 30 s");
        check.Last!.Url.Scheme.Should().Be("https", "an answer with a status tells more than http's no answer");
    }

    // 2026-12-02-ceb4: the gateway answers 404 for a host with no route — an answer, never a confirmation.
    [Fact]
    public async Task Watch_A404OnBothSchemes_IsNotConfirmed_TheNoteSaysNothingIsRouted()
    {
        _probe.Status = _ => 404;

        var check = await WatchAsync(wait: 30);

        check.LiveUrl.Should().BeNull();
        check.Note.Should().Contain("the address answers, but nothing is routed there yet (404)");
        check.Sentence.Should().StartWith("The address did not confirm the app");
    }

    [Fact]
    public async Task Watch_Https404_Http200_TakesHttp()
    {
        _probe.Status = url => url.Scheme == "https" ? 404 : 200;

        (await WatchAsync()).LiveUrl.Should().Be("http://todo.poc.example.internal");
    }

    [Fact]
    public async Task Watch_Https404_HttpRedirectsToHttpsOnTheSameHost_IsNotConfirmed()
    {
        _probe.Status = url => url.Scheme == "https" ? 404 : 308;
        _probe.Location = url => url.Scheme == "http" ? new Uri("https://todo.poc.example.internal/") : null;

        var check = await WatchAsync(wait: 10);

        check.LiveUrl.Should().BeNull("an http listener that upgrades every host says nothing about a route");
        check.Note.Should().Contain("404");
    }

    [Fact]
    public async Task Watch_Https404_HttpNoAnswer_KeepsThe404()
    {
        _probe.Status = url => url.Scheme == "https" ? 404 : null;

        var check = await WatchAsync(wait: 10);

        check.Last!.Status.Should().Be(404);
        check.Note.Should().Contain("nothing is routed there yet");
    }

    [Fact]
    public async Task Watch_A401OnTheReadinessPath_IsNotConfirmed()
    {
        _probe.Status = _ => 401;

        var check = await WatchAsync(path: "healthz", wait: 10);

        check.LiveUrl.Should().BeNull();
        check.Note.Should().Contain("did not confirm the app").And.Contain("status 401");
    }

    [Fact]
    public async Task Watch_TheFollowBudgetIsSmaller_IsTheBound()
    {
        var check = await WatchAsync(wait: 600, budgetSeconds: 20);

        check.Note.Should().Contain("the budget");
    }

    [Fact]
    public async Task Watch_WaitZero_ChecksNothing()
    {
        var check = await WatchAsync(wait: 0);

        check.Note.Should().Contain("is 0");
        _probe.Probed.Should().BeEmpty();
    }

    private Task<PocAddressCheck> WatchAsync(string? path = null, int wait = 180, int budgetSeconds = 600)
    {
        var lines = new PocRolloutLines(Mock.Of<IEventPublisher>(), Mock.Of<IRunContextAccessor>(), NullLogger<PocRolloutLines>.Instance);
        var budget = new PocRolloutBudget(_clock.GetUtcNow().AddSeconds(budgetSeconds), "the budget");
        return new PocAddressWatch(_probe, lines, _clock).WatchAsync(new PipelineContext(), "todo.poc.example.internal", path,
            new PocRolloutConfig { AddressWaitSeconds = wait }, budget, default);
    }
}
