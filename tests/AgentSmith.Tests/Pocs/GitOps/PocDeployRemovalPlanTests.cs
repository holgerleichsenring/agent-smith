using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Domain.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-f674: a delete removes the PoC's own file and its old folder, never a file codeably did not write.</summary>
public sealed class PocDeployRemovalPlanTests
{
    private readonly FakeGitOpsBranch _branch = new();
    private readonly PocDeployFile _file = new();

    private Task<(PocDeployChanges? Plan, string? Refusal, string? Kept)> RunAsync() =>
        new PocDeployRemovalPlan(_file, new PocLegacyDeployFolder(_file)).PlanAsync(_branch.Factory().Create(null!), new BranchName("main"),
            new PocDeployPaths("shop", "deploy/shop.yaml", "deploy/shop"), 500, default);

    [Fact]
    public async Task Plan_OursAndAnOldFolder_DeletesBoth()
    {
        _branch.Files["deploy/shop.yaml"] = _file.Header("shop") + "\nkind: Namespace\n";
        _branch.Files["deploy/shop/configmap.yaml"] = "kind: ConfigMap\nmetadata:\n  name: poc-config\n";

        var (plan, _, kept) = await RunAsync();

        plan!.Changes.Should().OnlyContain(c => c.Delete).And.HaveCount(2);
        kept.Should().BeNull();
    }

    [Fact]
    public async Task Plan_AForeignFile_IsLeftAndSaid()
    {
        _branch.Files["deploy/shop.yaml"] = "kind: Namespace\n";

        var (plan, _, kept) = await RunAsync();

        plan!.IsEmpty.Should().BeTrue();
        kept.Should().Contain("deploy/shop.yaml").And.Contain("not written by codeably");
    }

    [Fact]
    public async Task Plan_NothingThere_PlansNothing() => (await RunAsync()).Plan!.IsEmpty.Should().BeTrue();
}
