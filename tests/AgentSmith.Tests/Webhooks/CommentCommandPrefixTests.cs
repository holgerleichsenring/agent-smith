using AgentSmith.Application.Webhooks;
using FluentAssertions;

namespace AgentSmith.Tests.Webhooks;

/// <summary>2026-11-30-de1ed: '/codeably' is a comment command beside the three spellings people already type.</summary>
public sealed class CommentCommandPrefixTests
{
    [Theory]
    [InlineData("/codeably fix the null check", "fix the null check")]
    [InlineData("/Codeably", "")]
    [InlineData("/agent-smith rework", "rework")]
    [InlineData("/agentsmith rework", "rework")]
    [InlineData("/as rework", "rework")]
    public void Codeably_IsCommand(string body, string tail)
    {
        CommentCommandPrefix.IsCommand(body).Should().BeTrue();
        CommentCommandPrefix.TailOf(body).Should().Be(tail);
    }

    [Theory]
    [InlineData("/codeablyx do it")]
    [InlineData("/as-is")]
    [InlineData("codeably please")]
    public void NoCommand_IsNotCommand(string body) =>
        CommentCommandPrefix.IsCommand(body).Should().BeFalse();
}
