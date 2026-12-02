using System.Security.Claims;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Makers;

/// <summary>
/// 2026-12-01-9351b: changes who makes a PoC — a database write with its audit entry, no run. Adding or removing a co-maker
/// is the owner's or pocs.admin's (anyone else: the empty 404); handing the PoC to a new owner is pocs.admin's. Only a person
/// from <see cref="PocMakerCandidates"/> can be added or made owner (a current co-maker can be made owner too). A deleted
/// PoC changes nothing. The per-person limit is an import check and does not apply to an admin's change of owner.
/// 2026-12-02-d5fb: a change of owner moves the PoC into the new owner's poc- project (<see cref="PocOwnerProject"/>), so its
/// next runs land there; it waits for a run under way to end, so a run and its PoC never sit in two projects.
/// </summary>
internal sealed class PocMakerChanges(
    PocRepository pocs, PocMakerRepository makers, PocMakerCandidates candidates, PocActAccess access, TimeProvider clock,
    PocOwnerProject homes, PocRunGate gate)
{
    public async Task<IReadOnlyList<PocCandidateView>?> CandidatesAsync(ClaimsPrincipal user, long pocId, CancellationToken ct)
    {
        if (await ManagedAsync(user, pocId, ct) is not { } poc) return null;
        return [.. (await candidates.ListAsync(ct)).Where(p => p.Principal != poc.Owner)
            .Select(p => new PocCandidateView(p.Principal, p.Name, poc.IsCoMaker(p.Principal)))];
    }

    public async Task<(PocMakersView?, PocRefusal?)> AddAsync(ClaimsPrincipal user, long pocId, string? subject, CancellationToken ct)
    {
        if (await ManagedAsync(user, pocId, ct) is not { } poc) return (null, PocRefusal.NotFound);
        if (await PersonAsync(subject, ct) is not { } person) return (null, NotAMaker(subject));
        if (poc.State == PocStates.Deleted) return (null, Deleted(poc));
        if (!await makers.AddAsync(poc.Id, person, By(user), Now, ct))
            return (null, PocRefusal.Conflict($"{person.Name} already works on '{poc.Title}'."));
        return (await ViewAsync(user, pocId, ct), null);
    }

    public async Task<(PocMakersView?, PocRefusal?)> RemoveAsync(ClaimsPrincipal user, long pocId, long makerId, CancellationToken ct)
    {
        if (await ManagedAsync(user, pocId, ct) is not { } poc) return (null, PocRefusal.NotFound);
        if (poc.State == PocStates.Deleted) return (null, Deleted(poc));
        return await makers.RemoveAsync(pocId, makerId, By(user), Now, ct) is null
            ? (null, PocRefusal.NotFound) : (await ViewAsync(user, pocId, ct), null);
    }

    public async Task<(PocMakersView?, PocRefusal?)> ChangeOwnerAsync(ClaimsPrincipal user, long pocId, string? subject, CancellationToken ct)
    {
        if (!access.IsAdmin(user) || await pocs.FindAsync(pocId, ct) is not { } poc) return (null, PocRefusal.NotFound);
        var person = poc.Makers.FirstOrDefault(m => m.Principal == subject) is { } maker
            ? new PocPerson(maker.Principal, maker.Name) : await PersonAsync(subject, ct);
        if (person is null) return (null, NotAMaker(subject));
        if (poc.State == PocStates.Deleted) return (null, Deleted(poc));
        if (poc.Owner == person.Principal) return (null, AlreadyOwns(person, poc));
        if (await gate.LiveRunAsync(poc, ct) is { } live)
            return (null, PocRefusal.Conflict($"A run of '{poc.Title}' is under way ({live}); change its owner once it ends, so the run "
                + "and the PoC stay in one project."));
        var by = By(user);
        var home = await homes.EnsureAsync(poc, person, by.Name, ct);
        if (home.Project is not { } project) return (null, PocRefusal.Conflict(home.Refusal!));
        if (!await makers.ChangeOwnerAsync(poc.Id, person, project, by, Now, ct)) return (null, AlreadyOwns(person, poc));
        return (await ViewAsync(user, pocId, ct), null);
    }

    private static PocRefusal AlreadyOwns(PocPerson person, Poc poc) => PocRefusal.Conflict($"{person.Name} already owns '{poc.Title}'.");

    private async Task<Poc?> ManagedAsync(ClaimsPrincipal user, long pocId, CancellationToken ct) =>
        await pocs.FindAsync(pocId, ct) is { } poc && access.MayManage(user, poc) ? poc : null;

    private async Task<PocPerson?> PersonAsync(string? subject, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(subject) ? null : (await candidates.ListAsync(ct)).FirstOrDefault(p => p.Principal == subject);

    private async Task<PocMakersView?> ViewAsync(ClaimsPrincipal user, long pocId, CancellationToken ct) =>
        await pocs.FindAsync(pocId, ct) is { } poc
            ? PocMakersView.Of(poc, access.MayManage(user, poc), access.IsAdmin(user), SpecDialogOwnership.PrincipalOf(user)) : null;

    private static PocPerson By(ClaimsPrincipal user)
    {
        var principal = SpecDialogOwnership.PrincipalOf(user);
        return new PocPerson(principal, DisplayName.Of(user) ?? user.Identity?.Name ?? principal);
    }

    private long Now => clock.GetUtcNow().UtcTicks;

    private static PocRefusal NotAMaker(string? subject) => PocRefusal.BadRequest(
        $"'{subject}' is not someone who may make PoCs here. Pick a person from the list: they need the PoC maker grant and must have signed in once.");

    private static PocRefusal Deleted(Poc poc) => PocRefusal.Conflict($"'{poc.Title}' is deleted; who makes it cannot change.");
}
