using AgentSmith.Contracts.Tickets;
using FluentAssertions;

namespace AgentSmith.Tests.Tickets;

/// <summary>2026-11-30-de1ee: the plain-text open-questions marker is written as codeably's; a Jira comment posted before
/// the rename carries the old one and is still read as the open-questions comment.</summary>
public sealed class OpenQuestionsCommentMarkersTests
{
    [Theory]
    [InlineData("[codeably open questions]\n[Q1] Which branch?")]
    [InlineData("[agent-smith open questions]\n[Q1] Which branch?")]
    public void BothPlainMarkers_Recognised(string body) =>
        OpenQuestionsCommentMarkers.IsOpenQuestionsComment(body).Should().BeTrue();

    [Fact]
    public void PlainTextLeadingMarker_NamesCodeably() =>
        OpenQuestionsCommentMarkers.PlainTextLeadingMarker.Should().Be("[codeably open questions]");

    [Fact]
    public void APersonsComment_IsNoOpenQuestionsComment() =>
        OpenQuestionsCommentMarkers.IsOpenQuestionsComment("which branch should it be?").Should().BeFalse();
}
