using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Images;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-01-b518c: a PoC's picture, on the PoCs group. Reading needs pocs.read and runs.read in the PoC's project and
/// answers the bytes (never a public URL); a replace or a remove needs pocs.write and runs.read there, then
/// PocActAccess.MayAct — another person's PoC answers the empty 404. The body is the raw image, bounded before it is read at
/// pocs.display.image_max_kb.
/// </summary>
internal static class PocImageEndpoints
{
    internal static RouteGroupBuilder MapPocImageEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/pocs/{pocId:long}/image", ReadAsync).Needs(Permissions.PocsRead, Permissions.RunsRead).InProject(ProjectFrom.Poc);
        pocs.MapPut("/pocs/{pocId:long}/image", ReplaceAsync).Needs(Permissions.PocsWrite, Permissions.RunsRead).InProject(ProjectFrom.Poc);
        pocs.MapDelete("/pocs/{pocId:long}/image", RemoveAsync).Needs(Permissions.PocsWrite, Permissions.RunsRead).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> ReadAsync(
        long pocId, HttpContext http, PocRepository pocs, PocImageRepository images, CancellationToken cancellationToken)
    {
        var poc = await pocs.FindAsync(pocId, cancellationToken);
        if (poc is null || await images.ReadAsync(poc.Id, poc.ImageSetId, cancellationToken) is not { } image) return Results.NotFound();
        http.Response.Headers.CacheControl = "private, max-age=86400";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(image.Content, image.MediaType);
    }

    internal static async Task<IResult> ReplaceAsync(
        long pocId, HttpContext http, ClaimsPrincipal user, PocRepository pocs, PocActAccess access, SpecDialogImageBody body,
        PocImageRules rules, PocImageRepository images, TicketProjects projects, CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(user, poc)) return Results.NotFound();
        var maxKb = projects.Config().Pocs.Display.ImageMaxKb;
        if (await body.ReadAsync(http, maxKb * 1024L, cancellationToken) is not { } bytes)
            return new PocRefusal(StatusCodes.Status413PayloadTooLarge, PocImageRules.TooLarge(maxKb)).Answer();
        var (mediaType, refusal) = rules.Check(bytes);
        if (mediaType is null) return PocRefusal.BadRequest(refusal!).Answer();
        return Results.Ok(new PocImageAnswer(await images.ReplaceAsync(poc.Id, mediaType, bytes, cancellationToken)));
    }

    internal static async Task<IResult> RemoveAsync(
        long pocId, ClaimsPrincipal user, PocRepository pocs, PocActAccess access, PocImageRepository images, CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(user, poc)) return Results.NotFound();
        await images.RemoveAsync(poc.Id, cancellationToken);
        return Results.NoContent();
    }
}
