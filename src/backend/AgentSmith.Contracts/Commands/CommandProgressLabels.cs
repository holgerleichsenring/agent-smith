namespace AgentSmith.Contracts.Commands;

/// <summary>
/// Display labels for each pipeline command. Used by Slack/Teams/CLI progress
/// rendering to show "Generating plan" instead of "GeneratePlanCommand". Lookup
/// goes through <see cref="CommandNames.GetLabel"/>; parameterized command names
/// (e.g. "SkillRoundCommand:architect:1") fall back to the base-command label.
/// </summary>
public static partial class CommandNames
{
    public static string GetLabel(string commandName)
    {
        if (Labels.TryGetValue(commandName, out var label))
            return label;

        // Handle parameterized commands (e.g. "SkillRoundCommand:architect:1")
        var baseCommand = commandName.Contains(':')
            ? commandName[..commandName.IndexOf(':')]
            : commandName;

        return Labels.GetValueOrDefault(baseCommand, commandName);
    }

    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        [FetchTicket] = "Fetching ticket", [OpenTicketSeries] = "Opening the ticket's series", // 2026-11-25-96aea
        [ScopeRepos] = "Scoping repositories", // p0331
        [CheckoutSource] = "Checking out source",
        [RunConfigPreflight] = "Checking configuration", // 2026-11-16-f3fba
        [RunPreflight] = "Checking preconditions", // p0428
        [ProbeTarget] = "Asking the target", // 2026-09-01-379a
        [MaterializeReferenceSets] = "Carrying the uploaded websites", // 2026-10-01-283df
        [BootstrapProject] = "Bootstrapping project context",
        [LoadCodeMap] = "Loading code map",
        [LoadCodingPrinciples] = "Loading coding principles",
        [LoadMemoryIndex] = "Loading memory index", // p0380
        [LoadDesignSystem] = "Loading design system", // 2026-10-01-283dg
        [LoadContext] = "Loading project context",
        [AnalyzeCode] = "Analyzing codebase",
        [DeriveSpec] = "Deriving the specs",
        [SpecHandback] = "Handing the ticket back",
        [ReviewSpecs] = "Reviewing the specs",
        [SpecSequence] = "Planning the spec sequence",
        [SelectSpec] = "Starting the spec",
        [ReviewSpecDiff] = "Reviewing the spec's diff",
        // p0394a: retired steps, kept by literal name so progress reporting of
        // run records persisted before the retirement keeps its labels.
        ["GeneratePlanCommand"] = "Generating plan",
        ["PlanOpenQuestionsCommand"] = "Posting Plan open questions",
        ["ApprovalCommand"] = "Awaiting approval", // retired 2026-11-28-34d9c; old records still read
        [AgenticExecute] = "Executing plan",
        [AgenticMaster] = "Running master skill", [AdminAssistantTurn] = "Running the admin assistant", [ApplyConfigChanges] = "Applying configuration changes", [WriteSecret] = "Writing a secret value", [WriteProjectSecrets] = "Writing the project's secret values", [ApplyRepair] = "Applying an admin repair", [ReadThemeFromImages] = "Drafting a theme from screenshots", // f3a8a, c, d, c7c2f, 2ab4d
        [LoadCachedCodeMap] = "Loading cached code map", [GroundSpecDialog] = "Grounding the design conversation",
        [CollectSpecDialogReply] = "Collecting design reply", [PlanFiling] = "Planning the filing", [FileTickets] = "Filing the tickets", [OpenSeriesRun] = "Opening the series run", [ReadSeries] = "Reading the series", [SeriesMaster] = "Judging the series", [PostSeriesStatus] = "Reporting the series", [CompactSeriesThread] = "Compacting the master's thread", /* 433fb */ [DeliverSeries] = "Delivering the series", [VerifySeries] = "Checking the series", // 2026-11-17-0207a
        [CloseTicket] = "Closing the ticket", [ReopenTicket] = "Reopening the ticket", [StartTicket] = "Starting the ticket",
        [AmendTicket] = "Recording the approved series", [PostTicketComments] = "Posting the comments", [SpecGate] = "Validating the spec",
        [RetargetPullRequests] = "Moving the pull requests off a landed branch", // 9a39c
        [MasterOpenQuestions] = "Posting master open questions",
        [WriteSpecRecord] = "Writing spec record",
        [WriteRunResult] = "Writing run result",
        [CommitAndPR] = "Creating pull request",
        [InitCommit] = "Committing init files",
        [InitComplete] = "Completing init pull requests", [CompletePullRequests] = "Merging the pull requests", [CleanupWorkBranches] = "Removing finished branches", [RefreshBranchBase] = "Merging the landed base", [DeployToEnvironment] = "Delivering the version to the environment", [PocIntake] = "Checking the PoC archive", [PocCodeScan] = "Scanning the PoC", [PocSourceCommit] = "Committing the PoC", [PocPipelineBuild] = "Building the PoC image", [PocTargetInstall] = "Installing the PoC build pipeline", [WritePocVariables] = "Writing the PoC variables", [SealPocVariables] = "Sealing the PoC secrets", [GitOpsCommit] = "Committing the PoC manifests", [PocRolloutFollow] = "Following the PoC rollout", [PocAct] = "Checking the PoC act", [PocExtend] = "Extending the PoC", [PocTransfer] = "Handing the PoC to a project", [PocRemove] = "Deleting the PoC", [PurgePocUploads] = "Purging old PoC uploads", // 713ec, 023fa, 023fb, 3863c, 933db, 933dc, 933dd, 933dg
        ["GenerateTestsCommand"] = "Generating tests", ["GenerateDocsCommand"] = "Generating docs", // retired 2026-11-28-34d9c; old records still read
        [Triage] = "Triaging ticket",
        ["SwitchSkillCommand"] = "Switching skill", // retired 2026-11-28-34d9c; old records still read
        [SkillRound] = "Skill round",
        [ConvergenceCheck] = "Checking convergence",
        [CompileDiscussion] = "Compiling discussion",
        [AcquireSource] = "Acquiring source document",
        [BootstrapDocument] = "Bootstrapping document",
        [DeliverOutput] = "Delivering output",
        [SecuritySkillRound] = "Security skill round",
        [LoadSwagger] = "Loading swagger spec",
        [SpawnNuclei] = "Running Nuclei scan",
        [SpawnSpectral] = "Running Spectral lint",
        [SpawnZap] = "Running ZAP scan",
        [ApiSecuritySkillRound] = "API security skill round",
        ["CompileFindingsCommand"] = "Compiling findings", // retired 2026-11-28-34d9c; old records still read
        [CollectMasterFindings] = "Collecting master findings",
        [LoadSkills] = "Loading skills",
        [DeliverFindings] = "Delivering findings",
        [StaticPatternScan] = "Scanning for security patterns",
        [GitHistoryScan] = "Scanning git history for secrets",
        [DependencyAudit] = "Auditing dependencies",
        ["CompressSecurityFindingsCommand"] = "Compressing security findings", // retired 2026-11-28-34d9c; old records still read
        [MergeMasterFindings] = "Merging master findings",
        [RatifyScanContract] = "Stating what the scan looks for",
        [SubstantiateFindings] = "Substantiating findings against the source",
        [AccountScanCoverage] = "Accounting for the scan's coverage",
        [AccountSurfaceDifference] = "Reading what the clients exercise",
        ["CompressApiScanFindingsCommand"] = "Compressing API scan findings", // retired 2026-11-28-34d9c; old records still read
        [SecurityTrend] = "Analyzing security trends",
        [SecuritySnapshotWrite] = "Writing security snapshot",
        [Ask] = "Asking human",
        [CompileKnowledge] = "Compiling knowledge base",
        [LoadRuns] = "Loading run history",
        [WriteTickets] = "Writing tickets",
        [SessionSetup] = "Authenticating API personas",
        [TryCheckoutSource] = "Resolving source",
        [FilterRound] = "Filter round",
        [RunReviewPhase] = "Running review phase",
        [RunFinalPhase] = "Running final phase",
        [PersistWorkBranch] = "Persisting work branch",
        [LoadCatalog] = "Loading skill catalog",
        [PipelineNameInitializer] = "Publishing pipeline name",
        [BootstrapCheck] = "Checking bootstrap files",
        ["RunVerifyPhaseCommand"] = "Running verify phase", // retired 2026-11-28-34d9c; old records still read
        [VerifySpec] = "Building and running tests", // p0393
        [CheckSpecPremises] = "Checking what the spec rests on", // 2026-09-17-0e79c
        [BootstrapGate] = "Verifying bootstrap files",
        [PublishProjectLanguage] = "Publishing project language",
        [BootstrapDispatch] = "Dispatching bootstrap skill",
        [BootstrapRound] = "Producing bootstrap files",
        [BootstrapRetire] = "Retiring dropped contexts", [MoveMetaDirectory] = "Moving the methodology directory", // + de1eb
        [AnalyzePrDiff] = "Analyzing PR diff",
        [CompilePrReviewFindings] = "Compiling PR review findings",
        [PostPrComments] = "Posting PR review comments",
    };
}
