using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-12-01-9351b: the one check of a route keyed by {pocId} (ProjectFrom.Poc), asked by <see cref="ProjectScopeMiddleware"/>
/// before any other: the PoC exists, the caller holds the route's permissions globally (the pocs.* grants are global-only),
/// and the caller may read that PoC (<see cref="PocActAccess.MayRead"/>: a maker of it, pocs.admin, or runs.read globally).
/// Anything else is the empty 404. A binding of the PoC's project admits nothing, so a co-maker of one PoC never reaches the
/// owner's other PoCs, and a removed co-maker is refused at the next request.
/// </summary>
internal sealed class PocRouteAccess(PocRepository pocs, PocActAccess acts, ProjectAccess access)
{
    public async Task<bool> AdmitsAsync(HttpContext http, IReadOnlyList<string> required)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (!long.TryParse(http.Request.RouteValues[ProjectFrom.Poc.Parameter] as string, out var pocId)) return false;
        if (!access.HoldsEverywhere(http.User, required)) return false;
        return await pocs.FindAsync(pocId, http.RequestAborted) is { } poc && acts.MayRead(http.User, poc);
    }
}
