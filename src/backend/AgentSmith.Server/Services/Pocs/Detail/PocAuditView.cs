using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Pocs.Detail;

/// <summary>2026-11-23-c81ed: one entry of a PoC's audit trail — when, who, what (PocActs), why, and in which run.
/// 2026-12-02-29a3b: and the revision its event named, so the revision page lists it and the Overview lists the rest.</summary>
internal sealed record PocAuditView(DateTimeOffset At, string Actor, string Act, string? Reason, string? RunId)
{
    public int? Revision { get; init; }

    public static PocAuditView Of(PocAuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new PocAuditView(new DateTimeOffset(entry.AtTicks, TimeSpan.Zero), entry.Actor, entry.Act, entry.Reason, entry.RunId)
        {
            Revision = entry.Revision,
        };
    }
}
