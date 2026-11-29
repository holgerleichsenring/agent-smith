using AgentSmith.Application.Services.Series;
using FluentAssertions;

namespace AgentSmith.Tests.Admin.Repairs;

/// <summary>2026-11-29-c7c2f: a series master's thread read as entries, and without some of them.</summary>
public sealed class SeriesThreadEntriesTests
{
    [Fact]
    public void Entries_ReadsEachTurnInOrder_AndWithoutDropsOnlyTheNamedOnes()
    {
        var thread = SeriesThread.Append(SeriesThread.Append("[]", "p0", "a0"), "p1", "a1");

        SeriesThread.Entries(thread).Should().Equal(("user", "p0"), ("assistant", "a0"), ("user", "p1"), ("assistant", "a1"));
        SeriesThread.Entries(SeriesThread.Without(thread, [0, 3])).Should().Equal(("assistant", "a0"), ("user", "p1"));
    }
}
