using System.Security.Claims;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-11-29-6a82: the principal a personal token authenticates as — its owner's sub and name, and the role, group
/// and permission claim values snapshotted from the creating bearer, built under the claim names in force now, so
/// <see cref="CallerIdentityResolver"/> reads them exactly as it reads a JWT's. The token's id, label and scope ride
/// along; the resolver narrows by the scope.
/// </summary>
internal sealed class PersonalTokenPrincipal(TokenAuthorityConfig auth, RoleMappingSource mapping)
{
    private const string SubjectClaim = "sub";
    private const string Issuer = "agentsmith-personal-token";

    public ClaimsPrincipal Build(PersonalTokenRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var current = mapping.Current().Mapping;
        var claims = new List<Claim> { Claim(SubjectClaim, record.OwnerSubject) };
        if (!string.Equals(auth.NameClaim, SubjectClaim, StringComparison.Ordinal))
            claims.Add(Claim(auth.NameClaim, record.OwnerName));
        claims.AddRange(record.RoleValues.Select(v => Claim(current.RoleClaim, v)));
        claims.AddRange(record.GroupValues.Select(v => Claim(current.GroupClaim, v)));
        claims.AddRange(record.PermissionValues.Select(v => Claim(PermissionClaims.Type, v)));
        claims.Add(Claim(PersonalTokenClaims.TokenId, record.Id));
        claims.Add(Claim(PersonalTokenClaims.Label, record.Label));
        claims.Add(Claim(PersonalTokenClaims.Scope, record.Scope));
        return new ClaimsPrincipal(new ClaimsIdentity(
            claims, PersonalTokenClaims.Scheme, nameType: auth.NameClaim, roleType: current.RoleClaim));
    }

    private static Claim Claim(string type, string value) => new(type, value, ClaimValueTypes.String, Issuer);
}
