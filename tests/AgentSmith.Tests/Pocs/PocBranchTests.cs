using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-12-01-ebf3a: a PoC's source branch is named by its target, its project and its name.</summary>
public sealed class PocBranchTests
{
    [Fact]
    public void Of_FormsTheBranchFromTargetProjectAndName() =>
        PocBranch.Of("main", "poc-ann", "todo").Should().Be("poc/main/poc-ann/todo");

    [Fact]
    public void Subjects_NameTheBranch()
    {
        new PocScanSubject(1, "todo", "ready", "pocs/poc-ann/todo", 1, "built", 1, "s", "u", null, null, null, null)
            { Target = "main", Project = "poc-ann" }.Branch.Should().Be("poc/main/poc-ann/todo");
        new PocGitOpsSubject(1, "todo", "poc-ann", "main", 1, null, null, null, null, null, "todo").Branch.Should().Be("poc/main/poc-ann/todo");
    }
}
