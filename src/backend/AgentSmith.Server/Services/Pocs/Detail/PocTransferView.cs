using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Pocs.Detail;

/// <summary>
/// 2026-12-01-bfd2a: one hand-over of a PoC, as its detail page shows it — the project, who and when, the repo and branch
/// the code went to. The conversation (session and dialog id) is named only to the caller who owns it: nobody else can
/// open it, and a maker sees nothing of the project's side.
/// </summary>
internal sealed record PocTransferView(
    string Project, string By, DateTimeOffset At, string Repo, string Branch, string? SessionId, string? DialogId)
{
    /// <summary>The 'transferred' entries of <paramref name="entries"/>, newest first, for <paramref name="caller"/>'s principal.</summary>
    public static IReadOnlyList<PocTransferView> Of(IEnumerable<PocAuditEntry> entries, string caller) =>
        [.. entries.Where(e => e.Act == PocActs.Transferred).OrderByDescending(e => e.AtTicks)
            .Select(e => (Entry: e, Mark: PocTransferMark.FromJson(e.TransferJson))).Where(x => x.Mark is not null)
            .Select(x => Map(x.Entry, x.Mark!, caller))];

    private static PocTransferView Map(PocAuditEntry entry, PocTransferMark mark, string caller)
    {
        var owns = string.Equals(mark.Owner, caller, StringComparison.Ordinal);
        return new(mark.Project, mark.OwnerName ?? entry.Actor, new DateTimeOffset(entry.AtTicks, TimeSpan.Zero), mark.Repo, mark.Branch,
            owns ? mark.SessionId : null, owns ? mark.DialogId : null);
    }
}
