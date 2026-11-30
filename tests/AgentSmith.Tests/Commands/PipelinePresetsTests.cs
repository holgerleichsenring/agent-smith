using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Services;
using FluentAssertions;

namespace AgentSmith.Tests.Commands;

public class PipelinePresetsTests
{
    [Theory]
    [InlineData("code")]
    [InlineData("init-project")]
    [InlineData("security-scan")]
    public void TryResolve_KnownPreset_ReturnsCommands(string name)
    {
        var result = PipelinePresets.TryResolve(name);

        result.Should().NotBeNull();
        result!.Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TryResolve_UnknownPreset_ReturnsNull()
    {
        PipelinePresets.TryResolve("nonexistent").Should().BeNull();
    }

    [Theory]
    [InlineData("fix-bug")]
    [InlineData("fix-no-test")]
    [InlineData("add-feature")]
    [InlineData("phase-execution")]
    public void TryResolve_ARetiredName_ResolvesToNothing(string retired)
    {
        // 2026-09-25-e5b1: these four resolved to `code` through the alias map, and resolving
        // is the ONE thing they did — every per-preset classification read the raw name. The
        // map is gone, so they are unknown words like any other, and this is what says so.
        PipelinePresets.TryResolve(retired).Should().BeNull();
        PipelinePresets.IsAcceptedName(retired).Should().BeFalse();
    }

    [Fact]
    public void TryResolve_CaseInsensitive()
    {
        PipelinePresets.TryResolve("Code").Should().NotBeNull();
        PipelinePresets.TryResolve("INIT-PROJECT").Should().NotBeNull();
    }

    [Fact]
    public void Code_IsTheOneCodeChangingPreset_AndGatesBeforeThePullRequest()
    {
        // p0393: fix-bug, fix-no-test, add-feature and phase-execution collapsed into one.
        // The order that matters: the ticket becomes specs, the gate runs before any master
        // token is spent, and VerifySpec sits before CommitAndPR so a red build cannot open
        // a pull request. p0393a: master/verify are spliced per derived spec, so the
        // order is asserted over the EFFECTIVE list — the steps a run actually executes.
        PipelinePresets.Effective(PipelinePresets.CodeName).Should().ContainInOrder(
            CommandNames.AnalyzeCode,
            CommandNames.DeriveSpec,
            CommandNames.SpecGate,
            CommandNames.SelectSpec,
            CommandNames.AgenticMaster,
            CommandNames.VerifySpec,
            CommandNames.CommitAndPR);
    }

    [Fact]
    public void SpecSequence_Splice_ContainsNoPlanCommands()
    {
        // p0394a: the ratified spec is the run's single planning artifact — the
        // legacy JSON plan call and its plan-level clarification gate left the spec
        // path. The block the sequence splices per spec must not re-introduce them.
        PipelinePresets.CodeSpecBlock.Should().NotContain("GeneratePlanCommand");
        PipelinePresets.CodeSpecBlock.Should().NotContain("PlanOpenQuestionsCommand");
        PipelinePresets.Effective(PipelinePresets.CodeName)
            .Should().NotContain("GeneratePlanCommand")
            .And.NotContain("PlanOpenQuestionsCommand");
    }



    [Fact]
    public void ApiSecurityScan_FirstStepsAreLoadCatalogThenPipelineNameInitializer()
    {
        // p0205: LoadCatalog binds the skill catalog as the first visible step.
        // p0125c: PipelineNameInitializer then publishes the pipeline_name concept
        // before any other handler runs.
        PipelinePresets.ApiSecurityScan[0].Should().Be(CommandNames.LoadCatalog);
        PipelinePresets.ApiSecurityScan[1].Should().Be(CommandNames.PipelineNameInitializer);
        // p0429: the scan states what it is looking for before it looks — the contract
        // has to exist before the first step that could answer it.
        PipelinePresets.ApiSecurityScan[2].Should().Be(CommandNames.RatifyScanContract);
        PipelinePresets.ApiSecurityScan[3].Should().Be(CommandNames.TryCheckoutSource);
    }

    [Fact]
    public void CodingPresets_DoNotContainTestCommand()
    {
        // p0216: the rigid projectmap-derived Test step ("TestCommand") was
        // removed from every coding preset; the coding-agent-master owns
        // build+test verification via its real run_command calls.
        PipelinePresets.Code.Should().NotContain("TestCommand");
        PipelinePresets.Code.Should().Contain(CommandNames.CommitAndPR);
    }

    [Fact]
    public void InitProject_ContainsKeyCommands()
    {
        // p0130c: BootstrapProject retired from this preset; replaced by the
        // AnalyzeCode → PublishProjectLanguage → LoadSkills → BootstrapDispatch
        // chain. Full step sequence is asserted in InitProjectPipelinePresetTests.
        PipelinePresets.InitProject.Should().Contain(CommandNames.PipelineNameInitializer);
        PipelinePresets.InitProject.Should().Contain(CommandNames.CheckoutSource);
        PipelinePresets.InitProject.Should().Contain(CommandNames.BootstrapDispatch);
        PipelinePresets.InitProject.Should().Contain(CommandNames.InitCommit);
        PipelinePresets.InitProject.Should().NotContain(CommandNames.BootstrapProject);
    }

    [Fact]
    public void Code_HasNoFixedTestOrDocsStep()
    {
        // p0393: add-feature carried GenerateTests + GenerateDocs for every run whether the
        // work needed them or not. They are steps in the spec now — the decision moved
        // to where the work is described, instead of a preset name deciding it for everyone.
        PipelinePresets.Code.Should().NotContain("GenerateTestsCommand");
        PipelinePresets.Code.Should().NotContain("GenerateDocsCommand");
    }

    [Theory]
    [InlineData("security-scan")]
    [InlineData("api-security-scan")]
    [InlineData("legal-analysis")]
    public void ScanPresets_UseAgenticMaster_PostP0179d(string name)
    {
        var preset = PipelinePresets.TryResolve(name);
        preset.Should().Contain(CommandNames.AgenticMaster);
        preset.Should().NotContain(CommandNames.Triage);
        preset.Should().NotContain(CommandNames.ConvergenceCheck);
        preset.Should().NotContain(CommandNames.RunReviewPhase);
        preset.Should().NotContain(CommandNames.RunFinalPhase);
    }

    [Fact]
    public void MadDiscussion_UsesAgenticMaster_PostP0179e()
    {
        // p0179e: mad-discussion preset collapsed to one AgenticMaster step
        // that loads mad-discussion-master, which internally orchestrates
        // the 5 perspectives via spawn_agents.
        var preset = PipelinePresets.MadDiscussion;
        preset.Should().Contain(CommandNames.AgenticMaster);
        preset.Should().NotContain(CommandNames.Triage);
        preset.Should().NotContain(CommandNames.ConvergenceCheck);
        preset.Should().NotContain(CommandNames.CompileDiscussion);
    }

    /// <summary>2026-11-30-de1eb: re-running init is the migration — the move is the first thing done to the checkout,
    /// before anything reads or writes the methodology directory.</summary>
    [Fact]
    public void InitProject_MovesRightAfterCheckout()
    {
        var preset = PipelinePresets.InitProject.ToList();

        preset.IndexOf(CommandNames.MoveMetaDirectory).Should().Be(preset.IndexOf(CommandNames.CheckoutSource) + 1);
    }

    [Fact]
    public void InitProject_DoesNotContainTriage()
    {
        PipelinePresets.InitProject.Should().NotContain(CommandNames.Triage);
    }

    [Fact]
    public void CodingPresets_DoNotContainRunVerifyPhase_PostP0179b()
    {
        // p0179b: RunVerifyPhase is part of the choreography the master skill
        // absorbs ("## Build & test" in coding-agent-master).
        // p0393: `code` runs VerifySpec, a DETERMINISTIC build+test gate. That is not the
        // retired RunVerifyPhase choreography step — it is the second opinion p0216 left
        // missing when it handed verification to the master as a responsibility.
        PipelinePresets.Code.Should().NotContain("RunVerifyPhaseCommand");
        // p0393a: VerifySpec runs once per derived spec, spliced by SpecSequence.
        PipelinePresets.Effective(PipelinePresets.CodeName).Should().Contain(CommandNames.VerifySpec);
    }

    [Fact]
    public void NonImplementationPresets_DoNotContainRunVerifyPhase()
    {
        PipelinePresets.SecurityScan.Should().NotContain("RunVerifyPhaseCommand");
        PipelinePresets.ApiSecurityScan.Should().NotContain("RunVerifyPhaseCommand");
        PipelinePresets.MadDiscussion.Should().NotContain("RunVerifyPhaseCommand");
        PipelinePresets.InitProject.Should().NotContain("RunVerifyPhaseCommand");
    }

    [Theory]
    [InlineData("spec-dialog", RegisteredRunKind.DesignTurn)]
    [InlineData("code", RegisteredRunKind.Pipeline)]
    [InlineData("spec-derive", RegisteredRunKind.Pipeline)]
    public void RunKindOf_Preset_NamesTheKindTheWatchdogReads(string name, RegisteredRunKind expected)
    {
        PipelinePresets.RunKindOf(name).Should().Be(expected);
    }
}
