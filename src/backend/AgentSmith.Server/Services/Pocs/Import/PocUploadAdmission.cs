using System.Security.Claims;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Import;

/// <summary>
/// 2026-11-23-933db: admits one PoC ZIP. It reads the central directory (and the root Dockerfile, inflated with a
/// counted bound) and runs every rule declared data can answer — the binary bound needs inflated content and runs in the
/// poc-deploy run. An admitted archive is stored under the caller's key, replacing their un-imported uploads, and the
/// answer carries the name proposal and the comparison with the caller's own live PoC of that name on the target.
/// 2026-12-01-7adea: an upload naming a PoC (from that PoC's page) is compared with THAT PoC, on its target; a PoC that is
/// missing, not live, pending its delete or one the caller may not act on answers the empty 404 before anything is stored.
/// </summary>
internal sealed class PocUploadAdmission(
    TicketProjects projects, PocArchiveReader reader, PocUploadStore store, PocImportRepository imports,
    PocIdentity identity, PocActAccess access, PocRepository pocRows)
{
    public async Task<(PocUploadAnswer? Answer, PocRefusal? Refusal)> AdmitAsync(
        ClaimsPrincipal user, PocUpload upload, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(upload);
        var pocs = projects.Config().Pocs;
        if (upload.Archive.Length == 0) return (null, PocRefusal.BadRequest("Send one ZIP file in the form field 'file'."));
        Poc? bound = null;
        if (upload.PocId is { } pocId && (bound = await BoundAsync(user, pocId, ct)) is null) return (null, PocRefusal.NotFound);
        var (target, why) = PocTargetChoice.Of(pocs, bound?.Target ?? upload.Target);
        if (target is null) return (null, PocRefusal.BadRequest(why!));
        var admitted = reader.Admit(upload.Archive, pocs.Archive);
        if (admitted.Refusal is { } refusal)
            return (null, new PocRefusal(StatusCodes.Status422UnprocessableEntity, refusal));
        var uploadId = await store.ReplaceAsync(PocUploadKey.For(user), upload.FileName, upload.Archive, ct);
        var address = PocNameProposal.From(upload.FileName); // 2026-12-01-b518d: an address and a title are proposed
        var title = PocNameProposal.Title(upload.FileName, pocs.Display.TitleMaxChars);
        var match = bound is not null
            ? await CompareAsync(bound, admitted, pocs.Archive, ct)
            : await MatchAsync(user, target.Name, address, admitted, pocs.Archive, ct);
        return (new PocUploadAnswer(uploadId, upload.FileName, target.Name, admitted.Dockerfile!.Port, admitted.Entries.Count,
            admitted.UnpackedBytes, title, address, PocArchiveChecks.Admission, match), null);
    }

    // 2026-12-01-7adea: the PoC an upload from its page goes to — the same conditions a replace is admitted under.
    private async Task<Poc?> BoundAsync(ClaimsPrincipal user, long pocId, CancellationToken ct)
    {
        var poc = await pocRows.FindAsync(pocId, ct);
        if (poc is null || !PocStates.IsLive(poc.State) || !access.MayAct(user, poc)) return null;
        return Acts.PocActSubjects.Map(poc).IsDeletePending ? null : poc;
    }

    private async Task<PocMatchView?> MatchAsync(
        ClaimsPrincipal user, string target, string name, PocArchiveAdmission admitted, PocArchiveLimits limits, CancellationToken ct)
    {
        var poc = await imports.HolderOfAsync(target, name, ct);
        if (poc is null || !PocStates.IsLive(poc.State) || !access.MayAct(user, poc)) return null;
        return await CompareAsync(poc, admitted, limits, ct);
    }

    private async Task<PocMatchView> CompareAsync(Poc poc, PocArchiveAdmission admitted, PocArchiveLimits limits, CancellationToken ct)
    {
        var answer = await identity.CompareAsync(poc.Id, admitted, limits, ct);
        var m = answer.Match;
        return new PocMatchView(poc.Id, poc.Name, answer.Revision, m.Added, m.Changed, m.Removed, m.Unchanged, m.RatioPercent,
            m.PortChanged, m.EntrypointChanged, answer.PreviousPort, m.Verdict) { Title = poc.Title };
    }
}
