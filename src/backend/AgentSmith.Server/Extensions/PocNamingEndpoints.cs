using AgentSmith.Contracts.Models.Configuration;
using System.Security.Claims;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Pocs.Naming;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-01-b518d: what a PoC is called and where it is reached, on the PoCs group. The address check needs pocs.write
/// alone — whoever may import may ask whether an address is free — and names nothing but 'taken'; the PoC it may count as
/// the holder is honoured only for a caller who may act on it. The title and address edits need pocs.write and runs.read in
/// the PoC's project, then PocActAccess.MayAct (another person's PoC: the empty 404). A title is a database write; an
/// address change of a deployed PoC starts a poc-apply run (PocAddressChange).
/// </summary>
internal static class PocNamingEndpoints
{
    internal static RouteGroupBuilder MapPocNamingEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/pocs/address-check", CheckAsync).Needs(Permissions.PocsWrite);
        pocs.MapPut("/pocs/{pocId:long}/title", TitleAsync).Needs(Permissions.PocsWrite, Permissions.RunsRead).InProject(ProjectFrom.Poc);
        pocs.MapPut("/pocs/{pocId:long}/address", AddressAsync).Needs(Permissions.PocsWrite, Permissions.RunsRead).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> CheckAsync(
        string? target, string? address, long? pocId, ClaimsPrincipal user, TicketProjects projects, PocRepository pocs,
        PocActAccess access, PocAddressCheck addresses, CancellationToken cancellationToken)
    {
        var (chosen, why) = PocTargetChoice.Of(projects.Config().Pocs, target);
        if (chosen is null) return PocRefusal.BadRequest(why!).Answer();
        var self = pocId is { } id && await pocs.FindAsync(id, cancellationToken) is { } poc && access.MayAct(user, poc) ? id : (long?)null;
        var wanted = address?.Trim() ?? string.Empty;
        var (_, refusal) = await addresses.CheckAsync(user, chosen, wanted, self, cancellationToken);
        return Results.Ok(new PocAddressCheckAnswer(refusal is null, refusal?.Reason, refusal is null ? chosen.HostOf(wanted) : null));
    }

    internal static async Task<IResult> TitleAsync(
        long pocId, PocNamingRequest? request, ClaimsPrincipal user, PocRepository pocs, PocActAccess access,
        PocNamingRepository naming, TicketProjects projects, CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(user, poc)) return Results.NotFound();
        var title = request?.Title?.Trim() ?? string.Empty;
        var max = projects.Config().Pocs.Display.TitleMaxChars;
        if (title.Length == 0 || title.Length > max) return PocImportRefusals.BadTitle(max).Answer();
        if (poc.State == PocStates.Deleted || await naming.SetTitleAsync(poc.Id, title, cancellationToken) == 0)
            return PocRefusal.Conflict($"'{poc.Name}' is deleted; its title cannot change.").Answer();
        return Results.Ok(new PocNamingRequest(title, poc.Address));
    }

    internal static async Task<IResult> AddressAsync(
        long pocId, PocNamingRequest? request, ClaimsPrincipal user, PocRepository pocs, PocActAccess access,
        PocAddressChange change, CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(user, poc)) return Results.NotFound();
        var (answer, refusal) = await change.ChangeAsync(user, poc, request?.Address, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }
}
