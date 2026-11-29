namespace AgentSmith.Contracts.Models.Access;

/// <summary>
/// 2026-11-29-6a82: one personal access token as stored — never its secret. The owner's role, group and permission
/// claim values are the snapshot taken from the bearer that created it; the mapping, person grants, bindings and the
/// admin grant are applied live on every request. <see cref="RetiredKey"/> says the master key that hashed it is in the
/// ring no longer, so it cannot verify.
/// </summary>
public sealed record PersonalTokenRecord(
    string Id,
    string OwnerSubject,
    string OwnerName,
    string Label,
    string Scope,
    IReadOnlyList<string> RoleValues,
    IReadOnlyList<string> GroupValues,
    IReadOnlyList<string> PermissionValues,
    DateTimeOffset Created,
    DateTimeOffset Expires,
    DateTimeOffset? LastUsed,
    DateTimeOffset? RevokedAt,
    string? RevokedBy,
    string KeyId,
    bool RetiredKey = false)
{
    /// <summary>Whether the token authenticates at this moment, as far as its row says.</summary>
    public bool IsLiveAt(DateTimeOffset now) => RevokedAt is null && Expires > now && !RetiredKey;
}
