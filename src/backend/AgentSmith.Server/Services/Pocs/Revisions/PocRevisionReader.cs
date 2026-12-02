using System.Security.Claims;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>
/// 2026-11-23-933dc: one revision of a PoC for its page. The route already admitted the caller to the PoC (2026-12-01-9351b: PocRouteAccess), so
/// a caller who reaches this may read it; may_overrule is true only for a holder of pocs.overrule when the revision is
/// the latest, blocked, and every block is a vulnerability — why_not names the first that fails.
/// </summary>
internal sealed class PocRevisionReader(
    PocRepository pocs, PocScanRepository revisions, PocOverruleRule rule, ProjectAccess access, PocRunGate gate,
    PocScanFactsReader scans, PocAuditRepository audit, TicketProjects projects)
{
    public const string NeedsOverrule = "a holder of pocs.overrule who can read this PoC's runs can lift this block";
    private static readonly string[] Overrule = [Permissions.PocsOverrule];

    public async Task<PocRevisionAnswer?> ReadAsync(ClaimsPrincipal user, long pocId, int revision, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc || await revisions.RowAsync(pocId, revision, ct) is not { } found)
            return null;
        var (row, latest) = found;
        var whyNot = rule.WhyNot(row, latest)
            ?? (!access.Enforcing || access.HoldsEverywhere(user, Overrule) ? null : NeedsOverrule);
        return new PocRevisionAnswer(poc.Id, poc.Name, row.Number, latest, row.State, row.RunId, row.CommitSha,
            PocScanVerdict.FromJson(row.VerdictJson), row.Explanation, whyNot is null, whyNot)
        {
            BlockedStage = row.BlockedStage, ImageVerdict = PocScanVerdict.FromJson(row.ImageVerdictJson), Digest = row.Digest,
            PipelineUrl = row.PipelineUrl, UploadedAt = row.CreatedAt, RolloutState = row.RolloutState, // 2026-12-01-7cfbc
            RolloutAt = row.RolloutAtTicks is { } at ? new DateTimeOffset(at, TimeSpan.Zero) : null, LiveRunId = await gate.LiveRunAsync(poc, ct),
            Title = poc.Title, // 2026-12-01-b518d
            Scans = (await scans.OfAsync([row], ct))[row.Number], // 2026-12-02-765fe
            Audit = [.. (await audit.ListAsync(poc.Id, ct)).Where(e => e.Revision == row.Number).Select(Detail.PocAuditView.Of)], // 29a3b
            // 2026-12-02-d593: the stepper links the address on the revision the PoC runs only.
            Current = row.Number == poc.Revision, LiveUrl = row.LiveUrl, Url = row.Number == poc.Revision ? await UrlAsync(poc, ct) : null,
        };
    }

    private async Task<string?> UrlAsync(Poc poc, CancellationToken ct)
    {
        if (poc.State != PocStates.Ready) return null;
        var running = (await pocs.RunningRolloutsAsync([poc.Id], ct)).GetValueOrDefault(poc.Id);
        return PocAddress.UrlOf(poc, PocAddress.HostOf(projects.Config().Pocs, poc), running);
    }
}
