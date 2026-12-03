using AgentSmith.Application.PipelineDataFlows;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pipeline;
using FluentAssertions;

namespace AgentSmith.Tests.Pipeline;

public sealed class PipelineDataFlowsCoverageTests
{
    [Fact]
    public void EveryPipelinePreset_HasMatchingStepDataFlow()
    {
        var declared = new IStepDataFlow[]
        {
            new CodeDataFlow(), new CodeDataFlow(), new CodeDataFlow(),
            new InitProjectDataFlow(), new SecurityScanDataFlow(),
            new ApiSecurityScanDataFlow(), new MadDiscussionDataFlow(),
            new LegalAnalysisDataFlow(),
            new PrReviewDataFlow(),
            new SpecDialogDataFlow(), new CodeDataFlow(), new SpecDeriveDataFlow(), new FileDataFlow(), new CloseDataFlow(), new ReopenDataFlow(), new StartDataFlow(), new AmendDataFlow(), new CommentDataFlow(), new BranchCleanupDataFlow(), new RetargetDataFlow(), new AdminTurnDataFlow(), new ConfigDataFlow(), new SecretDataFlow(), new ProjectSecretsDataFlow(), new RepairDataFlow(), new MergeGreenDataFlow(), new RefreshBaseDataFlow(), new DeployDataFlow(), new SeriesRunDataFlow(), new SeriesVerifyDataFlow(), new PocDeployDataFlow(), new PocTargetInstallDataFlow(), new PocVariablesDataFlow(), new PocStopDataFlow(), new PocStartDataFlow(), new PocRollbackDataFlow(), new PocApplyDataFlow(), new PocDeleteDataFlow(), new PocRemoveDataFlow(), new PocExtendDataFlow(), new PocTransferDataFlow(), new PocUploadPurgeDataFlow(), new ThemeReadDataFlow()
        };
        var declaredNames = declared
            .Select(d => d.PresetName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var presetNames = PipelinePresets.Names.ToHashSet(StringComparer.OrdinalIgnoreCase);

        declaredNames.Should().BeEquivalentTo(presetNames,
            "every pipeline preset must have a matching IStepDataFlow declaration");
    }

    [Fact]
    public void EveryStepDataFlow_HasNonEmptyEdges()
    {
        var declared = new IStepDataFlow[]
        {
            new CodeDataFlow(), new CodeDataFlow(), new CodeDataFlow(),
            new InitProjectDataFlow(), new SecurityScanDataFlow(),
            new ApiSecurityScanDataFlow(), new MadDiscussionDataFlow(),
            new LegalAnalysisDataFlow(),
            new PrReviewDataFlow(),
            new SpecDialogDataFlow(), new CodeDataFlow(), new SpecDeriveDataFlow(), new FileDataFlow(), new CloseDataFlow(), new ReopenDataFlow(), new StartDataFlow(), new AmendDataFlow(), new CommentDataFlow(), new BranchCleanupDataFlow(), new RetargetDataFlow(), new AdminTurnDataFlow(), new ConfigDataFlow(), new SecretDataFlow(), new ProjectSecretsDataFlow(), new RepairDataFlow(), new MergeGreenDataFlow(), new RefreshBaseDataFlow(), new DeployDataFlow(), new SeriesRunDataFlow(), new SeriesVerifyDataFlow(), new PocDeployDataFlow(), new PocTargetInstallDataFlow(), new PocVariablesDataFlow(), new PocStopDataFlow(), new PocStartDataFlow(), new PocRollbackDataFlow(), new PocApplyDataFlow(), new PocDeleteDataFlow(), new PocRemoveDataFlow(), new PocExtendDataFlow(), new PocTransferDataFlow(), new PocUploadPurgeDataFlow(), new ThemeReadDataFlow()
        };

        foreach (var flow in declared)
            flow.Edges.Should().NotBeEmpty(
                $"{flow.PresetName} declared no edges; the gate would block every read");
    }
}
