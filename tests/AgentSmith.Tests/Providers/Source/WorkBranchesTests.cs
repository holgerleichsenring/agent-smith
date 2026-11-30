using AgentSmith.Contracts.Providers;
using FluentAssertions;

namespace AgentSmith.Tests.Providers.Source;

/// <summary>2026-11-17-713eb: only a branch under the framework's prefix — codeably/, or the retired agent-smith/
/// (2026-11-30-de1ed) — is the framework's to delete.</summary>
public sealed class WorkBranchesTests
{
    [Theory]
    [InlineData("codeably/42", true)]
    [InlineData("refs/heads/codeably/series/abc", true)]
    [InlineData("codeably/", false)]
    [InlineData("codeablyx/x", false)]
    [InlineData("agent-smith/42", true)]
    [InlineData("agent-smith/init", true)]
    [InlineData("refs/heads/agent-smith/42", true)]
    [InlineData("agent-smith/", false)]
    [InlineData("agent-smithy/x", false)]
    [InlineData("feature/x", false)]
    [InlineData(null, false)]
    public void WorkBranches_Owns_OnlyBranchesUnderThePrefix(string? branch, bool owned) =>
        WorkBranches.Owns(branch).Should().Be(owned);

    [Fact]
    public void Owns_RetiredPrefix_True()
    {
        WorkBranches.Owns("agent-smith/19400").Should().BeTrue("a pull request opened before the rename is still ours");
        WorkBranches.OwnerPrefixOf("refs/heads/agent-smith/19400").Should().Be(WorkBranches.RetiredPrefix);
        WorkBranches.OwnerPrefixOf("codeably/19400").Should().Be(WorkBranches.Prefix);
        WorkBranches.OwnerPrefixOf("feature/x").Should().BeNull();
    }

    [Theory]
    [InlineData("codeably/series/s1", true)]
    [InlineData("agent-smith/series/s1", true)]
    [InlineData("refs/heads/agent-smith/series/s1", true)]
    [InlineData("codeably/series/", false)]
    [InlineData("codeably/19400", false)]
    public void IsSeries_EitherPrefix(string branch, bool series) =>
        WorkBranches.IsSeries(branch).Should().Be(series);

    [Fact]
    public void SeriesPrefix_ComposesUnderCodeably() =>
        WorkBranches.SeriesPrefix.Should().Be("codeably/series/");
}
