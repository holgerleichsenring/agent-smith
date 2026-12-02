using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Makers;

/// <summary>
/// 2026-12-02-d5fb: the poc- project a PoC moves into when an admin makes <see cref="PocPerson"/> its owner — the one their
/// own import would use, made the way an import makes it (<see cref="PocProjectProvisioner"/>) when they have none yet. The
/// person is known only as an observation (their 'sub' and the name claim's value), so the principal carries exactly that;
/// the provisioner's key lookup finds a project they already hold a PoC in whatever its key.
/// </summary>
internal sealed class PocOwnerProject(PocProjectProvisioner provisioner, TicketProjects projects, TokenAuthorityConfig auth)
{
    private const string Observed = "observed";

    public async Task<PocProvisioning> EnsureAsync(Poc poc, PocPerson owner, string admin, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(owner);
        var pocs = projects.Config().Pocs;
        if (pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return new PocProvisioning(null, $"'{poc.Title}' names the target '{poc.Target}', which pocs.targets no longer holds, so "
                + $"{owner.Name}'s PoC project cannot be prepared for it; its owner stays {poc.OwnerName}.");
        return await provisioner.EnsureAsync(Principal(owner), pocs, target, $"{admin} via PoC owner change", ct);
    }

    /// <summary>The new owner as the provisioner reads a caller: 'sub' and the configured name claim.</summary>
    internal ClaimsPrincipal Principal(PocPerson owner) => new(new ClaimsIdentity(
        [new Claim("sub", owner.Principal), new Claim(auth.NameClaim, owner.Name)], Observed, auth.NameClaim, null));
}
