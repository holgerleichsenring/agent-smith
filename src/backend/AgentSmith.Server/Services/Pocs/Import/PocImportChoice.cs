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
/// 2026-11-23-933db: the PoC an import goes to. Replace: the caller's live PoC on the target (anyone else's answers an
/// empty 404), the different-app guard recomputed against IT and an 'ask' refused unless confirmed. New: a DNS-label
/// name of at most 40, free on the target unless the caller's own refused PoC holds it (then reused, back to importing),
/// within the per-person limit unless pocs.admin; the caller's poc- project is provisioned first. A live run of a PoC
/// that already exists is refused before anything is written. 2026-12-01-7cfbb: a name another person holds is refused
/// without saying a PoC holds it, unless the caller holds pocs.admin. 2026-12-01-b518d: new takes a title and an ADDRESS
/// (PocAddressCheck — the old name rules, now the address's); the key is minted from the row id and the title.
/// 2026-12-02-765fc: a new version of an expired PoC is refused until it is extended.
/// </summary>
internal sealed class PocImportChoice(
    PocRepository pocs, PocImportRepository imports, PocIdentity identity, PocActAccess acts, ProjectAccess access,
    PocProjectProvisioner provisioner, PocRunGate gate, PocAddressCheck addresses, Lifetime.PocExpiry expiry)
{
    private static readonly string[] Admin = [Permissions.PocsAdmin];

    public async Task<(Poc? Poc, PocRefusal? Refusal)> ReplaceAsync(
        ClaimsPrincipal user, PocImportRequest request, PocTargetConfig target, PocArchiveAdmission admitted, PocsConfig config, CancellationToken ct)
    {
        var poc = request.PocId is { } id ? await pocs.FindAsync(id, ct) : null;
        if (poc is null || !acts.MayAct(user, poc) || !string.Equals(poc.Target, target.Name, StringComparison.OrdinalIgnoreCase))
            return (null, PocRefusal.NotFound);
        if (!PocStates.IsLive(poc.State)) return (null, PocImportRefusals.NotLive(poc));
        if (Acts.PocActSubjects.Map(poc).IsDeletePending) return (null, PocImportRefusals.DeletePending(poc)); // 2026-11-23-c81ed
        if (poc.LiveName is null) return (null, PocRefusal.Conflict(NoAddress(poc))); // 2026-12-02-765fb
        if (expiry.Subject(poc).ExpiredOn is { } expired) // 2026-12-02-765fc: as start and redeploy
            return (null, PocRefusal.Conflict($"'{poc.Name}' expired on {expired:yyyy-MM-dd}; extend it before importing a new version."));
        var match = (await identity.CompareAsync(poc.Id, admitted, config.Archive, ct)).Match;
        if (match.Verdict == PocMatchVerdicts.Ask && !request.Confirmed) return (null, PocImportRefusals.DifferentApp(poc, match));
        return await gate.LiveRunAsync(poc, ct) is { } live ? (null, PocImportRefusals.InProgress(poc, live)) : (poc, null);
    }

    public async Task<(Poc? Poc, PocRefusal? Refusal)> NewAsync(
        ClaimsPrincipal user, PocImportRequest request, PocTargetConfig target, PocsConfig config, CancellationToken ct)
    {
        var (title, address) = (request.Title?.Trim() ?? string.Empty, request.Address?.Trim() ?? string.Empty);
        if (title.Length == 0 || title.Length > config.Display.TitleMaxChars) return (null, PocImportRefusals.BadTitle(config.Display.TitleMaxChars));
        var (revivable, taken) = await addresses.CheckAsync(user, target, address, null, ct); // 2026-12-01-b518d
        if (taken is not null) return (null, taken);
        var owner = SpecDialogOwnership.PrincipalOf(user);
        var admin = !access.Enforcing || access.HoldsEverywhere(user, Admin);
        int? limit = admin ? null : target.PerPersonLimit;
        if (limit is { } most && await imports.LiveCountAsync(owner, target.Name, ct) is var live && live >= most)
            return (null, PocImportRefusals.OverLimit(target, live));
        if (revivable is not null) return await ReviveAsync(revivable, title, ct);
        var provisioned = await provisioner.EnsureAsync(user, config, target, ct);
        if (provisioned.Project is not { } project) return (null, PocRefusal.Conflict(provisioned.Refusal!));
        return await InsertAsync(Row(user, owner, title, address, project, target), limit, target, admin, ct);
    }

    // A revived PoC keeps its key and folder and takes the new title.
    private async Task<(Poc? Poc, PocRefusal? Refusal)> ReviveAsync(Poc holder, string title, CancellationToken ct)
    {
        if (await gate.LiveRunAsync(holder, ct) is { } live) return (null, PocImportRefusals.InProgress(holder, live));
        await imports.ReviveAsync(holder.Id, title, ct);
        (holder.State, holder.Title) = (PocStates.Importing, title);
        return (holder, null);
    }

    // 2026-12-01-b518d: the row's key '<id>-<slug>' and its folder are minted once its id is known, in the insert's transaction.
    private async Task<(Poc? Poc, PocRefusal? Refusal)> InsertAsync(
        Poc row, int? limit, PocTargetConfig target, bool admin, CancellationToken ct) =>
        await imports.InsertAsync(row, limit, Mint(target), ct) switch
        {
            PocInsertOutcome.Inserted => (row, null),
            PocInsertOutcome.AddressTaken => (null, PocAddressCheck.Taken(row.Address, target.Name, admin)),
            PocInsertOutcome.KeyTaken => (null, PocImportRefusals.KeyTaken(target.Name)),
            _ => (null, PocImportRefusals.OverLimit(target, limit!.Value + 1)),
        };

    // 2026-12-01-9351a: folder and branch name the key alone — no person — and are stored, never recomputed.
    private static Action<Poc> Mint(PocTargetConfig target) => poc =>
    {
        poc.Name = PocNameProposal.Key(poc.Id, poc.Title);
        poc.Folder = $"{target.Root}/{poc.Name}";
        poc.Branch = PocBranch.Of(target.Name, poc.Name);
    };

    private static Poc Row(ClaimsPrincipal user, string owner, string title, string address, string project, PocTargetConfig target) => new()
    {
        Title = title, Address = address, LiveName = address, Project = project, Target = target.Name,
        Owner = owner, OwnerName = DisplayName.Of(user) ?? owner, State = PocStates.Importing,
    };

    /// <summary>2026-12-02-765fb: a PoC that lost its address while it was deleted (another PoC took it) gets a new one first.</summary>
    public static string NoAddress(Poc poc) =>
        $"'{poc.Name}' has no address of its own: another PoC took '{poc.Address}'. Change the address under Name and address first.";
}
