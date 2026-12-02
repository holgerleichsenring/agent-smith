using AgentSmith.Contracts.Naming;
using FluentAssertions;

namespace AgentSmith.Tests.Naming;

/// <summary>2026-12-02-ab71a: one marker, written under its current name, read under both.</summary>
public sealed class RenamedMarkerTests
{
    private static readonly RenamedMarker Marker = new("<!-- codeably:x -->", "<!-- agentsmith:x -->");

    [Theory]
    [InlineData("before <!-- codeably:x --> after")]
    [InlineData("before <!-- agentsmith:x --> after")]
    public void In_EitherForm_True(string text) => Marker.In(text).Should().BeTrue();

    [Fact]
    public void In_NeitherOrNull_False()
    {
        Marker.In("<!-- other -->").Should().BeFalse();
        Marker.In(null).Should().BeFalse();
    }

    [Fact]
    public void StartsIn_RetiredOpening_True() =>
        Marker.StartsIn("<!-- agentsmith:x -->\nbody").Should().BeTrue();

    [Fact]
    public void IndexIn_EarliestOfBoth()
    {
        const string text = "a <!-- agentsmith:x --> b <!-- codeably:x -->";

        Marker.IndexIn(text).Should().Be((2, Marker.Retired.Length));
        Marker.IndexIn(text, 5).Should().Be((text.IndexOf("<!-- codeably", StringComparison.Ordinal), Marker.Current.Length));
        Marker.IndexIn("none").Should().Be((-1, 0));
    }

    [Fact]
    public void Forms_CurrentFirst() => Marker.Forms.Should().Equal(Marker.Current, Marker.Retired);
}
