using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Pocs.Makers;

/// <summary>
/// 2026-12-01-9351b: who makes a PoC, as its People panel shows it — the owner, the co-makers (each removable by its id),
/// whether the caller may add and remove co-makers (the owner or pocs.admin) and hand the PoC to someone else (pocs.admin),
/// and whether the caller is the owner.
/// </summary>
internal sealed record PocMakersView(
    string OwnerName, IReadOnlyList<PocMakerView> CoMakers, bool MayManage, bool MayChangeOwner, bool YouOwn)
{
    public static PocMakersView Of(Poc poc, bool mayManage, bool mayChangeOwner, string caller)
    {
        ArgumentNullException.ThrowIfNull(poc);
        return new PocMakersView(poc.OwnerName,
            [.. poc.Makers.OrderBy(m => m.AddedAtTicks).ThenBy(m => m.Id).Select(m => new PocMakerView(m.Id, m.Name, m.Principal == caller))],
            mayManage, mayChangeOwner, poc.Owner == caller);
    }
}
