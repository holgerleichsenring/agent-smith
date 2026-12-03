namespace AgentSmith.Contracts.Commands;

/// <summary>
/// p0398: the classification table itself — which display class each pipeline command
/// belongs to. Split from the lookup and the no-op vocabulary (p0428) so adding a step
/// touches only the table.
/// </summary>
public static partial class CommandStepClasses
{
    private static readonly Dictionary<string, string> Classes = new(StringComparer.Ordinal)
    {
        // --- Story: what the run did. ---
        [CommandNames.FetchTicket] = Milestone,
        [CommandNames.RatifyScanContract] = Milestone, // p0429
        [CommandNames.SubstantiateFindings] = Milestone, // p0429
        [CommandNames.AccountScanCoverage] = Milestone, // p0429
        [CommandNames.AccountSurfaceDifference] = Milestone, // 2026-08-30-c6ec
        [CommandNames.CheckoutSource] = Milestone,
        [CommandNames.TryCheckoutSource] = Milestone,
        [CommandNames.BootstrapProject] = Milestone,     // retired; old records still classify
        [CommandNames.AnalyzeCode] = Milestone,
        [CommandNames.DeriveSpec] = Milestone,
        [CommandNames.ReviewSpecs] = Milestone,
        ["GeneratePlanCommand"] = Milestone,     // retired p0394a; old records still classify
        ["ApprovalCommand"] = Milestone, // retired 2026-11-28-34d9c; old records still read
        [CommandNames.AgenticExecute] = Milestone,
        [CommandNames.AgenticMaster] = Milestone, [CommandNames.AdminAssistantTurn] = Milestone, [CommandNames.ApplyConfigChanges] = Milestone, [CommandNames.WriteSecret] = Milestone, [CommandNames.WriteProjectSecrets] = Milestone, [CommandNames.ApplyRepair] = Milestone, [CommandNames.ReadThemeFromImages] = Milestone, // f3a8a, c, d, c7c2f, 2ab4d
        [CommandNames.CommitSpecWork] = Milestone, // p0437
        [CommandNames.CheckSpecPremises] = Milestone, // 2026-09-17-0e79c: it can stop a spec
        [CommandNames.VerifySpec] = Milestone,
        [CommandNames.ReviewSpecDiff] = Milestone,   // 2026-09-17-042eh: its findings are read
        [CommandNames.CommitAndPR] = Milestone,
        [CommandNames.FileTickets] = Milestone, [CommandNames.SeriesMaster] = Milestone, [CommandNames.VerifySeries] = Milestone, [CommandNames.RefreshBranchBase] = Milestone, // 6811c: a master works there // 5701b: it creates the tickets; 0207a: the series master acts
        [CommandNames.CloseTicket] = Milestone, [CommandNames.ReopenTicket] = Milestone, [CommandNames.StartTicket] = Milestone, // e061a-b
        [CommandNames.AmendTicket] = Milestone, [CommandNames.PostTicketComments] = Milestone, // 2026-11-17-e061c: the acts themselves
        [CommandNames.RetargetPullRequests] = Milestone, [CommandNames.DeployToEnvironment] = Milestone, [CommandNames.PocIntake] = Milestone, [CommandNames.PocCodeScan] = Milestone, [CommandNames.PocSourceCommit] = Milestone, [CommandNames.PocPipelineBuild] = Milestone, [CommandNames.PocTargetInstall] = Milestone, [CommandNames.WritePocVariables] = Milestone, [CommandNames.SealPocVariables] = Milestone, [CommandNames.GitOpsCommit] = Milestone, [CommandNames.PocRolloutFollow] = Milestone, [CommandNames.PocAct] = Milestone, [CommandNames.PocExtend] = Milestone, [CommandNames.PocTransfer] = Milestone, [CommandNames.PocRemove] = Milestone, [CommandNames.PurgePocUploads] = Milestone, // 9a39c, 3863c, 933db, 933dc, 933dd, 933dg
        [CommandNames.InitCommit] = Milestone,
        ["GenerateTestsCommand"] = Milestone, ["GenerateDocsCommand"] = Milestone, // retired 2026-11-28-34d9c; old records still read
        [CommandNames.Triage] = Milestone,
        [CommandNames.SkillRound] = Milestone,
        [CommandNames.FilterRound] = Milestone,
        [CommandNames.ConvergenceCheck] = Milestone,
        [CommandNames.CompileDiscussion] = Milestone,
        [CommandNames.AcquireSource] = Milestone,
        [CommandNames.BootstrapDocument] = Milestone,
        [CommandNames.DeliverOutput] = Milestone,
        [CommandNames.Ask] = Milestone,
        [CommandNames.CompileKnowledge] = Milestone,
        [CommandNames.WriteTickets] = Milestone,
        [CommandNames.RunReviewPhase] = Milestone,
        [CommandNames.RunFinalPhase] = Milestone,
        ["RunVerifyPhaseCommand"] = Milestone, // retired 2026-11-28-34d9c; old records still read
        [CommandNames.BootstrapDiscover] = Milestone,
        [CommandNames.BootstrapRound] = Milestone,
        [CommandNames.AnalyzePrDiff] = Milestone,
        [CommandNames.PrReviewSkillRound] = Milestone,
        [CommandNames.CompilePrReviewFindings] = Milestone,
        [CommandNames.PostPrComments] = Milestone,
        [CommandNames.SpawnNuclei] = Milestone,
        [CommandNames.SpawnSpectral] = Milestone,
        [CommandNames.SpawnZap] = Milestone,
        [CommandNames.ApiSecuritySkillRound] = Milestone,
        ["CompileFindingsCommand"] = Milestone, // retired 2026-11-28-34d9c; old records still read
        [CommandNames.DeliverFindings] = Milestone,
        [CommandNames.SecuritySkillRound] = Milestone,
        [CommandNames.StaticPatternScan] = Milestone,
        [CommandNames.GitHistoryScan] = Milestone,
        [CommandNames.DependencyAudit] = Milestone,
        [CommandNames.SecurityTrend] = Milestone,

        // --- Gates: visible only when they have a finding. ---
        [CommandNames.ScopeRepos] = Gate,          // speaks when it actually narrowed the repo set
        [CommandNames.SpecHandback] = Gate,        // speaks when the derivation handed the ticket back
        [CommandNames.SpecGate] = Gate,       // ms validation — speaks only on a real problem
        [CommandNames.MasterOpenQuestions] = Gate, // speaks when the master parked a question
        ["PlanOpenQuestionsCommand"] = Gate,       // retired p0394a; old records still classify
        ["EmptyPlanCheckCommand"] = Gate,      // speaks when the run skipped on an empty plan
        [CommandNames.BootstrapCheck] = Gate,      // speaks when bootstrap files are missing
        [CommandNames.BootstrapGate] = Gate,       // speaks when a repo lacks its bootstrap files
        [CommandNames.RunPreflight] = Gate,        // p0428: speaks when a precondition does not hold
        [CommandNames.RunConfigPreflight] = Gate,  // 2026-11-16-f3fba: the same gate, before any sandbox
        [CommandNames.ProbeTarget] = Gate,         // 379a: silent only when the target answered
        [CommandNames.MaterializeReferenceSets] = Gate, // 283df: speaks when it carried a website

        // --- Internals: sub-second mechanics, collapsed by default. ---
        [CommandNames.SetupRegistryAuth] = Internal,
        [CommandNames.EnsurePrerequisites] = Internal,
        [CommandNames.LoadCodeMap] = Internal,           // retired loader
        [CommandNames.LoadCodingPrinciples] = Internal,
        [CommandNames.LoadMemoryIndex] = Internal,
        [CommandNames.LoadDesignSystem] = Internal,
        [CommandNames.LoadContext] = Internal,
        [CommandNames.LoadSkills] = Internal,
        [CommandNames.LoadCachedCodeMap] = Internal,
        [CommandNames.GroundSpecDialog] = Internal,
        [CommandNames.LoadCatalog] = Internal,
        [CommandNames.LoadRuns] = Internal,
        [CommandNames.LoadSwagger] = Internal,
        [CommandNames.SpecSequence] = Internal,         // splice mechanics
        [CommandNames.SelectSpec] = Internal,           // the spec header already tells this
        [CommandNames.CollectSpecDialogReply] = Internal,
        [CommandNames.OpenTicketSeries] = Internal, [CommandNames.PlanFiling] = Internal, [CommandNames.OpenSeriesRun] = Internal, [CommandNames.ReadSeries] = Internal, [CommandNames.PostSeriesStatus] = Internal, [CommandNames.CompactSeriesThread] = Internal, /* 433fb */ [CommandNames.DeliverSeries] = Internal, // 0207a, f9c5e
        [CommandNames.WriteSpecRecord] = Internal,
        [CommandNames.WriteRunResult] = Internal,        // run-artifact bookkeeping
        [CommandNames.PrCrossLink] = Internal,
        [CommandNames.CompletePullRequests] = Internal, [CommandNames.InitComplete] = Internal, [CommandNames.CleanupWorkBranches] = Internal, // 713ec, 023fa
        ["SwitchSkillCommand"] = Internal, // retired 2026-11-28-34d9c; old records still read
        [CommandNames.SessionSetup] = Internal,
        [CommandNames.PersistWorkBranch] = Internal,
        [CommandNames.PipelineNameInitializer] = Internal,
        [CommandNames.PublishProjectLanguage] = Internal,
        [CommandNames.BootstrapDispatch] = Internal,
        [CommandNames.BootstrapRetire] = Internal, [CommandNames.MoveMetaDirectory] = Internal, // + 2026-11-30-de1eb
        [CommandNames.CollectMasterFindings] = Internal,
        [CommandNames.MergeMasterFindings] = Internal,
        ["CompressApiScanFindingsCommand"] = Internal, // retired 2026-11-28-34d9c; old records still read
        ["CompressSecurityFindingsCommand"] = Internal, // retired 2026-11-28-34d9c; old records still read
        [CommandNames.SecuritySnapshotWrite] = Internal,
    };
}
