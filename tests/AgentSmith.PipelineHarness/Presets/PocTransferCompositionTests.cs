using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.PipelineHarness.Composition;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// 2026-12-01-bfd2a, real server composition: after poc-deploy put a PoC on its branch and it settled ready, poc-transfer
/// to a configured project copies the running revision's folder into poc/&lt;key&gt; on poc-transfer/&lt;key&gt; of the
/// project's repo (here the same origin) and hands the route the mark and the files it read back (its audit entry is proven in
/// PocTransferAuditTests, since this harness publishes no events).
/// </summary>
[Trait("Category", "PipelineHarness")]
public sealed class PocTransferCompositionTests
{
    private const string ProjectBlock = "\nprojects:\n  shop:\n    agent: openai-default\n    tracker: github-fixture\n    repos: [poc-src]\n";

    [Fact]
    public async Task Transfer_CopiesTheRunningRevision_ToTheTransferBranch_AndReportsItsMark()
    {
        await using var repo = await PocHarnessRepo.CreateAsync();
        if (repo is null) return;
        var fixture = repo.Fixture();
        await File.AppendAllTextAsync(fixture, ProjectBlock);
        await using var harness = RealCompositionHarness.Build(fixture, repo.Override);
        await using var scope = harness.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var pocId = await PocActCompositionTests.DeployAsync(sp, harness.Services, repo);
        var key = $"{pocId}-todo";
        var slot = new ActSlot<PocTransferReport>();
        var runner = new PipelineRunner(harness.Services) { RepoOverride = repo.Repo, ProjectName = "poc-lee" };
        runner.RequestContext[ContextKeys.PocId] = pocId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        runner.RequestContext[ContextKeys.PocActor] = "admin-sub";
        runner.RequestContext[ContextKeys.PocTransferOrder] = new PocTransferOrder(pocId, 1, "admin-sub", "shop", "poc-src", "s-1", "d-1", "Admin");
        runner.RequestContext[ContextKeys.PocTransferReport] = slot;

        var result = await runner.RunAsync(PipelinePresets.PocTransferName);

        result.IsSuccess.Should().BeTrue(result.Message);
        (await repo.OriginAsync("ls-tree", "-r", "--name-only", $"poc-transfer/{key}")).Should().Contain($"poc/{key}/app.py");
        slot.Value!.Read.Files.Select(f => f.Path).Should().Contain("app.py");
        (slot.Value.Mark.Branch, slot.Value.Mark.Project).Should().Be(($"poc-transfer/{key}", "shop"));
        slot.Value.BranchHead.Should().Be(await repo.OriginAsync("rev-parse", $"poc-transfer/{key}"));
    }
}
