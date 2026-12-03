using AgentSmith.Server.Services;
using AgentSmith.Server.Services.Catalog;
using AgentSmith.Server.Services.Diagnostics;
using AgentSmith.Server.Services.Config;
using AgentSmith.Server.Services.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// The dashboard's read models: the run trail, the p0388b full-pipeline rail with its
/// decision notes, the per-step markdown artifacts, the catalog contents, the Criteria met
/// figure and the connection diagnostics.
/// </summary>
internal static class DashboardReadersExtensions
{
    internal static IServiceCollection AddDashboardReaders(this IServiceCollection services)
    {
        services.AddSingleton<TrailReader>().AddSingleton<DialogActivityReader>(); // 2026-11-10-d854c
        services.AddSingleton<StepSubAgentLifecycleReader>(); // 2026-10-13-3890e
        services.AddSingleton<SystemBacklogReader>(); // 2026-09-15-9033: was inline in JobsHub
        services.AddSingleton<RunStepAggregatesReader>(); // p0404
        services.AddSingleton<RunRailComposer>(); // p0405
        services.AddSingleton<RunStepsReader>();
        services.AddSingleton<RunDecisionsReader>();
        services.AddSingleton<RunSpecsReader>(); // p0466
        services.AddSingleton<Services.Passes.RunPassesReader>(); // 2026-10-13-9a59f
        services.AddSingleton<RunComputeReader>(); // 2026-10-13-9a59i
        services.AddSingleton<RunSegmentsReader>().AddSingleton<RunParkReader>(); // 2026-10-13-9a59j
        services.AddSingleton<RunStatisticsReader>(); // p0423b
        services.AddSingleton<RunTraceIndexReader>(); // p0423b
        services.AddSingleton<ResultMarkdownReader>();
        services.AddSingleton<PlanMarkdownReader>();
        services.AddSingleton<SpecMarkdownReader>(); // p0390
        services.AddSingleton<AnalyzeMarkdownReader>();
        services.AddSingleton<RunDocumentReader>(); // 2026-11-29-c7c2a: the documents route
        services.AddTransient<Services.Theme.InstallationThemeReader>(); // 2026-12-03-2ab4b: GET /api/theme
        services.AddTransient<Services.Theme.ThemeReadAgent>().AddSingleton<Services.Theme.ThemeReadBody>() // 2026-12-03-2ab4d
            .AddTransient<Services.Theme.ThemeReadRun>();
        // 2026-09-18-84be: the catalog reader stamps WHEN it read the catalog, so the page
        // cannot print a version beside contents of unknown age.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<CatalogContentsReader>();
        services.AddSingleton<IInfraConnectivityProbe, InfraConnectivityProbe>();
        services.AddSingleton<IChatConnectivityProbe, ChatConnectivityProbe>();
        services.AddSingleton<IConnectionDiagnosticsService, ConnectionDiagnosticsService>();
        // 2026-09-14-620e: transient, like the ISandboxLanguageResolver it reads through —
        // a singleton would capture it.
        services.AddTransient<TemplateContextLookup>();
        services.AddTransient<ConnectionDiscoveryReader>(); // 2026-10-02-5f89c
        services.AddTransient<RunCriteriaCounter>();
        services.AddTransient<CriteriaMetAggregator>();
        services.AddTransient<Services.Spend.RunSpendReader>(); // 2026-11-24-0fbfb
        return services;
    }
}
