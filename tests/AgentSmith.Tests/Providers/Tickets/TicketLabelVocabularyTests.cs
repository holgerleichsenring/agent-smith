using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Tickets;
using FluentAssertions;

namespace AgentSmith.Tests.Providers.Tickets;

/// <summary>2026-11-30-de1ed: a tracker naming nothing writes the codeably words and still reads the agent-smith ones;
/// a pinned tracker writes its pinned words.</summary>
public sealed class TicketLabelVocabularyTests
{
    [Fact]
    public void Default_WritesCodeably()
    {
        TicketLabelVocabulary.Default.For(TicketLifecycleStatus.InProgress).Should().Be("codeably:in-progress");
        TicketLabelVocabulary.Default.TryParse("agent-smith:done", out var status).Should().BeTrue();
        status.Should().Be(TicketLifecycleStatus.Done);
    }

    [Fact]
    public void Pinned_WritesAgentSmith_ReadsBoth()
    {
        var pinned = new TicketLabelVocabulary(new Dictionary<string, string> { ["pending"] = "agent-smith:pending" });

        pinned.For(TicketLifecycleStatus.Pending).Should().Be("agent-smith:pending");
        pinned.IsLifecycleLabel("codeably:pending").Should().BeTrue();
    }
}
