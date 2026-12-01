using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.Skills;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.TestHelpers;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.PipelineHarness.Composition;

/// <summary>
/// p0199: runs one pipeline preset end-to-end through <see cref="IPipelineExecutor"/>,
/// resolved from the real composition. Mirrors the context seeding
/// <c>ExecutePipelineUseCase</c> performs without going through the catalog
/// resolver / network bootstrap — handler chain is the same, the outer use
/// case wiring is not what this harness asserts on.
/// </summary>
public sealed class PipelineRunner(IServiceProvider services)
{
    public RepoConnection? RepoOverride { get; set; }

    /// <summary>p0416: the agent the run is driven by — set it to an
    /// <c>external_worker</c> agent to have every model call answered by an external
    /// agent CLI instead of a provider. Unset keeps the default provider-shaped agent.</summary>
    public AgentConfig? AgentOverride { get; set; }

    /// <summary>p0331: multi-repo project shape for the ScopeRepos narrowing
    /// tests. Wins over <see cref="RepoOverride"/> when set.</summary>
    public IReadOnlyList<RepoConnection>? ReposOverride { get; set; }

    /// <summary>2026-10-12-6bfaa: the project's sandbox block — per-language images among it.</summary>
    public SandboxConfig? SandboxOverride { get; set; }

    /// <summary>
    /// 2026-09-13-84c0: what this project is built after, per context. The runner composes
    /// its ResolvedProject in code rather than reading the fixture's projects: block, so a
    /// template declared in YAML would never reach a run — this is where one is declared.
    /// </summary>
    public IReadOnlyList<ProjectTemplate>? TemplatesOverride { get; set; }

    /// <summary>2026-12-01-bfd2a: the composed project's name, for a step that checks the run is its PoC's project's.</summary>
    public string? ProjectName { get; set; }

    /// <summary>The RunId seeded into the last built context — lets a test read
    /// the run's cached result.md/plan.md back out of the artifact store.</summary>
    public string? LastRunId { get; private set; }

    /// <summary>p0331: the PipelineContext of the last run — lets a test assert
    /// on seam keys (Repos narrowing, RepoScopeRationale, OpenedPullRequests).</summary>
    public PipelineContext? LastContext { get; private set; }

    /// <summary>
    /// p0199c: lets a docker-tier test point ContextKeys.SourcePath at a
    /// real host-side directory (typically the per-test working copy). The
    /// api-security-scan preset's TryCheckoutSource then takes the CLI-
    /// override branch instead of trying to host-clone the bind-mounted
    /// file:///bare-remotes/... URL (which only exists inside the sandbox).
    /// </summary>
    public string? SourcePathOverride { get; set; }

    /// <summary>
    /// p0199e: lets a docker-tier legal-analysis test point ContextKeys.
    /// SourceFilePath at a real fixture document (LegalFixture/inbox/...).
    /// Default seeds a throwaway txt blob in the temp dir, which is fine
    /// for the fast tier but masks shape mismatches the docker tier wants
    /// to surface (markitdown reads a real file, BootstrapDocument emits
    /// non-stub markdown).
    /// </summary>
    public string? SourceFilePathOverride { get; set; }

    /// <summary>
    /// p0199f: lets the docker-tier api-security-scan passive-mode test
    /// pre-seed ContextKeys.Repository with a host-side scratch directory.
    /// TryCheckoutSource WarnPassive does NOT clear Repository (only
    /// updates source_available), so the seed survives the fail-soft and
    /// AgenticMaster + FilesystemToolHost get a real LocalPath to scope
    /// writes inside. Production passive runs would need the same shape;
    /// closing that systemically is out of p0199f scope (see decisions/
    /// p0199f.yaml).
    /// </summary>
    public string? PassiveRepositoryLocalPath { get; set; }

    /// <summary>
    /// p0199f: lets the docker-tier api-security-scan passive-mode test
    /// point ContextKeys.ApiTarget at a real live HTTP endpoint (the
    /// per-test StubApiTargetHost Kestrel server). Default keeps the fast-
    /// tier stub URL so other presets are unaffected.
    /// </summary>
    public string? ApiTargetOverride { get; set; }

    /// <summary>
    /// p0199f: parallel override for ContextKeys.SwaggerPath. LoadSwagger resolves URLs
    /// via the stubbed ISwaggerProvider in the harness, so the test still parses the
    /// synthetic spec; the override keeps the context value honest (a real URL).
    /// </summary>
    public string? SwaggerPathOverride { get; set; }

    /// <summary>
    /// p0315d: mirrors the ContextKeys.NeedsClarificationStatus seed
    /// SpawnPipelineRunsUseCase performs from the trigger config, so a test driving a
    /// spec can assert the clarification park moves the ticket into this native
    /// status. Unset → not seeded (production's "park not configured" degrade).
    /// </summary>
    public string? NeedsClarificationStatus { get; set; }

    /// <summary>
    /// 2026-11-18-d6d2a / 550aa: DoneStatus and FailedStatus are the project trigger's done_status and
    /// failed_status, where the run reads them. Unset → none (a blank done_status is no status).
    /// </summary>
    public string? DoneStatus { get; set; }

    public string? FailedStatus { get; set; }

    /// <summary>2026-10-26-bdd0d: request-context entries a launcher would carry, seeded as they are.</summary>
    public Dictionary<string, object> RequestContext { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// p0326: seeds ContextKeys.InlineTicket INSTEAD of the stub TicketId,
    /// mirroring the demo's PipelineRequest shape (trackerless run) so the
    /// harness proves FetchTicket's inline materialization drives the real
    /// coding preset end-to-end.
    /// </summary>
    public Contracts.Models.InlineTicket? InlineTicket { get; set; }

    /// <summary>2026-11-17-023fa: the project's merge block; null is every default.</summary>
    public MergePolicyConfig? MergeOverride { get; set; }

    /// <summary>2026-11-25-9992i: the project's review; end when not set.</summary>
    public ReviewMode Review { get; set; } = ReviewMode.End;

    public async Task<CommandResult> RunAsync(string presetName, CancellationToken ct = default)
    {
        var executor = services.GetRequiredService<IPipelineExecutor>();
        var preset = PipelinePresets.TryResolve(presetName)
            ?? throw new InvalidOperationException($"Unknown preset '{presetName}'");

        var project = BuildProject(presetName);
        var context = BuildContext(presetName, project);
        LastContext = context;
        // p0427: ExecutePipelineUseCase opens the run scope in production; the harness
        // enters the executor directly, so it opens the same one. Without it the ambient
        // run id is null and everything keyed on it — events, the run trace — is dropped.
        var runContext = services.GetRequiredService<AgentSmith.Contracts.Events.IRunContextAccessor>();
        using var runScope = runContext.BeginScope(LastRunId!);
        // 2026-11-17-7c9bc: and the run's call ledger beside it, as production does.
        var recordedCalls = new AgentSmith.Contracts.Events.RecordedCallLedger();
        using var callsScope = runContext.BeginRecordedCallsScope(recordedCalls);
        AgentSmith.Application.Services.RecordedCallAttach.To(context, recordedCalls);
        return await executor.ExecuteAsync(preset, project, context, ct);
    }

    private ResolvedProject BuildProject(string presetName)
    {
        var agent = AgentOverride ?? new AgentConfig { Type = "claude", Model = "sonnet" };
        return new ResolvedProject
        {
            Name = ProjectName ?? string.Empty,
            Repos = ReposOverride?.ToList() ?? [RepoOverride ?? BuildRepo()],
            Templates = TemplatesOverride?.ToList() ?? [],
            Tracker = new TrackerConnection { Type = TrackerType.GitHub, Url = "https://stub.test" },
            // 2026-11-18-d6d2a / 550aa: done_status and failed_status live on the project's trigger, where the run reads them.
            GithubTrigger = FailedStatus is null && DoneStatus is null ? null
                : new WebhookTriggerConfig { FailedStatus = FailedStatus, DoneStatus = DoneStatus ?? string.Empty },
            Agent = agent,
            Pipeline = presetName,
            Sandbox = SandboxOverride,
            Merge = MergeOverride ?? new MergePolicyConfig(), Review = Review, // 2026-11-17-023fa, 2026-11-25-9992i
            // p0199c: leave CodingPrinciplesPath unset so LoadCodingPrinciplesHandler
            // resolves the default `.codeably/principles.md` AND keeps the
            // nested per-context fallback (`.codeably/contexts/<name>/coding-
            // principles.md`) active. A non-default path disables the fallback,
            // which surfaced as "DomainRules not found" on the docker tier where
            // the fixture only ships the nested variant.
        };
    }

    // Url present so SandboxLanguageResolver runs the REAL remote-discovery
    // path (reads the stub context.yaml via StubSourceProvider) instead of
    // short-circuiting to the synthetic default. Without it the fast tier
    // never exercises discovery / per-context handlers (Install, Test) — the
    // gap that let the p0202 EnsurePrerequisites no-op slip through. Type stays
    // Local so CheckoutSource still trusts the bind mount (keys on Type).
    private static RepoConnection BuildRepo() =>
        new() { Name = "primary", Type = RepoType.Local, Path = "/tmp", Url = "https://stub.test/primary" };

    private PipelineContext BuildContext(string presetName, ResolvedProject project)
    {
        var pipeline = new PipelineContext();
        // p0199c: CodingPrinciplesPath left null so LoadCodingPrinciplesHandler resolves
        // the default (.codeably/principles.md) AND keeps the nested per-context fallback
        // active for fixtures that ship principles only under .codeably/contexts/<name>/.
        // A non-default value disables the fallback path — that is how the add-a-feature
        // scenario failed on the docker tier until this seed was relaxed.
        // 2026-09-25-a7e8: the preset name IS the concept value, exactly as in production,
        // where PipelineNameInitializer publishes the resolved name verbatim. The harness
        // translated it through a map of its own that existed for one entry — the preset
        // without a declared concept value borrowed another's — and p0393 collapsed both
        // onto `code`, leaving nothing to translate — and a map production does not apply
        // is a fidelity gap waiting to reopen.
        var resolved = new ResolvedPipelineConfig(
            presetName, project.Agent,
            PipelinePresets.GetDefaultSkillsPath(presetName),
            CodingPrinciplesPath: null);

        SeedRequired(pipeline, project, resolved, presetName);
        SeedPresetSpecific(pipeline);
        return pipeline;
    }

    private void SeedRequired(
        PipelineContext pipeline, ResolvedProject project,
        ResolvedPipelineConfig resolved, string presetName)
    {
        pipeline.Set(ContextKeys.ResolvedPipeline, resolved);
        // p0239: ContextKeys.PipelineName mirrors production's ExecutePipelineUseCase,
        // which sets it to request.PipelineName — the PRESET name, NOT the concept-
        // vocabulary value. The keystone (CommitAndPRHandler → ExpectsCodeChanges /
        // ExpectsGreenTests) keys off the preset name; seeding a translated value here
        // once bypassed the coding keystone in the fast tier. The pipeline_name CONCEPT
        // is a separate channel, written by PipelineNameInitializerHandler from
        // ResolvedPipelineConfig.PipelineName.
        pipeline.Set(ContextKeys.PipelineName, presetName);
        AgentSmith.Application.Services.InitRunSeed.Apply(pipeline, presetName); // 2026-11-17-713ea: as ExecutePipelineUseCase
        pipeline.Set(ContextKeys.AgentConfig, project.Agent);
        pipeline.Set(ContextKeys.Headless, true);
        SeedTicketIdentity(pipeline);
        pipeline.Set<IReadOnlyList<RepoConnection>>(ContextKeys.Repos, project.Repos);
        SeedSourceAndRepository(pipeline);
        pipeline.Set(ContextKeys.SourceUrl, "git://stub");
        LastRunId = "harness-" + Guid.NewGuid().ToString("N")[..8];
        pipeline.Set(ContextKeys.RunId, LastRunId);
        pipeline.Set(ContextKeys.ConceptVocabulary, RunStateConceptsTestFactory.FallbackMinimal);
        // p0205: mirror the binding ExecutePipelineUseCase sets after the catalog
        // resolver runs, so the visible LoadCatalog first step exercises its real
        // path (the resolver/network bootstrap itself stays out of the harness).
        pipeline.Set(ContextKeys.CatalogResolution, new Contracts.Models.CatalogResolution(
            "/catalog", "harness", SkillsSourceMode.Default, "https://stub.test/catalog", FromCache: true));
    }

    // p0326: an inline-ticket run carries NO TicketId (exactly like the demo's
    // request); every other run keeps the legacy stub ticket id.
    private void SeedTicketIdentity(PipelineContext pipeline)
    {
        if (InlineTicket is not null)
        {
            pipeline.Set(ContextKeys.InlineTicket, InlineTicket);
            return;
        }
        pipeline.Set(ContextKeys.TicketId, new TicketId(TicketIdOverride ?? "1"));
    }

    /// <summary>2026-11-28-db88a: the ticket the run works — "1" unless a test runs several tickets of a series.</summary>
    public string? TicketIdOverride { get; set; }

    // p0199f: passive mode pre-seeds Repository (with a real scratch dir
    // FilesystemToolHost can write into) and leaves SourcePath unset so
    // TryCheckoutSource's WarnPassive path runs and source_available stays
    // false — BootstrapGate's conditional skip on api-scan is the
    // falsifiability anchor. Source mode seeds SourcePath at the per-test
    // working copy and lets TryCheckoutSource publish Repository itself.
    private void SeedSourceAndRepository(PipelineContext pipeline)
    {
        if (PassiveRepositoryLocalPath is not null)
        {
            pipeline.Set(ContextKeys.Repository,
                new Repository(new BranchName("(passive)"), PassiveRepositoryLocalPath));
            return;
        }
        // An explicit source path must exist, so none is invented: without an override
        // the run resolves its source from the primary repo, as a CLI run without
        // --source-path does.
        if (SourcePathOverride is not null)
            pipeline.Set(ContextKeys.SourcePath, SourcePathOverride);
    }

    private void SeedPresetSpecific(PipelineContext pipeline)
    {
        if (NeedsClarificationStatus is not null)
            pipeline.Set(ContextKeys.NeedsClarificationStatus, NeedsClarificationStatus);
        foreach (var (key, value) in RequestContext) pipeline.Set(key, value);
        pipeline.Set(ContextKeys.SourceFilePath, SourceFilePathOverride ?? CreateLegalStubFile());
        pipeline.Set(ContextKeys.SwaggerPath, SwaggerPathOverride ?? "https://stub.test/swagger.json");
        pipeline.Set(ContextKeys.ApiTarget, ApiTargetOverride ?? "https://stub.test");
    }

    private static string CreateLegalStubFile()
    {
        var legalTempPath = Path.Combine(
            Path.GetTempPath(), $"agentsmith-harness-legal-{Guid.NewGuid():N}.txt");
        File.WriteAllText(legalTempPath, "Stub legal document content.");
        return legalTempPath;
    }
}
