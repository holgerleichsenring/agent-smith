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
/// answer, any status below 500 settles it, and it gives up at the wait or the follow budget.</summary>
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
        check.Note.Should().Contain("pocs.rollout.address_wait_seconds (30 s)").And.Contain("status 503");
        _clock.Waits.Should().Be(3, "polled every 10 s for 30 s");
        _probe.Probed.Should().OnlyContain(u => u.Scheme == "https", "an https 5xx is an answer of the server; http tells no more");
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
