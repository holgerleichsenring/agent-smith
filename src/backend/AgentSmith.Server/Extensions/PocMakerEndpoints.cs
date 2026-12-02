using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Makers;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-01-9351b: who makes a PoC, on the PoCs group. Each route is decided on the PoC (PocRouteAccess) and then by
/// PocMakerChanges: the candidates, adding and removing a co-maker are the owner's or pocs.admin's, handing the PoC to a new
/// owner is pocs.admin's; anyone else gets the empty 404. A change answers the People panel as it now stands.
/// </summary>
internal static class PocMakerEndpoints
{
    internal static RouteGroupBuilder MapPocMakerEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/pocs/{pocId:long}/makers/candidates", CandidatesAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapPost("/pocs/{pocId:long}/makers", AddAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapDelete("/pocs/{pocId:long}/makers/{makerId:long}", RemoveAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapPut("/pocs/{pocId:long}/owner", OwnerAsync).Needs(Permissions.PocsAdmin).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> CandidatesAsync(
        long pocId, ClaimsPrincipal user, PocMakerChanges changes, CancellationToken cancellationToken) =>
        await changes.CandidatesAsync(user, pocId, cancellationToken) is { } people
            ? Results.Ok(new { candidates = people }) : Results.NotFound();

    internal static async Task<IResult> AddAsync(
        long pocId, PocMakerRequest? request, ClaimsPrincipal user, PocMakerChanges changes, CancellationToken cancellationToken) =>
        Answer(await changes.AddAsync(user, pocId, request?.Subject, cancellationToken));

    internal static async Task<IResult> RemoveAsync(
        long pocId, long makerId, ClaimsPrincipal user, PocMakerChanges changes, CancellationToken cancellationToken) =>
        Answer(await changes.RemoveAsync(user, pocId, makerId, cancellationToken));

    internal static async Task<IResult> OwnerAsync(
        long pocId, PocMakerRequest? request, ClaimsPrincipal user, PocMakerChanges changes, CancellationToken cancellationToken) =>
        Answer(await changes.ChangeOwnerAsync(user, pocId, request?.Subject, cancellationToken));

    private static IResult Answer((PocMakersView? View, Services.Pocs.Import.PocRefusal? Refusal) result) =>
        result.View is not null ? Results.Ok(result.View) : (result.Refusal ?? Services.Pocs.Import.PocRefusal.NotFound).Answer();
}
