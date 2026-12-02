using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Server.Hubs;
using AgentSmith.Server.Services.Events;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server;

/// <summary>
/// 2026-12-02-b4ac: a change to the findings tells every overview reader to read them again, so the degraded
/// banner follows the server instead of the next timed read. The nudge carries no data: the read checks access.
/// </summary>
public sealed class FindingsChangedNudgeTests
{
    private static readonly StartupFinding Unreachable =
        new(StartupSubsystems.Auth, StartupFindingSeverity.Blocking, "cannot reach it");

    private readonly StartupFindings _findings = new();
    private readonly RecordingHubContext _hub = new();

    [Fact]
    public async Task FindingsChanged_AFindingIsCleared_NudgesEveryOverviewReader()
    {
        _findings.Record(Unreachable);
        using var nudge = await StartedAsync();

        _findings.Clear(StartupSubsystems.Auth);

        await TestWaits.UntilAsync(() => _hub.Messages.Count > 0, "the clear's nudge");
        await nudge.StopAsync(CancellationToken.None);
        var sent = _hub.Messages.Should().ContainSingle().Subject;
        sent.Method.Should().Be(FindingsChangedNudge.Message);
        sent.Arguments.Should().BeEmpty();
        sent.Groups.Should().Equal(HubGroups.Overview, HubGroups.OverviewOf("alpha"));
    }

    [Fact]
    public async Task FindingsChanged_NothingChanges_SendsNothing()
    {
        _findings.Record(Unreachable);
        using var nudge = await StartedAsync();

        _findings.Clear(StartupSubsystems.Build);
        _findings.Record(Unreachable);

        (await TestWaits.StaysAsync(() => _hub.Messages.Count == 0)).Should().BeTrue(
            "a clear that removed nothing and a finding recorded again unchanged show an operator nothing new");
        await nudge.StopAsync(CancellationToken.None);
    }

    private async Task<FindingsChangedNudge> StartedAsync()
    {
        var nudge = new FindingsChangedNudge(_findings, _hub.Hub, Audience(), NullLogger<FindingsChangedNudge>.Instance);
        await nudge.StartAsync(CancellationToken.None);
        return nudge;
    }

    // Enforcing, so the audience names the project groups too; Everyone() reads only the configured projects.
    private static OverviewAudience Audience() =>
        new(new TokenAuthorityConfig { Enforce = true }, null!, ProjectScopeUnderTest.Projects("alpha"));
}
