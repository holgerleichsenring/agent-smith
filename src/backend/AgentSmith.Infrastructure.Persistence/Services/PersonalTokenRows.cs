using AgentSmith.Contracts.Models.Access;
using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-11-29-6a82: a personal token row to its record and back; claim values one per line.</summary>
internal static class PersonalTokenRows
{
    public static PersonalAccessToken Entity(PersonalTokenRecord record, byte[] hash, string keyId) => new()
    {
        Id = record.Id,
        OwnerSubject = record.OwnerSubject,
        OwnerName = record.OwnerName,
        Label = record.Label,
        Scope = record.Scope,
        RoleValues = Join(record.RoleValues),
        GroupValues = Join(record.GroupValues),
        PermissionValues = Join(record.PermissionValues),
        CreatedAt = record.Created,
        Expires = record.Expires,
        KeyId = keyId,
        Hash = hash,
    };

    public static PersonalTokenRecord Map(PersonalAccessToken row, bool retiredKey) => new(
        row.Id, row.OwnerSubject, row.OwnerName, row.Label, row.Scope,
        Split(row.RoleValues), Split(row.GroupValues), Split(row.PermissionValues),
        row.CreatedAt, row.Expires, row.LastUsed, row.RevokedAt, row.RevokedBy, row.KeyId, retiredKey);

    private static string Join(IReadOnlyList<string> values) => string.Join('\n', values);

    private static IReadOnlyList<string> Split(string value) =>
        value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
