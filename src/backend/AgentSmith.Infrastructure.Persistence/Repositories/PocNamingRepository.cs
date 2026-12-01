using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-01-b518d: the two writes of what a PoC is called and where it is reached — its title, and its address with the
/// live address the unique (Target, LiveName) index holds. A concurrent taker of the address is a unique violation, read
/// as 'taken'. A deleted PoC is never written.
/// </summary>
public sealed class PocNamingRepository(IUnitOfWork unitOfWork, IUniqueViolationTranslator violations)
{
    public Task<int> SetTitleAsync(long pocId, string title, CancellationToken ct) =>
        Live(pocId).ExecuteUpdateAsync(set => set.SetProperty(p => p.Title, title), ct);

    /// <summary>Moves the PoC to <paramref name="address"/>; false when another PoC on its target took it meanwhile.</summary>
    public async Task<bool> SetAddressAsync(long pocId, string address, CancellationToken ct)
    {
        try
        {
            await Live(pocId).ExecuteUpdateAsync(set => set.SetProperty(p => p.Address, address).SetProperty(p => p.LiveName, address), ct);
            return true;
        }
        catch (Exception ex) when (violations.IsUniqueViolation(ex))
        {
            return false;
        }
    }

    private IQueryable<Poc> Live(long pocId) =>
        unitOfWork.Set<Poc>().Where(p => p.Id == pocId && p.State != PocStates.Deleted);
}
