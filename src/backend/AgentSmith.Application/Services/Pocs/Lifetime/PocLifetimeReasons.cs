using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Lifetime;

/// <summary>2026-11-23-c81ee: the audit act and the reason a lifetime case records. 2026-12-02-765fc: one case — 'expired',
/// the deployment deleted and the PoC kept, saying whether its owner saw a reminder.</summary>
public sealed class PocLifetimeReasons
{
    public PocAuditAct Of(string lifetimeCase, bool reminderSeen) => lifetimeCase switch
    {
        PocLifetimeCases.Expiry => new(PocActs.Expired,
            $"deployment deleted on expiry, reminder {(reminderSeen ? "seen" : "not seen")}; the PoC stays"),
        _ => throw new ArgumentOutOfRangeException(nameof(lifetimeCase), lifetimeCase, "not a PoC lifetime case"),
    };
}
