using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-01-9351b: who makes a PoC — adding and removing a co-maker and handing the PoC to a new owner, each written
/// with its audit entry in one save, so the trail and the people never disagree. A change of owner keeps the former owner
/// as a co-maker and takes the new owner off the co-maker list.
/// </summary>
public sealed class PocMakerRepository(IUnitOfWork unitOfWork, IUniqueViolationTranslator violations)
{
    /// <summary>Adds a co-maker; false when that person already makes the PoC (also when a concurrent add won the unique
    /// (PocId, Principal) index) or the PoC is gone.</summary>
    public async Task<bool> AddAsync(long pocId, PocPerson person, PocPerson by, long atTicks, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(by);
        var poc = await unitOfWork.Set<Poc>().AsNoTracking().Include(p => p.Makers).FirstOrDefaultAsync(p => p.Id == pocId, ct);
        if (poc is null || poc.HasMaker(person.Principal)) return false;
        var added = new[] { unitOfWork.Add(Maker(pocId, person, by, atTicks)), unitOfWork.Add(Entry(pocId, PocActs.MakerAdded, person.Name, by, atTicks)) };
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (violations.IsUniqueViolation(ex))
        {
            foreach (var entry in added) entry.State = EntityState.Detached;
            return false;
        }
    }

    /// <summary>Removes a co-maker; the removed person's name, or null when no such co-maker exists.</summary>
    public async Task<string?> RemoveAsync(long pocId, long makerId, PocPerson by, long atTicks, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(by);
        var maker = await unitOfWork.Set<PocMaker>().FirstOrDefaultAsync(m => m.PocId == pocId && m.Id == makerId, ct);
        if (maker is null) return null;
        unitOfWork.Set<PocMaker>().Remove(maker);
        unitOfWork.Set<PocAuditEntry>().Add(Entry(pocId, PocActs.MakerRemoved, maker.Name, by, atTicks));
        await unitOfWork.SaveChangesAsync(ct);
        return maker.Name;
    }

    /// <summary>Makes <paramref name="owner"/> the owner; false when the PoC is gone or they already own it. 2026-12-02-d5fb: the
    /// PoC moves into <paramref name="project"/>, the new owner's poc- project, in the same save; its folder and branch stay.</summary>
    public async Task<bool> ChangeOwnerAsync(long pocId, PocPerson owner, string project, PocPerson by, long atTicks, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(by);
        var poc = await Tracked(pocId, ct);
        if (poc is null || poc.Owner == owner.Principal) return false;
        var former = new PocPerson(poc.Owner, poc.OwnerName);
        poc.Makers.RemoveAll(m => m.Principal == owner.Principal);
        poc.Makers.Add(Maker(pocId, former, by, atTicks));
        (poc.Owner, poc.OwnerName) = (owner.Principal, owner.Name);
        var moved = string.Equals(poc.Project, project, StringComparison.OrdinalIgnoreCase) ? string.Empty : $"; moved from {poc.Project} to {project}";
        poc.Project = project;
        unitOfWork.Set<PocAuditEntry>().Add(Entry(pocId, PocActs.OwnerChanged, $"{former.Name} → {owner.Name}{moved}", by, atTicks));
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    private Task<Poc?> Tracked(long pocId, CancellationToken ct) =>
        unitOfWork.Set<Poc>().Include(p => p.Makers).FirstOrDefaultAsync(p => p.Id == pocId, ct);

    private static PocMaker Maker(long pocId, PocPerson person, PocPerson by, long atTicks) => new()
    {
        PocId = pocId, Principal = person.Principal, Name = person.Name, AddedAtTicks = atTicks, AddedBy = by.Name,
    };

    private static PocAuditEntry Entry(long pocId, string act, string reason, PocPerson by, long atTicks) => new()
    {
        PocId = pocId, AtTicks = atTicks, Actor = by.Name, Act = act, Reason = reason,
    };
}
