using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Acts;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Acts;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Naming;

/// <summary>
/// 2026-12-01-b518d: moves a PoC to another address. Refused while a run of the PoC is live (its render could commit the old
/// host after the database says the new one) and for a delete-pending PoC; checked by PocAddressCheck; written.
/// 2026-12-02-765fb: an undeployed PoC whose migrated row lost its live address takes its own address back.
/// A PoC not deployed yet takes it at its first deploy. A deployed one gets a poc-apply run at once, which commits its file
/// with the new {host}; when that launch is refused the old address is written back, so the database never names an
/// address the cluster will not get. Namespace, branch, file and image stay: they are named by the key.
/// </summary>
internal sealed class PocAddressChange(
    TicketProjects projects, PocAddressCheck addresses, PocNamingRepository naming, PocRunGate gate, PocActLauncher acts)
{
    public async Task<(PocAddressAnswer? Answer, PocRefusal? Refusal)> ChangeAsync(
        ClaimsPrincipal user, Poc poc, string? address, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        var wanted = address?.Trim() ?? string.Empty;
        if (await RefusalAsync(user, poc, wanted, ct) is { } refusal) return (null, refusal);
        var target = Target(poc)!;
        if (wanted == poc.Address && poc.LiveName == poc.Address) return (new PocAddressAnswer(wanted, target.HostOf(wanted), null), null);
        if (!await naming.SetAddressAsync(poc.Id, wanted, ct)) return (null, PocImportRefusals.AddressTaken(wanted, target.Name));
        if (poc.Revision is null) return (new PocAddressAnswer(wanted, target.HostOf(wanted), null), null);
        var (applied, refused) = await acts.LaunchAsync(poc, PocActKinds.Apply, new PocActRequest(), SpecDialogOwnership.PrincipalOf(user), ct);
        if (applied is not null) return (new PocAddressAnswer(wanted, target.HostOf(wanted), applied.RunId), null);
        await naming.SetAddressAsync(poc.Id, poc.Address, ct);
        return (null, refused);
    }

    private async Task<PocRefusal?> RefusalAsync(ClaimsPrincipal user, Poc poc, string wanted, CancellationToken ct)
    {
        if (Target(poc) is not { } target) return PocRefusal.Conflict($"'{poc.Name}' names the target '{poc.Target}', which pocs.targets no longer holds.");
        if (PocActSubjects.Map(poc).IsDeletePending)
            return PocRefusal.Conflict($"The deployment of '{poc.Name}' is being deleted; its address cannot change until that ends.");
        if (await gate.LiveRunAsync(poc, ct) is { } live) return PocImportRefusals.InProgress(poc, live);
        return (await addresses.CheckAsync(user, target, wanted, poc.Id, ct)).Refusal;
    }

    private PocTargetConfig? Target(Poc poc) =>
        projects.Config().Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase));
}
