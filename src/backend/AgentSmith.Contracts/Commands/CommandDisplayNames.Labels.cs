namespace AgentSmith.Contracts.Commands;

/// <summary>
/// p0203: the label table itself — one operator-facing noun phrase per pipeline
/// command. Split from the resolution logic (p0428) the same way CommandModelUse
/// keeps its map beside it: adding a step is a row here, and the file that decides
/// how a name resolves does not grow with the catalogue.
/// </summary>
public static partial class CommandDisplayNames
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        [CommandNames.FetchTicket] = "Fetch ticket", [CommandNames.OpenTicketSeries] = "Open the ticket's series", // 96aea
        [CommandNames.ScopeRepos] = "Scope repositories", // p0331
        [CommandNames.CheckoutSource] = "Check out source",
        [CommandNames.TryCheckoutSource] = "Resolve source",
        [CommandNames.RunConfigPreflight] = "Check configuration", // 2026-11-16-f3fba
        [CommandNames.RunPreflight] = "Check preconditions", // p0428
        [CommandNames.SetupRegistryAuth] = "Set up private-feed credentials",
        [CommandNames.EnsurePrerequisites] = "Prepare environment",
        [CommandNames.ProbeTarget] = "Ask the target", // 2026-09-01-379a
        [CommandNames.MaterializeReferenceSets] = "Carry the uploaded websites", // 2026-10-01-283df
        [CommandNames.BootstrapProject] = "Bootstrap project context",
        [CommandNames.LoadCodeMap] = "Load code map",
        [CommandNames.LoadCodingPrinciples] = "Load coding principles",
        [CommandNames.LoadMemoryIndex] = "Load memory index", // p0380
        [CommandNames.LoadDesignSystem] = "Load design system", // 2026-10-01-283dg
        [CommandNames.LoadContext] = "Load project context",
        [CommandNames.LoadSkills] = "Load skills",
        [CommandNames.AnalyzeCode] = "Analyze codebase",
        [CommandNames.DeriveSpec] = "Derive the specs",
        [CommandNames.SpecHandback] = "Hand the ticket back",
        [CommandNames.ReviewSpecs] = "Review the specs",
        [CommandNames.SpecSequence] = "Plan the spec sequence",
        [CommandNames.SelectSpec] = "Start the spec",
        ["EmptyPlanCheckCommand"] = "Check plan is non-empty", // retired 2026-11-28-34d9c; old records still read
        // p0394a: retired steps, kept by literal name so run records persisted
        // before the retirement still render their trail labels.
        ["GeneratePlanCommand"] = "Generate plan",
        ["PlanOpenQuestionsCommand"] = "Post Plan open questions",
        ["ApprovalCommand"] = "Await approval", // retired 2026-11-28-34d9c; old records still read
        [CommandNames.AgenticExecute] = "Execute plan",
        [CommandNames.AgenticMaster] = "Run master skill", [CommandNames.AdminAssistantTurn] = "Run the admin assistant", [CommandNames.ApplyConfigChanges] = "Apply configuration changes", [CommandNames.WriteSecret] = "Write a secret value", [CommandNames.WriteProjectSecrets] = "Write the project's secret values", [CommandNames.ApplyRepair] = "Apply an admin repair", [CommandNames.ReadThemeFromImages] = "Draft a theme from screenshots", // f3a8a, c, d, c7c2f, 2ab4d
        [CommandNames.LoadCachedCodeMap] = "Load cached code map",
        [CommandNames.GroundSpecDialog] = "Ground the design conversation",
        [CommandNames.CollectSpecDialogReply] = "Collect design reply",
        [CommandNames.PlanFiling] = "Plan the filing", [CommandNames.FileTickets] = "File the tickets", [CommandNames.OpenSeriesRun] = "Open the series run", [CommandNames.ReadSeries] = "Read the series", [CommandNames.SeriesMaster] = "Judge the series", [CommandNames.PostSeriesStatus] = "Report the series", [CommandNames.CompactSeriesThread] = "Compact the master's thread", /* 433fb */ [CommandNames.DeliverSeries] = "Deliver the series", [CommandNames.VerifySeries] = "Check the series", // 0207a, 0207d
        [CommandNames.CloseTicket] = "Close the ticket", // 2026-11-17-e061a
        [CommandNames.ReopenTicket] = "Reopen the ticket", [CommandNames.StartTicket] = "Start the ticket",
        [CommandNames.AmendTicket] = "Record the approved series", [CommandNames.PostTicketComments] = "Post the comments", // e061c
        [CommandNames.RetargetPullRequests] = "Move the pull requests off a landed branch", // 9a39c
        [CommandNames.SpecGate] = "Validate the spec",
        [CommandNames.MasterOpenQuestions] = "Post master open questions",
        [CommandNames.WriteSpecRecord] = "Write spec record",
        [CommandNames.WriteRunResult] = "Write run result",
        [CommandNames.CommitAndPR] = "Create pull request",
        [CommandNames.InitCommit] = "Commit init files",
        [CommandNames.PrCrossLink] = "Cross-link sibling pull requests",
        [CommandNames.InitComplete] = "Complete the init pull requests", [CommandNames.CompletePullRequests] = "Merge the pull requests", [CommandNames.RefreshBranchBase] = "Merge the landed base", [CommandNames.DeployToEnvironment] = "Deliver the version to the environment", [CommandNames.PocIntake] = "Check the PoC archive", [CommandNames.PocCodeScan] = "Scan the PoC for secrets and vulnerabilities", [CommandNames.PocSourceCommit] = "Commit the PoC to its source folder", [CommandNames.PocPipelineBuild] = "Build, scan and push the PoC image", [CommandNames.PocTargetInstall] = "Install the PoC build pipeline", [CommandNames.WritePocVariables] = "Write the PoC variables", [CommandNames.SealPocVariables] = "Seal the PoC secrets", [CommandNames.GitOpsCommit] = "Commit the PoC manifests", [CommandNames.PocRolloutFollow] = "Follow the PoC rollout", [CommandNames.PocAct] = "Check the PoC act", [CommandNames.PocExtend] = "Extend the PoC", [CommandNames.PocTransfer] = "Hand the PoC to a project", [CommandNames.PocRemove] = "Delete the PoC and its data", [CommandNames.PurgePocUploads] = "Purge old PoC uploads", // 023fa, 023fb, 3863c, 933db, 933dc, 933dd, 933dg
        [CommandNames.CleanupWorkBranches] = "Remove finished branches", // 2026-11-17-713ec
        ["GenerateTestsCommand"] = "Generate tests", // retired 2026-11-28-34d9c; old records still read
        ["GenerateDocsCommand"] = "Generate docs", // retired 2026-11-28-34d9c; old records still read
        [CommandNames.Triage] = "Triage ticket",
        ["SwitchSkillCommand"] = "Switch skill", // retired 2026-11-28-34d9c; old records still read
        [CommandNames.SkillRound] = "Skill round",
        [CommandNames.ConvergenceCheck] = "Check convergence",
        [CommandNames.CompileDiscussion] = "Compile discussion",
        [CommandNames.AcquireSource] = "Acquire source document",
        [CommandNames.BootstrapDocument] = "Bootstrap document",
        [CommandNames.DeliverOutput] = "Deliver output",
        [CommandNames.SessionSetup] = "Authenticate API personas",
        [CommandNames.Ask] = "Ask human",
        [CommandNames.CompileKnowledge] = "Compile knowledge base",
        [CommandNames.LoadRuns] = "Load run history",
        [CommandNames.WriteTickets] = "Write tickets",
        [CommandNames.FilterRound] = "Filter round",
        [CommandNames.RunReviewPhase] = "Run review phase",
        [CommandNames.RunFinalPhase] = "Run final phase",
        [CommandNames.PersistWorkBranch] = "Persist work branch",
        [CommandNames.LoadCatalog] = "Load catalog",
        [CommandNames.PipelineNameInitializer] = "Publish pipeline name",
        [CommandNames.BootstrapCheck] = "Check bootstrap files",
        ["RunVerifyPhaseCommand"] = "Run verify phase", // retired 2026-11-28-34d9c; old records still read
        [CommandNames.CommitSpecWork] = "Commit the spec's work",
        [CommandNames.CheckSpecPremises] = "Check the spec's premises", // 2026-09-17-0e79c
        [CommandNames.VerifySpec] = "Build and test", // p0393
        [CommandNames.ReviewSpecDiff] = "Review the spec's diff", // 2026-09-17-042eh
        [CommandNames.BootstrapGate] = "Verify bootstrap files",
        [CommandNames.PublishProjectLanguage] = "Publish project language",
        [CommandNames.BootstrapDispatch] = "Dispatch bootstrap skill",
        [CommandNames.BootstrapDiscover] = "Discover project components",
        [CommandNames.BootstrapRound] = "Produce bootstrap files",
        [CommandNames.BootstrapRetire] = "Retire dropped contexts", [CommandNames.MoveMetaDirectory] = "Move methodology directory", // 2026-11-30-de1eb
        [CommandNames.LoadSwagger] = "Load Swagger spec",
        [CommandNames.SpawnNuclei] = "Run Nuclei scan",
        [CommandNames.SpawnSpectral] = "Run Spectral lint",
        [CommandNames.SpawnZap] = "Run ZAP scan",
        [CommandNames.ApiSecuritySkillRound] = "API security skill round",
        ["CompileFindingsCommand"] = "Compile findings", // retired 2026-11-28-34d9c; old records still read
        [CommandNames.CollectMasterFindings] = "Collect master findings",
        [CommandNames.DeliverFindings] = "Deliver findings",
        ["CompressApiScanFindingsCommand"] = "Compress API scan findings", // retired 2026-11-28-34d9c; old records still read
        [CommandNames.SecuritySkillRound] = "Security skill round",
        [CommandNames.StaticPatternScan] = "Scan for security patterns",
        [CommandNames.GitHistoryScan] = "Scan git history for secrets",
        [CommandNames.DependencyAudit] = "Audit dependencies",
        ["CompressSecurityFindingsCommand"] = "Compress security findings", // retired 2026-11-28-34d9c; old records still read
        [CommandNames.MergeMasterFindings] = "Merge master findings",
        [CommandNames.SecurityTrend] = "Analyze security trends",
        [CommandNames.SecuritySnapshotWrite] = "Write security snapshot",
        [CommandNames.AnalyzePrDiff] = "Analyze PR diff",
        [CommandNames.PrReviewSkillRound] = "PR review skill round",
        [CommandNames.CompilePrReviewFindings] = "Compile PR review findings",
        [CommandNames.PostPrComments] = "Post PR review comments",
        [CommandNames.RatifyScanContract] = "State what the scan looks for",
        [CommandNames.SubstantiateFindings] = "Substantiate findings",
        [CommandNames.AccountScanCoverage] = "Account for scan coverage",
        [CommandNames.AccountSurfaceDifference] = "Account for the surface difference",
    };
}
