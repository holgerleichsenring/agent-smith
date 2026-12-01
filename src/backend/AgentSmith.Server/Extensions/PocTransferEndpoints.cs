using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Transfer;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-01-bfd2a: an admin hands a PoC over to a project. Both routes open as the detail page does (pocs.read and
/// runs.read in the PoC's project), then <see cref="PocTransferAccess"/> answers 403 with a sentence for a caller without
/// pocs.admin. GET lists the projects the caller may hand it to; POST runs the transfer and answers 202 with its run and
/// the conversation it started.
/// </summary>
internal static class PocTransferEndpoints
{
    internal static RouteGroupBuilder MapPocTransferEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/pocs/{pocId:long}/transfer", TargetsAsync).Needs(Permissions.PocsRead, Permissions.RunsRead).InProject(ProjectFrom.Poc);
        pocs.MapPost("/pocs/{pocId:long}/transfer", TransferAsync).Needs(Permissions.PocsRead, Permissions.RunsRead).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> TargetsAsync(
        long pocId, ClaimsPrincipal user, PocRepository pocs, PocTransferAccess access, PocTransferTargets targets, CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc) return Results.NotFound();
        if (!access.IsAdmin(user)) return Results.Text(PocTransferAccess.NotAdmin, "text/plain", statusCode: StatusCodes.Status403Forbidden);
        var spot = Application.Services.Pocs.Transfer.PocTransferSpot.Of(poc.Id, poc.Name);
        return Results.Ok(new PocTransferChoices(spot.Branch, spot.Folder, await targets.ListAsync(user, cancellationToken)));
    }

    internal static async Task<IResult> TransferAsync(
        long pocId, PocTransferRequest? request, ClaimsPrincipal user, PocRepository pocs, PocTransferLauncher launcher,
        CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc) return Results.NotFound();
        var (answer, refusal) = await launcher.TransferAsync(user, poc, request ?? new PocTransferRequest(), cancellationToken);
        return answer is not null ? Results.Json(answer, statusCode: StatusCodes.Status202Accepted) : refusal!.Answer();
    }
}
