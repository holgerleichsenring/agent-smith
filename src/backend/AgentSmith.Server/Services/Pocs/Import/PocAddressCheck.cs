using System.Security.Claims;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Import;

/// <summary>
/// 2026-12-01-b518d: the one check of a PoC's ADDRESS — the import, the live availability route and the address edit all
/// ask it. An address is a PoC name (a DNS label of at most 40) not held on the target by another non-deleted PoC. The PoC
/// named <c>self</c> holding it counts as free; the caller's own refused PoC holding it is answered as revivable (an import
/// takes it back). Another person's holder is refused without saying a PoC holds it, unless the caller holds pocs.admin.
/// </summary>
internal sealed class PocAddressCheck(PocImportRepository imports, ProjectAccess access)
{
    private static readonly string[] Admin = [Permissions.PocsAdmin];

    public async Task<(Poc? Revivable, PocRefusal? Refusal)> CheckAsync(
        ClaimsPrincipal user, PocTargetConfig target, string address, long? self, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!PocNameProposal.IsName(address)) return (null, PocImportRefusals.BadAddress(address));
        var holder = await imports.HolderOfAsync(target.Name, address, ct);
        if (holder is null || holder.Id == self) return (null, null);
        var owner = SpecDialogOwnership.PrincipalOf(user);
        if (self is null && holder.State == PocStates.Refused && holder.HasMaker(owner)) return (holder, null); // 9351b: any maker
        return (null, Taken(address, target.Name, holder.HasMaker(owner) || !access.Enforcing || access.HoldsEverywhere(user, Admin)));
    }

    public static PocRefusal Taken(string address, string target, bool sayTaken) =>
        sayTaken ? PocImportRefusals.AddressTaken(address, target) : PocImportRefusals.AddressUnavailable(address, target);
}
