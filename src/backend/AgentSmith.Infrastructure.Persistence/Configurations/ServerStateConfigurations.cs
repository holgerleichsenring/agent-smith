using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>
/// 2026-10-02-5ab2a: the tables a server keeps ABOUT ITSELF — the callers it has seen and the
/// state it must not lose when Redis is flushed. Grouped like TicketRecordConfigurations, so
/// the context stays at its length limit as later state tables join. 2026-10-25-9324a: and what its runs
/// taught it — the memory ledger, which outlives every run it came from.
/// </summary>
public sealed class ServerStateConfigurations
{
    public void Apply(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfiguration(new ObservedCallerConfiguration()); // 2026-08-26-7a51
        modelBuilder.ApplyConfiguration(new ConnectionDiscoveryConfiguration()); // 2026-10-02-5ab2a
        modelBuilder.ApplyConfiguration(new PendingClarificationConfiguration()); // 2026-10-02-5ab2d
        modelBuilder.ApplyConfiguration(new WebhookLastSeenConfiguration()).ApplyConfiguration(new StoredSecretConfiguration()); // 5ab2e, f3a8d
        modelBuilder.ApplyConfiguration(new ReworkNudgeConfiguration()); // 2026-10-08-0781
        modelBuilder.ApplyConfiguration(new ReworkLedgerConfiguration()); // 2026-10-08-0781
        modelBuilder.ApplyConfiguration(new SweepCursorConfiguration()); // 2026-10-08-9e6e
        modelBuilder.ApplyConfiguration(new PrSweepRepositoryConfiguration()); // 2026-10-08-10b0
        modelBuilder.ApplyConfiguration(new PrSweepStateConfiguration());
        modelBuilder.ApplyConfiguration(new MemoryEvidenceConfiguration()); // 2026-10-25-9324a
        modelBuilder.ApplyConfiguration(new ProjectMemoryConfiguration()); // 2026-11-10-fcd7a
        modelBuilder.ApplyConfiguration(new DeployRecordConfiguration()); // 2026-11-18-3863f
        modelBuilder.ApplyConfiguration(new DataMigrationRecordConfiguration()); // 2026-11-22-747da
        modelBuilder.ApplyConfiguration(new PocConfiguration()).ApplyConfiguration(new PocAuditEntryConfiguration()) // 2026-11-23-933da
            .ApplyConfiguration(new PocRevisionConfiguration()) // 2026-11-23-933db
            .ApplyConfiguration(new PocMakerConfiguration()); // 2026-12-01-9351b
        modelBuilder.ApplyConfiguration(new PersonalAccessTokenConfiguration()); // 2026-11-29-6a82
    }
}
