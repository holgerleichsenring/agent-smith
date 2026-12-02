using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-11-23-933da: whether a caller may see and act on a PoC. 2026-12-01-9351b: decided on the PoC itself, never by a
/// binding of its project — everyone when nothing is enforced; else pocs.admin globally; else a MAKER (its owner or a
/// co-maker) holding pocs.write acts, and only its owner deletes it or changes its co-makers. Reading needs a maker, or
/// runs.read held globally (an installation-wide reader sees every PoC and acts on none of them).
/// </summary>
internal sealed class PocActAccess(ProjectAccess access)
{
    private static readonly string[] Admin = [Permissions.PocsAdmin];
    private static readonly string[] Write = [Permissions.PocsWrite];
    private static readonly string[] Read = [Permissions.RunsRead];

    /// <summary>2026-11-23-c81ee: whether the caller holds pocs.admin (everyone when nothing is enforced) — who extends a PoC
    /// past pocs.lifetime.max_owner_extensions, and (9351b) who hands a PoC to a new owner.</summary>
    public bool IsAdmin(ClaimsPrincipal user) => !access.Enforcing || access.HoldsEverywhere(user, Admin);

    /// <summary>2026-12-01-9351b: whether the caller reaches the PoC at all.</summary>
    public bool MayRead(ClaimsPrincipal user, Poc poc)
    {
        ArgumentNullException.ThrowIfNull(poc);
        return IsAdmin(user) || access.HoldsEverywhere(user, Read) || poc.HasMaker(SpecDialogOwnership.PrincipalOf(user));
    }

    public bool MayAct(ClaimsPrincipal user, Poc poc)
    {
        ArgumentNullException.ThrowIfNull(poc);
        if (IsAdmin(user)) return true;
        return access.HoldsEverywhere(user, Write) && poc.HasMaker(SpecDialogOwnership.PrincipalOf(user));
    }

    /// <summary>2026-12-01-9351b: whether the caller deletes the PoC or adds and removes its co-makers — its owner or pocs.admin.</summary>
    public bool MayManage(ClaimsPrincipal user, Poc poc)
    {
        ArgumentNullException.ThrowIfNull(poc);
        if (IsAdmin(user)) return true;
        return access.HoldsEverywhere(user, Write) && poc.Owner == SpecDialogOwnership.PrincipalOf(user);
    }
}
