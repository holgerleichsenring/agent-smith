using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Configuration;

/// <summary>
/// 2026-12-02-b4ac: the findings say when they changed, so the dashboard can be told to read them again.
/// Startup records the same finding over and over; only a change the operator could see counts.
/// </summary>
public sealed class StartupFindingsChangeTests
{
    private readonly StartupFindings _sut = new();
    private int _changes;

    public StartupFindingsChangeTests() => _sut.Changed += () => _changes++;

    [Fact]
    public void Changed_ANewFinding_RaisesOnce()
    {
        _sut.Record(Auth("cannot reach it"));

        _changes.Should().Be(1);
    }

    [Fact]
    public void Changed_TheSameFindingAgain_RaisesNothing()
    {
        _sut.Record(Auth("cannot reach it"));
        _sut.Record(Auth("cannot reach it"));

        _changes.Should().Be(1, "a finding recorded again unchanged shows the operator nothing new");
    }

    [Fact]
    public void Changed_AReworded_RaisesAgain()
    {
        _sut.Record(Auth("cannot reach it"));
        _sut.Record(Auth("it answered 503"));

        _changes.Should().Be(2);
    }

    [Fact]
    public void Changed_AClearThatRemovedAFinding_RaisesOnce()
    {
        _sut.Record(Auth("cannot reach it"));

        _sut.Clear(StartupSubsystems.Auth);
        _sut.Clear(StartupSubsystems.Auth);

        _changes.Should().Be(2, "the second clear removed nothing");
    }

    private static StartupFinding Auth(string reason) =>
        new(StartupSubsystems.Auth, StartupFindingSeverity.Blocking, reason, Field: "authority");
}
