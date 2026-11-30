namespace AgentSmith.Contracts.Commands;

/// <summary>
/// p0344b: the command-to-beat table itself. Split from the lookup (p0428) so the
/// file that decides how a parameterised name resolves does not grow every time a
/// step is added — the same shape CommandModelUse already uses for its map.
/// </summary>
public static partial class CommandBeats
{
    private static readonly Dictionary<string, RunBeat> Beats = BuildBeats();

    private static Dictionary<string, RunBeat> BuildBeats()
    {
        var beats = new Dictionary<string, RunBeat>(StringComparer.Ordinal)
        {
            // ---- ticket: acquire the work + the workspace ------------------------
            [CommandNames.LoadCatalog] = RunBeat.Ticket,
            [CommandNames.PipelineNameInitializer] = RunBeat.Ticket,
            [CommandNames.FetchTicket] = RunBeat.Ticket,
            [CommandNames.ScopeRepos] = RunBeat.Ticket,
            [CommandNames.CheckoutSource] = RunBeat.Ticket, [CommandNames.MoveMetaDirectory] = RunBeat.Ticket, // + de1eb
            [CommandNames.TryCheckoutSource] = RunBeat.Ticket,
            [CommandNames.RunConfigPreflight] = RunBeat.Ticket, // 2026-11-16-f3fba
            [CommandNames.RunPreflight] = RunBeat.Ticket, // p0428
            [CommandNames.SetupRegistryAuth] = RunBeat.Ticket,
            [CommandNames.EnsurePrerequisites] = RunBeat.Ticket,
            [CommandNames.ProbeTarget] = RunBeat.Ticket, // 2026-09-01-379a
            [CommandNames.MaterializeReferenceSets] = RunBeat.Ticket, // 2026-10-01-283df
            [CommandNames.BootstrapProject] = RunBeat.Ticket,
            [CommandNames.BootstrapCheck] = RunBeat.Ticket,
            [CommandNames.BootstrapGate] = RunBeat.Ticket,
            [CommandNames.LoadCodeMap] = RunBeat.Ticket,
            [CommandNames.LoadCachedCodeMap] = RunBeat.Ticket,
            [CommandNames.GroundSpecDialog] = RunBeat.Ticket, // 2026-09-19-4c1f
            [CommandNames.LoadCodingPrinciples] = RunBeat.Ticket,
            [CommandNames.LoadMemoryIndex] = RunBeat.Ticket, // p0380
            [CommandNames.LoadDesignSystem] = RunBeat.Ticket, // 2026-10-01-283dg
            [CommandNames.LoadContext] = RunBeat.Ticket,
            [CommandNames.LoadSkills] = RunBeat.Ticket,
            [CommandNames.LoadRuns] = RunBeat.Ticket,
            [CommandNames.LoadSwagger] = RunBeat.Ticket,
            [CommandNames.RatifyScanContract] = RunBeat.Plan, // p0429
            [CommandNames.AcquireSource] = RunBeat.Ticket,
            [CommandNames.BootstrapDocument] = RunBeat.Ticket,
            [CommandNames.SessionSetup] = RunBeat.Ticket,
            [CommandNames.PublishProjectLanguage] = RunBeat.Ticket,

            // ---- plan: agree the WHAT before the work ----------------------------
            [CommandNames.Triage] = RunBeat.Plan,
        // p0390: the work spec is the statement of the work — it belongs to the
        // same beat as the plan, immediately before it.
            [CommandNames.DeriveSpec] = RunBeat.Plan,
            [CommandNames.SpecHandback] = RunBeat.Plan,
            [CommandNames.ReviewSpecs] = RunBeat.Plan,
            [CommandNames.SpecSequence] = RunBeat.Plan,
            [CommandNames.SelectSpec] = RunBeat.Plan,
            ["EmptyPlanCheckCommand"] = RunBeat.Plan, // retired 2026-11-28-34d9c; old records still read
        // p0394a: GeneratePlan/PlanOpenQuestions are retired, but persisted run
        // records from earlier runs still carry these steps — they keep their
        // beat so old trails render, keyed by literal name.
        ["GeneratePlanCommand"] = RunBeat.Plan,
        ["PlanOpenQuestionsCommand"] = RunBeat.Plan,
            ["ApprovalCommand"] = RunBeat.Plan, // retired 2026-11-28-34d9c; old records still read
            // 2026-09-17-0e79c: it runs between SelectSpec and the master, and decides whether
            // the spec is built at all — Verify would light the rail's last beat before Building.
            [CommandNames.CheckSpecPremises] = RunBeat.Plan,
            [CommandNames.SpecGate] = RunBeat.Plan,
            [CommandNames.Ask] = RunBeat.Plan,

            // ---- building: the work itself ---------------------------------------
            [CommandNames.AnalyzeCode] = RunBeat.Building,
            [CommandNames.AgenticExecute] = RunBeat.Building,
            [CommandNames.AgenticMaster] = RunBeat.Building,
            [CommandNames.AdminAssistantTurn] = RunBeat.Building, // 2026-11-17-f3a8a
            [CommandNames.MasterOpenQuestions] = RunBeat.Building,
            [CommandNames.SkillRound] = RunBeat.Building,
            [CommandNames.FilterRound] = RunBeat.Building,
            ["SwitchSkillCommand"] = RunBeat.Building, // retired 2026-11-28-34d9c; old records still read
            [CommandNames.RunFinalPhase] = RunBeat.Building,
            ["GenerateTestsCommand"] = RunBeat.Building, // retired 2026-11-28-34d9c; old records still read
            ["GenerateDocsCommand"] = RunBeat.Building, // retired 2026-11-28-34d9c; old records still read
            [CommandNames.CompileDiscussion] = RunBeat.Building,
            [CommandNames.CompileKnowledge] = RunBeat.Building,
            [CommandNames.BootstrapDispatch] = RunBeat.Building,
            [CommandNames.BootstrapDiscover] = RunBeat.Building,
            [CommandNames.BootstrapRound] = RunBeat.Building,
            [CommandNames.BootstrapRetire] = RunBeat.Building,
            [CommandNames.AnalyzePrDiff] = RunBeat.Building,
            [CommandNames.PrReviewSkillRound] = RunBeat.Building,
            [CommandNames.ApiSecuritySkillRound] = RunBeat.Building,
            [CommandNames.SecuritySkillRound] = RunBeat.Building,
            [CommandNames.SpawnNuclei] = RunBeat.Building,
            [CommandNames.SpawnSpectral] = RunBeat.Building,
            [CommandNames.SpawnZap] = RunBeat.Building,
            [CommandNames.AccountSurfaceDifference] = RunBeat.Building, // 2026-08-30-c6ec
            [CommandNames.StaticPatternScan] = RunBeat.Building,
            [CommandNames.GitHistoryScan] = RunBeat.Building,
            [CommandNames.DependencyAudit] = RunBeat.Building,

            // ---- verify: check the work ------------------------------------------
            [CommandNames.RunReviewPhase] = RunBeat.Verify,
            [CommandNames.SubstantiateFindings] = RunBeat.Verify, // p0429
            [CommandNames.AccountScanCoverage] = RunBeat.Verify, // p0429
            ["RunVerifyPhaseCommand"] = RunBeat.Verify, // retired 2026-11-28-34d9c; old records still read
            [CommandNames.CommitSpecWork] = RunBeat.Verify, // p0437
            [CommandNames.VerifySpec] = RunBeat.Verify, // p0393
            [CommandNames.ReviewSpecDiff] = RunBeat.Verify, // 2026-09-17-042eh
            [CommandNames.ConvergenceCheck] = RunBeat.Verify,
            ["CompileFindingsCommand"] = RunBeat.Verify, // retired 2026-11-28-34d9c; old records still read
            [CommandNames.CollectMasterFindings] = RunBeat.Verify,
            [CommandNames.MergeMasterFindings] = RunBeat.Verify,
            [CommandNames.CompilePrReviewFindings] = RunBeat.Verify,
            ["CompressApiScanFindingsCommand"] = RunBeat.Verify, // retired 2026-11-28-34d9c; old records still read
            ["CompressSecurityFindingsCommand"] = RunBeat.Verify, // retired 2026-11-28-34d9c; old records still read
            [CommandNames.SecurityTrend] = RunBeat.Verify,
        };
        foreach (var (command, beat) in OutcomeBeats()) beats[command] = beat;
        return beats;
    }
}
