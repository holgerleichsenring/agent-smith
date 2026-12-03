using AgentSmith.Application.Services;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Services;

/// <summary>
/// 2026-09-02-de87: the persist guard against the REAL presets.
/// <para>
/// The existing guard tests hand the executor a hand-written command list that omits
/// AgenticMaster, so they passed while the shipped security-scan preset — which carries it —
/// persisted a work branch on failure and staged the tree it had been reading.
/// </para>
/// </summary>
public sealed class ScanFailurePersistGuardTests
{
    [Fact]
    public async Task FailedSecurityScan_PersistsNoWorkBranch()
    {
        var h = await RunFailing(PipelinePresets.SecurityScan, WithRepository());
        AssertNoPersist(h);
    }

    [Fact]
    public async Task FailedApiSecurityScan_PersistsNoWorkBranch()
    {
        var h = await RunFailing(PipelinePresets.ApiSecurityScan, WithRepository());
        AssertNoPersist(h);
    }

    [Fact]
    public async Task FailedCodingRun_StillPersistsItsWorkBranch()
    {
        var h = await RunFailing(PipelinePresets.Code, WithRepository());
        h.FactoryMock.Verify(f => f.Create(
            It.Is<PipelineCommand>(c => c.Name == CommandNames.PersistWorkBranch),
            It.IsAny<ResolvedProject>(), It.IsAny<PipelineContext>()), Times.Once);
    }

    [Fact]
    public async Task FailedRunWithNoRepository_PersistsNothing()
    {
        var h = await RunFailing(PipelinePresets.Code, WithRepos(new PipelineContext()));
        AssertNoPersist(h);
    }

    // 2026-10-09-af10: a failed pr-review pushed a WIP commit onto the PR's own branch, whose new
    // head the PR sweep reviewed again — twenty times in half an hour.
    [Fact]
    public async Task FailedPrReview_PersistsNoWorkBranch()
    {
        var h = await RunFailing(PipelinePresets.PrReview, WithRepository());
        AssertNoPersist(h);
    }

    // One row per shipped preset: only a run that COMMITS its work and delivers no opinion persists.
    [Theory]
    [InlineData(PipelinePresets.CodeName, true)]
    [InlineData("mad-discussion", true)]
    [InlineData("pr-review", false)]
    [InlineData("security-scan", false)]
    [InlineData("api-security-scan", false)]
    [InlineData("legal-analysis", false)]
    [InlineData(PipelinePresets.SpecDialogName, false)]
    [InlineData("init-project", false)]
    [InlineData(PipelinePresets.SpecDeriveName, false)]
    [InlineData(PipelinePresets.FileName, false)]
    [InlineData(PipelinePresets.CloseName, false)] // 2026-11-17-e061a
    [InlineData(PipelinePresets.ReopenName, false)]
    [InlineData(PipelinePresets.StartName, false)]
    [InlineData(PipelinePresets.AmendName, false)]
    [InlineData(PipelinePresets.CommentName, false)]
    [InlineData(PipelinePresets.RetargetName, false)] [InlineData(PipelinePresets.MergeGreenName, false)] // 9a39c, 3435b
    [InlineData(PipelinePresets.BranchCleanupName, false)] // 2026-11-17-713ec
    [InlineData(PipelinePresets.RefreshBaseName, false)] // 2026-11-17-023fb: a refresh run never force-pushes WIP
    [InlineData(PipelinePresets.SeriesRunName, false)] // 2026-11-17-0207a: a series beat changes no code
    [InlineData(PipelinePresets.SeriesVerifyName, false)] // 2026-11-17-0207d: the series check reads the default branch
    [InlineData(PipelinePresets.AdminTurnName, false)] // 2026-11-17-f3a8a
    [InlineData(PipelinePresets.ConfigName, false)] // 2026-11-17-f3a8c
    [InlineData(PipelinePresets.SecretName, false)] // 2026-11-17-f3a8d
    [InlineData(PipelinePresets.RepairName, false)] // 2026-11-29-c7c2f
    [InlineData(PipelinePresets.DeployName, false)] // 2026-11-18-3863c: a deploy writes a manifest branch, never WIP
    [InlineData(PipelinePresets.PocDeployName, false)] // 2026-11-23-933db: the intake checks an archive and commits nothing
    [InlineData(PipelinePresets.PocVariablesName, false)] // 2026-11-23-933dg: it writes variables, no code
    [InlineData(PipelinePresets.ProjectSecretsName, false)] // 2026-11-30-9f35a: it writes secret values, no code
    [InlineData(PipelinePresets.PocStopName, false)] // 2026-11-23-c81ed: the acts commit manifests through GitOpsCommit, no code
    [InlineData(PipelinePresets.PocStartName, false)]
    [InlineData(PipelinePresets.PocRollbackName, false)]
    [InlineData(PipelinePresets.PocApplyName, false)]
    [InlineData(PipelinePresets.PocDeleteName, false)]
    [InlineData(PipelinePresets.PocRemoveName, false)] // 2026-12-02-765fb: it deletes the PoC's branch and rows, no code
    [InlineData(PipelinePresets.PocExtendName, false)] // 2026-11-23-c81ee: an extension writes the row, no code
    [InlineData(PipelinePresets.PocTransferName, false)] // 2026-12-01-bfd2a: it copies a PoC onto a project branch itself, no work branch
    [InlineData(PipelinePresets.PocUploadPurgeName, false)] // 2026-11-23-c81ee: the purge deletes stored uploads, no code
    [InlineData(PipelinePresets.ThemeReadName, false)] // 2026-12-03-2ab4d: the theme read drafts a DESIGN.md as an event, no code
    public void PersistPolicy_PerPreset_MatchesTruthTable(string preset, bool persists) =>
        WorkBranchPersistPolicy.IntendedToChangeCode(PipelinePresets.TryResolve(preset)!).Should().Be(persists);

    [Fact]
    public void PersistPolicy_TruthTable_CoversEveryPreset() =>
        PipelinePresets.Names.Should().BeEquivalentTo([PipelinePresets.CodeName, "mad-discussion", "pr-review", "security-scan",
            "api-security-scan", "legal-analysis", PipelinePresets.SpecDialogName, "init-project", PipelinePresets.SpecDeriveName,
            PipelinePresets.FileName, PipelinePresets.BranchCleanupName, PipelinePresets.RefreshBaseName, PipelinePresets.CloseName, PipelinePresets.ReopenName,
            PipelinePresets.StartName, PipelinePresets.AmendName, PipelinePresets.CommentName,
            PipelinePresets.RetargetName, PipelinePresets.MergeGreenName, PipelinePresets.DeployName, PipelinePresets.SeriesRunName, PipelinePresets.SeriesVerifyName, PipelinePresets.PocDeployName, PipelinePresets.PocVariablesName, PipelinePresets.ProjectSecretsName, .. PocActPresets, .. InstallationPresets]);

    // 2026-11-23-c81ed: the PoC lifecycle acts.
    private static readonly string[] PocActPresets = [PipelinePresets.PocStopName, PipelinePresets.PocStartName, PipelinePresets.PocRollbackName, PipelinePresets.PocApplyName, PipelinePresets.PocDeleteName, PipelinePresets.PocExtendName, PipelinePresets.PocTransferName, PipelinePresets.PocRemoveName];

    // 2026-11-17-f3a8a: the runs on the installation, none of which commits work.
    private static readonly string[] InstallationPresets = [PipelinePresets.AdminTurnName, PipelinePresets.ConfigName, PipelinePresets.SecretName, PipelinePresets.RepairName, PipelinePresets.PocTargetInstallName, PipelinePresets.PocUploadPurgeName, PipelinePresets.ThemeReadName]; // 933dd, c81ee, c7c2f, 2ab4d: the install commits its pipeline itself

    // The webhook path: a PR push routes to the resolver's default pipeline, which must never persist.
    [Fact]
    public void PrReviewRouteDefault_NeverPersists() =>
        WorkBranchPersistPolicy.IntendedToChangeCode(
            PipelinePresets.TryResolve(AgentSmith.Server.Services.Webhooks.PrReviewRouteResolver.DefaultPipeline)!)
            .Should().BeFalse();

    [Fact]
    public void AMasterWithoutACommit_NeverIntendsToChangeCode() =>
        WorkBranchPersistPolicy.IntendedToChangeCode(
            [CommandNames.AgenticMaster, CommandNames.WriteRunResult]).Should().BeFalse();

    [Fact]
    public void AComposedListThatDeliversFindings_NeverIntendsToChangeCode() =>
        WorkBranchPersistPolicy.IntendedToChangeCode(
            [CommandNames.AgenticMaster, CommandNames.DeliverFindings, CommandNames.CommitAndPR])
            .Should().BeFalse();

    [Fact]
    public void AComposedListThatPostsPrComments_NeverIntendsToChangeCode() =>
        WorkBranchPersistPolicy.IntendedToChangeCode(
            [CommandNames.PostPrComments, CommandNames.CommitAndPR]).Should().BeFalse();

    private static async Task<PipelineExecutorTestBuilder> RunFailing(
        IReadOnlyList<string> preset, PipelineContext pipeline)
    {
        var h = new PipelineExecutorTestBuilder();
        var commands = preset.ToArray();
        h.FactoryMock.Setup(f => f.Create(
            It.Is<PipelineCommand>(c => c.Name == commands[0]),
            It.IsAny<ResolvedProject>(), It.IsAny<PipelineContext>()))
            .Throws(new Exception($"{commands[0]} crashed for test"));

        var result = await h.Sut.ExecuteAsync(
            commands, ProjectWithImage(), pipeline, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        return h;
    }

    private static void AssertNoPersist(PipelineExecutorTestBuilder h) =>
        h.FactoryMock.Verify(f => f.Create(
            It.Is<PipelineCommand>(c => c.Name == CommandNames.PersistWorkBranch),
            It.IsAny<ResolvedProject>(), It.IsAny<PipelineContext>()), Times.Never);

    private static ResolvedProject ProjectWithImage() =>
        new() { Sandbox = new SandboxConfig { ToolchainImage = "dotnet8" } };

    private static PipelineContext WithRepository()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.Repository,
            new Repository(new BranchName("main"), "https://example.com/repo.git"));
        return WithRepos(pipeline);
    }

    private static PipelineContext WithRepos(PipelineContext pipeline)
    {
        pipeline.Set<IReadOnlyList<RepoConnection>>(ContextKeys.Repos, new[] { new RepoConnection() });
        return pipeline;
    }
}
