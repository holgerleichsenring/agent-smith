using AgentSmith.Contracts.Models.Access;

namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-11-29-6a82: one personal access token as both token lists show it — never its secret or its hash.
/// <paramref name="RetiredKey"/> marks a token issued under a master key the ring holds no longer.
/// </summary>
public sealed record PersonalTokenView(
    string Id, string OwnerSubject, string OwnerName, string Label, string Scope,
    DateTimeOffset Created, DateTimeOffset Expires, DateTimeOffset? LastUsed,
    DateTimeOffset? RevokedAt, string? RevokedBy, bool RetiredKey)
{
    public static PersonalTokenView Of(PersonalTokenRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new(record.Id, record.OwnerSubject, record.OwnerName, record.Label, record.Scope, record.Created,
            record.Expires, record.LastUsed, record.RevokedAt, record.RevokedBy, record.RetiredKey);
    }
}
