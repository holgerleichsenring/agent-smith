using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Tickets;
using FluentAssertions;

namespace AgentSmith.Tests.Providers.Tickets;

public sealed class LifecycleLabelsTests
{
    [Theory]
    [InlineData(TicketLifecycleStatus.Pending, "codeably:pending")]
    [InlineData(TicketLifecycleStatus.Enqueued, "codeably:enqueued")]
    [InlineData(TicketLifecycleStatus.InProgress, "codeably:in-progress")]
    [InlineData(TicketLifecycleStatus.Done, "codeably:done")]
    [InlineData(TicketLifecycleStatus.Failed, "codeably:failed")]
    [InlineData(TicketLifecycleStatus.Waiting, "codeably:waiting")]
    [InlineData(TicketLifecycleStatus.Shortfall, "codeably:shortfall")]
    public void For_AllStatuses_ReturnsExpectedLabel(TicketLifecycleStatus status, string expected)
    {
        LifecycleLabels.For(status).Should().Be(expected);
    }

    [Theory]
    [InlineData("in-progress", TicketLifecycleStatus.InProgress)]
    [InlineData("In Progress", TicketLifecycleStatus.InProgress)]
    [InlineData("in_progress", TicketLifecycleStatus.InProgress)]
    [InlineData("DONE", TicketLifecycleStatus.Done)]
    [InlineData(" pending ", TicketLifecycleStatus.Pending)]
    public void TryParseName_KnownBareName_ParsesCaseAndSeparatorInsensitive(
        string bareName, TicketLifecycleStatus expected)
    {
        LifecycleLabels.TryParseName(bareName, out var status).Should().BeTrue();
        status.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("bogus")]
    [InlineData(null)]
    public void TryParseName_UnknownOrEmpty_ReturnsFalse(string? bareName)
    {
        LifecycleLabels.TryParseName(bareName, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("agent-smith:pending", TicketLifecycleStatus.Pending, true)]
    [InlineData("agent-smith:in-progress", TicketLifecycleStatus.InProgress, true)]
    [InlineData("agent-smith:done", TicketLifecycleStatus.Done, true)]
    [InlineData("agent-smith:waiting", TicketLifecycleStatus.Waiting, true)]
    [InlineData("agent-smith:bogus", default(TicketLifecycleStatus), false)]
    [InlineData("bug", default(TicketLifecycleStatus), false)]
    public void TryParse_ValidAndInvalid_BehavesAsExpected(
        string label, TicketLifecycleStatus expected, bool ok)
    {
        var success = LifecycleLabels.TryParse(label, out var status);

        success.Should().Be(ok);
        if (ok) status.Should().Be(expected);
    }

    [Theory]
    [InlineData("agent-smith:pending", true)]
    [InlineData("agent-smith:enqueued", true)]
    [InlineData("agent-smith:in-progress", true)]
    [InlineData("agent-smith:done", true)]
    [InlineData("agent-smith:failed", true)]
    [InlineData("agent-smith:waiting", true)]
    [InlineData("agent-smith:shortfall", true)]
    [InlineData("agent-smith:init", false)]               // operator trigger label (p0133)
    [InlineData("agent-smith:bug", false)]                // operator trigger label
    [InlineData("agent-smith:no-test-adaption", false)]   // existing triage-override convention
    [InlineData("agent-smith:skip:tester", false)]        // existing triage-override convention
    [InlineData("agent-smith:bogus", false)]
    [InlineData("bug", false)]
    public void IsLifecycleLabel_OnlyClosedSetMatches_OperatorPrefixedLabelsPassThrough(string label, bool expected)
    {
        LifecycleLabels.IsLifecycleLabel(label).Should().Be(expected);
    }

    [Fact]
    public void TheTicketLabel_ForShortfall_RoundTripsThroughTheClosedSet()
    {
        // p0439: the label is a member of the closed set, so the parser and the
        // lifecycle_status_names key both know it — never an operator-defined tag.
        var label = LifecycleLabels.For(TicketLifecycleStatus.Shortfall);

        LifecycleLabels.TryParse(label, out var parsed).Should().BeTrue();
        parsed.Should().Be(TicketLifecycleStatus.Shortfall);
        LifecycleLabels.TryParseName("Shortfall", out var named).Should().BeTrue();
        named.Should().Be(TicketLifecycleStatus.Shortfall);
    }

    [Theory]
    [InlineData("codeably:in-progress")]
    [InlineData("agent-smith:in-progress")]
    public void TryParse_BothPrefixes_SameState(string label)
    {
        LifecycleLabels.TryParse(label, out var status).Should().BeTrue("2026-11-30-de1ed: the retired words stay recognised");
        status.Should().Be(TicketLifecycleStatus.InProgress);
    }
}
