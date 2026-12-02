using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Infrastructure.Persistence.Extensions;

/// <summary>
/// 2026-10-02-5ab2a: the server's state that must survive a Redis flush or restart, held in the
/// database. Server-only and chained after the relational persistence, so it replaces the core's
/// in-memory and disk defaults the CLI keeps.
/// </summary>
public static class ServerStateExtensions
{
    public static IServiceCollection AddServerState(this IServiceCollection services)
    {
        services.AddScoped<ConnectionDiscoveryRepository>();
        services.AddScoped<PendingClarificationRepository>(); // 2026-10-02-5ab2d
        services.AddScoped<WebhookLastSeenRepository>().AddSecretStore(); // 2026-10-02-5ab2e, 2026-11-17-f3a8d
        // 2026-10-08-0781: the rework nudge queue and its ledger.
        services.AddScoped<ReworkNudgeRepository>().AddScoped<ReworkLedgerRepository>();
        services.AddScoped<ModelRunWaitClock>(); // 2026-11-22-d434b: the series reads a run waiting for its model place
        services.AddScoped<AgentSmith.Contracts.Sweep.ISweepCursors, SweepCursorStore>(); // 2026-10-08-9e6e
        services.AddScoped<PrSweepStore>(); // 2026-10-08-10b0
        // 2026-10-13-9a59b: the pull-request review records.
        services.AddScoped<PrReviewRecordRepository>().AddScoped<PrReviewRecordWriter>().AddScoped<NamedPullRequestReader>();
        services.AddScoped<PullRequestMergeSaidReader>(); // 2026-11-23-0219
        services.AddScoped<AgentSmith.Contracts.Reviews.IPrReviewRecordReader>(sp => sp.GetRequiredService<PrReviewRecordRepository>());
        services.AddScoped<RunRetryRequestRepository>(); // 2026-10-13-9a59n
        services.AddScoped<DeployRecordRepository>(); // 2026-11-18-3863f
        services.AddScoped<PocRepository>().AddScoped<PocAuditRepository>().AddScoped<PocImageRepository>().AddScoped<PocNamingRepository>() // 2026-11-23-933da, b518c, b518d
            .AddScoped<PocMakerRepository>(); // 2026-12-01-9351b
        services.AddScoped<PocImportRepository>().AddScoped<PocGitOpsRepository>().AddScoped<PocRolloutRepository>().AddScoped<PocActRepository>().AddScoped<PocRunGateRepository>().AddScoped<PocIntakeRepository>().AddScoped<PocScanRepository>().AddScoped<PocBuildRepository>().AddScoped<PocVariableRepository>().AddScoped<PocLifetimeRepository>().AddScoped<PocUploadPurgeRepository>().AddScoped<PocRemovalRepository>().AddScoped<PocLifetimeRunRepository>().AddScoped<PocScanStepRepository>(); // 933db, 933dc, 933dd, 933dg, c81ee
        services.RemoveAll<IReworkNudges>().RemoveAll<IReworkWatermark>();
        services.AddSingleton<DbReworkNudges>();
        services.AddSingleton<IReworkNudges>(sp => sp.GetRequiredService<DbReworkNudges>());
        services.AddSingleton<IReworkWatermark>(sp => sp.GetRequiredService<DbReworkNudges>());
        services.TryAddSingleton(TimeProvider.System);
        services.RemoveAll<IConnectionRepoSnapshot>().RemoveAll<IConnectionRepoSnapshotStore>();
        services.AddSingleton<DbConnectionRepoSnapshot>();
        services.AddSingleton<IConnectionRepoSnapshot>(sp => sp.GetRequiredService<DbConnectionRepoSnapshot>());
        return services.AddSingleton<IConnectionRepoSnapshotStore>(sp => sp.GetRequiredService<DbConnectionRepoSnapshot>());
    }
}
