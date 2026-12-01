using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-12-01-ebf3a: a PoC's source branch. 2026-12-01-9351a: a new one is named by its target and key alone, and
/// the subjects carry the branch the row stored — an older PoC's person segment survives, nothing recomputes it.</summary>
public sealed class PocBranchTests
{
    [Fact]
    public void Of_FormsTheBranchFromTargetAndKey() =>
        PocBranch.Of("main", "42-weather").Should().Be("poc/main/42-weather");

    [Fact]
    public void Subjects_CarryTheStoredBranch_NeverOneComputedFromTheProject()
    {
        new PocScanSubject(1, "todo", "ready", "pocs/poc-ann/todo", 1, "built", 1, "s", "u", null, null, null, null)
            { Target = "main", Project = "poc-ann", Branch = "poc/main/poc-ann/todo" }.Branch.Should().Be("poc/main/poc-ann/todo");
        new PocGitOpsSubject(1, "42-weather", "poc-ann", "main", 1, null, null, null, null, null, "weather")
            { Branch = "poc/main/42-weather" }.Branch.Should().Be("poc/main/42-weather");
        new PocGitOpsSubject(1, "todo", "poc-ann", "main", 1, null, null, null, null, null, "todo").Branch.Should().BeEmpty();
    }
}
