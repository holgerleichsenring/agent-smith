using AgentSmith.Application.Models;
using AgentSmith.Application.PipelineDataFlows;
using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Claim;
using AgentSmith.Application.Services.Lifecycle;
using AgentSmith.Application.Services.Pricing;
using AgentSmith.Application.Services.Prompts;
using AgentSmith.Application.Services.Resume;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Application.Services.Triggers;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pipeline;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pipeline;

/// <summary>
/// Pipeline-execution feature-set: executor + its step/error/sandbox/command-list collaborators, data-flow resolver +
/// per-preset declarations, sandbox + image resolvers, lifecycle coordinator default, prompt builder, sandbox
/// file-reader factory, project resolver + spawn use-case, and the IntentParser binding.
/// </summary>
public static class PipelineExecutionExtensions
{
    public static IServiceCollection AddPipelineExecution(this IServiceCollection services)
    {
        services.AddTransient<IIntentParser>(sp => new LlmIntentParser(
            sp.GetRequiredService<IChatClientFactory>(),
            sp.GetRequiredService<IConfigurationLoader>(),
            new AgentConfig { Type = "claude" },
            sp.GetRequiredService<IRunContextAccessor>(),
            sp.GetRequiredService<ILogger<LlmIntentParser>>()));
        services.AddTransient<ICommandContextFactory, CommandContextFactory>();
        services.AddTransient<PipelineCommandList>();
        services.AddTransient<IPipelineStepRunner, PipelineStepRunner>();
        services.AddTransient<IPipelineErrorHandler, PipelineErrorHandler>();
        services.TryAddSingleton<IUnmovedTicketStore, Persistence.InMemoryUnmovedTicketStore>();
        services.AddTransient<Lifecycle.UnmovedTicketReport>();
        services.AddTransient<IPipelineSandboxCoordinator, PipelineSandboxCoordinator>().AddTransient<SandboxRelease>().AddSingleton<Secrets.AskedSecretNames>() // 9a59i, 9992b:
            .AddTransient<WorkspaceGroupPlanner>().AddTransient<WorkspaceRestart>().AddTransient<WorkspaceCheckpoint>().AddTransient<WorkspaceRepoRestore>();
        // p0201: liveness supervisor. No-op default; Server overrides in DockerSandboxRegistrations.
        services.AddTransient<ISandboxLivenessSupervisor, NoOpSandboxLivenessSupervisor>();
        services.AddPipelineExecutor();
        services.AddResumeServices();
        // p0356: the sandbox toolchain probe feeding the master's capability line.
        services.AddTransient<ISandboxToolchainProbe, SandboxToolchainProbe>();
        services.TryAddSingleton<ICapacityQueue, Spawning.NoOpCapacityQueue>();
        services.AddSingleton<IStepDataFlow, CodeDataFlow>(); // p0393
        services.AddSingleton<IStepDataFlow, InitProjectDataFlow>(); services.AddSingleton<IStepDataFlow, BranchCleanupDataFlow>(); services.AddSingleton<IStepDataFlow, RefreshBaseDataFlow>(); services.AddSingleton<IStepDataFlow, DeployDataFlow>(); services.AddSingleton<IStepDataFlow, PocDeployDataFlow>(); services.AddSingleton<IStepDataFlow, PocTargetInstallDataFlow>(); services.AddSingleton<IStepDataFlow, PocVariablesDataFlow>(); services.AddSingleton<IStepDataFlow, PocStopDataFlow>(); services.AddSingleton<IStepDataFlow, PocStartDataFlow>(); services.AddSingleton<IStepDataFlow, PocRollbackDataFlow>(); services.AddSingleton<IStepDataFlow, PocApplyDataFlow>(); services.AddSingleton<IStepDataFlow, PocDeleteDataFlow>(); services.AddSingleton<IStepDataFlow, PocRemoveDataFlow>(); services.AddSingleton<IStepDataFlow, PocExtendDataFlow>(); services.AddSingleton<IStepDataFlow, PocTransferDataFlow>(); services.AddSingleton<IStepDataFlow, PocUploadPurgeDataFlow>(); services.AddSingleton<IStepDataFlow, ThemeReadDataFlow>(); // 713ec, 023fb, 933db, 933dd, 2ab4d
        services.AddSingleton<IStepDataFlow, SecurityScanDataFlow>();
        services.AddSingleton<IStepDataFlow, ApiSecurityScanDataFlow>();
        services.AddSingleton<IStepDataFlow, MadDiscussionDataFlow>().AddSingleton<IStepDataFlow, LegalAnalysisDataFlow>().AddSingleton<IStepDataFlow, PrReviewDataFlow>();
        services.AddSingleton<IStepDataFlow, SpecDialogDataFlow>().AddSingleton<IStepDataFlow, SpecDeriveDataFlow>().AddSingleton<IStepDataFlow, FileDataFlow>().AddSingleton<IStepDataFlow, SeriesRunDataFlow>().AddSingleton<IStepDataFlow, SeriesVerifyDataFlow>() // bdd0a, 5701b
            .AddSingleton<IStepDataFlow, AdminTurnDataFlow>().AddSingleton<IStepDataFlow, ConfigDataFlow>().AddSingleton<IStepDataFlow, SecretDataFlow>().AddSingleton<IStepDataFlow, ProjectSecretsDataFlow>().AddSingleton<IStepDataFlow, RepairDataFlow>().AddSingleton<IStepDataFlow, CloseDataFlow>().AddSingleton<IStepDataFlow, ReopenDataFlow>().AddSingleton<IStepDataFlow, StartDataFlow>() // e061a-b
            .AddSingleton<IStepDataFlow, AmendDataFlow>().AddSingleton<IStepDataFlow, CommentDataFlow>().AddSingleton<IStepDataFlow, RetargetDataFlow>().AddSingleton<IStepDataFlow, MergeGreenDataFlow>(); // e061c, 9a39c, 3435b
        services.AddSingleton<IStepDataFlowResolver, StepDataFlowResolver>();
        services.AddOptions<PipelineDataFlowConfig>().Configure<AgentSmithConfig>(
            (opts, config) => opts.Enforce = config.PipelineDataFlow.Enforce);
        services.AddScoped<DataFlowReadGate>();
        services.AddSingleton<SandboxSpecBuilder>();
        services.AddSandboxResourceResolution();
        // p0269a: default capacity probe — admits everything. The Server composition
        // replaces it with the Kubernetes / Docker probe for the selected backend.
        // TryAdd so a composition that DOES register a real backend probe wins.
        services.TryAddSingleton<ISandboxCapacityProbe, UnboundedCapacityProbe>();
        // p0355: default corpse reaper — nothing to reap (no pod backend). The
        // Kubernetes backend swaps in the real pod sweep. TryAdd so that wins.
        services.TryAddSingleton<ISandboxCorpseReaper, NoOpSandboxCorpseReaper>();
        services.AddAgentImageResolution();
        services.AddSingleton<ISandboxSecretsResolver, SandboxSecretsResolver>();
        // p0270a: the single config resolution pass — owns timeout + cost-cap
        // resolution and composes the resolvers above, so the run path and the
        // dashboard read one materialized resolution.
        services.AddSingleton<Configuration.IConfigResolver, Configuration.ConfigResolutionPass>();
        services.AddTransient<ISandboxLanguageResolver, SandboxLanguageResolver>()
            .AddTransient<ContextBranchLocator>().AddTransient<ContextYamlRemoteReader>().AddTransient<RemoteBootstrapProbe>();
        services.AddTransient<ISourceConfigOverrider, SourceConfigOverrider>();
        services.AddSingleton<IPipelineConfigResolver, PipelineConfigResolver>();
        // p0401: one meter per host, injected — the instrument set is a service, not
        // a process-wide fact.
        services.AddSingleton<Metrics.AgentSmithMetrics>();
        services.AddSingleton<ProjectResolver>();
        services.AddSingleton<IEnvelopeProjectResolver>(sp => sp.GetRequiredService<ProjectResolver>());
        services.AddTransient<Polling.ITrackerDiscoveryQueryBuilder, Polling.TrackerDiscoveryQueryBuilder>();
        // NB: ISpawnPipelineRunsUseCase is NOT registered here — it depends on
        // ITicketClaimService, a Server-only service (webhook + poller fan-out).
        // Registering it in this shared extension made it unconstructable in the
        // CLI graph; it lives in the Server composition (DispatcherExtensions).
        services.AddTransient<ConceptVocabularyLoader>();
        services.AddTransient<ExecutePipelineUseCase>().AddSingleton<ModelPlaceRelease>().AddSingleton<Lifecycle.ServerStopEnd>(); // 24bd, 6d85c
        services.AddSingleton<IPipelineLifecycleCoordinator, NoOpPipelineLifecycleCoordinator>();
        // Safe default lease so ExecutePipelineUseCase resolves in EVERY composition
        // root (CLI, tests). A ticket-bearing deployment (Server + persistence) swaps
        // in DbActiveRunLease later; the CLI holds no lease. Symmetric to the no-op
        // lifecycle coordinator above — without this the CLI cannot construct the
        // use case at all (DI throws on IActiveRunLease).
        services.AddSingleton<IActiveRunLease, NoOpActiveRunLease>();
        // p0330: safe default for the pre-start cancel gates — without a
        // relational store there is no persisted flag to read. The Server
        // composition swaps in DbRunCancelStateReader.
        services.AddSingleton<IRunCancelStateReader, NoOpRunCancelStateReader>();
        // 2026-10-02-5f89e: the run-row beat; the Server swaps in DbRunHeartbeat.
        services.AddSingleton<IRunHeartbeat, NoOpRunHeartbeat>().AddSingleton<RunHeartbeatPump>();
        services.AddSingleton<IRunStartClaim, NoOpRunStartClaim>().AddSingleton<RunStartGate>(); // 2026-10-02-5ab2b
        // p0200: per-run CTS registry powers the cancel endpoint + watchdog.
        services.AddSingleton<IRunCancellationRegistry, RunCancellationRegistry>();
        services.AddSingleton<AgentPromptBuilder>();
        services.AddSingleton<IBundledModelPriceList, BundledModelPriceList>();
        services.AddSingleton<IModelPricingResolver, ModelPricingResolver>();
        services.AddSingleton<ISandboxFileReaderFactory, SandboxFileReaderFactory>();
        services.AddSingleton<IPipelineToolPolicy, AllHostsActivePolicy>();
        services.AddSingleton<IToolKit, ToolKit>();
        return services;
    }
}
