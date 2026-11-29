namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-11-29-6a82: one personal access token. Keyed by its public id; the secret is never stored, only
/// HMAC-SHA256 of it under a key HKDF-derived from the master key <see cref="KeyId"/> names, so a copied table reveals
/// nothing without the master key. The owner's claim values are the snapshot taken from the creating bearer, one per
/// line, like an observed caller's. <see cref="EntityBase.CreatedAt"/> is when it was issued.
/// </summary>
public sealed class PersonalAccessToken : EntityBase
{
    public string Id { get; set; } = string.Empty;

    public string OwnerSubject { get; set; } = string.Empty;

    public string OwnerName { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string Scope { get; set; } = string.Empty;

    public string RoleValues { get; set; } = string.Empty;

    public string GroupValues { get; set; } = string.Empty;

    public string PermissionValues { get; set; } = string.Empty;

    public DateTimeOffset Expires { get; set; }

    public DateTimeOffset? LastUsed { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public string? RevokedBy { get; set; }

    public string KeyId { get; set; } = string.Empty;

    public byte[] Hash { get; set; } = [];
}
