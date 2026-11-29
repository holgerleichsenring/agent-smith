using AgentSmith.Contracts.Models.Access;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-11-29-6a82: where personal access tokens are kept. The store hashes a secret under the master key and verifies
/// one in constant time; the secret itself is never stored and never returned. Every read goes to the rows — nothing is
/// cached — so a revocation holds on the next request on every replica.
/// </summary>
public interface IPersonalTokenStore
{
    /// <summary>Why this store cannot issue a token, naming what to set; null when it can.</summary>
    string? Unavailable { get; }

    /// <summary>Stores a new token's row with its secret hashed under the current master key.</summary>
    Task AddAsync(PersonalTokenRecord record, string secret, CancellationToken ct);

    /// <summary>Looks the row up by id and verifies the secret; a row hashed under the previous key is re-hashed.</summary>
    Task<PersonalTokenLookup> VerifyAsync(string id, string secret, CancellationToken ct);

    /// <summary>The row for an id, or null.</summary>
    Task<PersonalTokenRecord?> FindAsync(string id, CancellationToken ct);

    /// <summary>Every token, newest first.</summary>
    Task<IReadOnlyList<PersonalTokenRecord>> AllAsync(CancellationToken ct);

    /// <summary>Marks one token revoked; false when no live row carries the id.</summary>
    Task<bool> RevokeAsync(string id, string by, DateTimeOffset at, CancellationToken ct);

    /// <summary>Revokes every live token whose owner subject or name is in the set; returns how many.</summary>
    Task<int> RevokeOwnedByAsync(IReadOnlySet<string> owners, string by, DateTimeOffset at, CancellationToken ct);

    /// <summary>Records that a token was used at this moment.</summary>
    Task TouchAsync(string id, DateTimeOffset at, CancellationToken ct);

    /// <summary>How many tokens still live at this moment hang on the previous or on a retired master key.</summary>
    Task<PersonalTokenKeyCounts> KeyCountsAsync(DateTimeOffset now, CancellationToken ct);
}
