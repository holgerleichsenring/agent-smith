namespace AgentSmith.Contracts.Commands;

public static partial class CommandModelUse
{
    // The steps where a model runs. The Answer column is what THIS repo parses back —
    // for the master loop it is deliberately not spelled out, because the shape is the
    // master's own output_schema and that declaration lives in the operator-pinned
    // skills catalog, not here.
    private static readonly Dictionary<string, StepModel> Steps = new(StringComparer.Ordinal)
    {
        [CommandNames.ScopeRepos] = new(
            ModelUse.Call, "scope call prompt", "the ticket's size and shape, and a refusal"),
        [CommandNames.AnalyzeCode] = new(
            ModelUse.Call, "project-analyzer-master", "a project map per repo"),
        // 2026-11-18-c8e2c: VerifySpec, CommitAndPR and SelectSpec ask no model — the spec's account is its master's
        // report, and verification runs the build and test stages.
        // p0433: staging registry auth is ONE read-only Scout call — the model reads the
        // matched repo files and emits each package manager's global auth config with
        // token PLACEHOLDERS, never the token itself.
        [CommandNames.SetupRegistryAuth] = new(
            ModelUse.Call, "registry-auth staging prompt", "the auth files to write, with token placeholders"),
        // 2026-09-17-0e79c: one call per spec, on a look of its own, before the master runs.
        [CommandNames.CheckSpecPremises] = new(
            ModelUse.Call, "spec premise-check prompt",
            "per stated premise that no longer holds: the premise, the verdict and the evidence id"),
        [CommandNames.ReviewSpecs] = new(ModelUse.Call, "spec attack brief", "per reviewer: a verdict, cited cuts and findings"),
        // 2026-11-23-933dc: one call for a BLOCKED verdict only; the rules never read its answer.
        [CommandNames.PocCodeScan] = new(ModelUse.Call, "PoC scan explanation prompt", "an explanation of the blocking findings"),
        [CommandNames.BootstrapDocument] = new(
            ModelUse.Call, "contract-classifier-master", "the document type"),
        [CommandNames.BootstrapDiscover] = new(
            ModelUse.Loop, "project-discovery", "components with evidence (schema: discovery)"),
        [CommandNames.BootstrapRound] = new(
            ModelUse.Loop, "project-bootstrap", "context + principles files (schema: bootstrap)"),
        [CommandNames.AgenticMaster] = new(
            ModelUse.Loop, "", "the master's own declared output_schema"),
        [CommandNames.AdminAssistantTurn] = new( // 2026-11-17-f3a8a
            ModelUse.Loop, PipelinePresets.AdminAssistantMaster, "the reply to the admin, with what it drafted"),
        // 2026-11-17-0207a: the series master's loop over the series' facts and acts, when something needs judgement.
        [CommandNames.SeriesMaster] = new(
            ModelUse.Loop, "series-master", "acts on member tickets and a line for the conversation"),
        // 2026-11-25-433fb: the master's notes in place of its older beats, once its thread passed its bound; no tools.
        [CommandNames.CompactSeriesThread] = new(
            ModelUse.Call, "series master notes prompt", "the master's notes: decisions and why, open questions, acts, plan"),
        // 2026-11-24-6811c: the base-merge master resolves what the unions leave and repairs a stage the merge turned red.
        [CommandNames.RefreshBranchBase] = new(
            ModelUse.Loop, "base-merge-master", "whole or not, with the reason a person reads"),
        [CommandNames.VerifySeries] = new( // 2026-11-17-0207d
            ModelUse.Loop, "series-verify-master", "per done criterion: holds or not, with what showed it"),
        [CommandNames.SubstantiateFindings] = new(
            ModelUse.Call, "finding refutation prompt", "per-finding: substantiated, with a quote"),
        // 2026-08-30-c6ec: the client call sites are read by a model, not by a parser —
        // one read-only call over the declared consumer checkouts.
        [CommandNames.AccountSurfaceDifference] = new(
            ModelUse.Call, "client call-site prompt", "per call site: the operation and the properties it sends and reads"),
        // 2026-12-03-2ab4d: one vision call on the admin agent, asked once more with the theme rule's problems quoted.
        [CommandNames.ReadThemeFromImages] = new(
            ModelUse.Call, "theme read prompt", "a whole DESIGN.md whose frontmatter holds the screenshots' app-* colours"),
    };

    // Everything else a preset can execute. Listed by name rather than assumed, so a new
    // step is unclassified until someone says which side of the line it is on.
    private static readonly HashSet<string> Deterministic = new(StringComparer.Ordinal)
    {
        CommandNames.DeriveSpec, // 2026-11-19-6b0ba: stand-ins in code; the coding master writes the spec
        CommandNames.VerifySpec, CommandNames.SelectSpec, CommandNames.CommitAndPR, // 2026-11-18-c8e2c
        CommandNames.LoadCatalog, CommandNames.PipelineNameInitializer, CommandNames.FetchTicket,
        CommandNames.CheckoutSource, CommandNames.TryCheckoutSource, CommandNames.AcquireSource,
        CommandNames.RunConfigPreflight, CommandNames.RunPreflight,
        CommandNames.EnsurePrerequisites, CommandNames.ProbeTarget, CommandNames.MaterializeReferenceSets,
        CommandNames.BootstrapCheck, CommandNames.BootstrapGate,
        CommandNames.LoadCodingPrinciples, CommandNames.LoadMemoryIndex, CommandNames.LoadContext,
        CommandNames.LoadDesignSystem,
        CommandNames.LoadSkills, CommandNames.LoadSwagger, CommandNames.LoadCachedCodeMap,
        CommandNames.GroundSpecDialog,
        CommandNames.PublishProjectLanguage, CommandNames.SessionSetup,
        CommandNames.SpecHandback, CommandNames.SpecGate, CommandNames.SpecSequence,
        CommandNames.MasterOpenQuestions, CommandNames.CommitSpecWork,
        CommandNames.WriteSpecRecord, CommandNames.BootstrapDispatch,
        CommandNames.BootstrapRetire, CommandNames.MoveMetaDirectory,
        CommandNames.StaticPatternScan, CommandNames.GitHistoryScan, CommandNames.DependencyAudit,
        CommandNames.SecurityTrend, CommandNames.SpawnNuclei, CommandNames.SpawnSpectral,
        CommandNames.SpawnZap, CommandNames.AnalyzePrDiff,
        CommandNames.MergeMasterFindings, CommandNames.CollectMasterFindings,
        CommandNames.CompilePrReviewFindings, CommandNames.CollectSpecDialogReply,
        CommandNames.PlanFiling, CommandNames.FileTickets, // 2026-11-17-5701b
        CommandNames.OpenSeriesRun, CommandNames.ReadSeries, CommandNames.PostSeriesStatus, // 2026-11-17-0207a
        CommandNames.OpenTicketSeries, // 2026-11-25-96aea
        CommandNames.DeliverSeries, // 2026-11-24-f9c5e
        CommandNames.CloseTicket, CommandNames.ReopenTicket, CommandNames.StartTicket, // 2026-11-17-e061a, e061b
        CommandNames.ApplyConfigChanges, CommandNames.WriteSecret, CommandNames.WriteProjectSecrets, CommandNames.ApplyRepair, // 2026-11-17-f3a8c, f3a8d, 2026-11-29-c7c2f
        CommandNames.AmendTicket, CommandNames.PostTicketComments, // 2026-11-17-e061c
        CommandNames.RetargetPullRequests, // 2026-11-17-9a39c
        CommandNames.WriteRunResult, CommandNames.DeliverFindings, CommandNames.DeliverOutput,
        CommandNames.SecuritySnapshotWrite, CommandNames.PostPrComments,
        CommandNames.InitCommit, CommandNames.PrCrossLink, CommandNames.InitComplete, CommandNames.CleanupWorkBranches, CommandNames.CompletePullRequests, CommandNames.DeployToEnvironment, CommandNames.PocIntake, CommandNames.PocSourceCommit, CommandNames.PocPipelineBuild, CommandNames.PocTargetInstall, CommandNames.WritePocVariables, CommandNames.SealPocVariables, CommandNames.GitOpsCommit, CommandNames.PocRolloutFollow, CommandNames.PocAct, CommandNames.PocExtend, CommandNames.PocTransfer, CommandNames.PocRemove, CommandNames.PurgePocUploads,
        CommandNames.RatifyScanContract, CommandNames.AccountScanCoverage,
    };
}
