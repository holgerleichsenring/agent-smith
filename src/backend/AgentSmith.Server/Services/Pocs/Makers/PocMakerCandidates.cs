using System.Security.Claims;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Services.Pocs.Makers;

/// <summary>
/// 2026-12-01-9351b: the people a PoC can be shared with — everyone the installation has seen sign in (the observed callers
/// the access page picks grants from) whose roles hold pocs.write. Their roles are worked out as a request's are: the role
/// claim's values, the groups the mapping maps, a person grant on the name claim, and the environment admin grant, through
/// the role catalog. Not listed: a person holding pocs.write only as a permission claim on the token (observations keep no
/// such claim), one never signed in, and one the observation retention has forgotten. Unenforced, everyone seen is listed.
/// </summary>
internal sealed class PocMakerCandidates(
    IObservedCallerStore observed, RoleMappingSource mapping, AdminGrant grant, ProjectAccess access,
    ILogger<PocMakerCandidates> logger)
{
    private const string Observed = "observed";

    public async Task<IReadOnlyList<PocPerson>> ListAsync(CancellationToken ct)
    {
        var current = mapping.Current();
        return [.. (await ObservedAsync(ct))
            .Where(caller => !access.Enforcing || Makes(current, caller))
            .Select(caller => new PocPerson(caller.Subject, caller.NameValue))
            .OrderBy(person => person.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private bool Makes(ResolvedRoleMapping current, ObservedCaller caller)
    {
        var principal = Principal(current, caller);
        var held = current.Reader.Roles(principal)
            .Concat(caller.NameClaim == current.NameClaim ? current.Persons.Roles(caller.NameValue) : [])
            .Concat(grant.Holds(caller.GroupValues, caller.Subject) ? [BuiltInRoles.Admin] : []);
        return current.Catalog.Permissions(held).Contains(Permissions.PocsWrite, StringComparer.Ordinal);
    }

    private static ClaimsPrincipal Principal(ResolvedRoleMapping current, ObservedCaller caller) =>
        new(new ClaimsIdentity(
            [.. caller.RoleValues.Select(v => new Claim(current.Mapping.RoleClaim, v)),
                .. caller.GroupValues.Select(v => new Claim(current.Mapping.GroupClaim, v))],
            Observed));

    private async Task<IReadOnlyList<ObservedCaller>> ObservedAsync(CancellationToken ct)
    {
        try
        {
            return await observed.AllAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // An unreadable observation store lists nobody to pick; it never fails the PoC page.
            logger.LogWarning(ex, "The observed callers could not be read for the PoC people picker");
            return [];
        }
    }
}
