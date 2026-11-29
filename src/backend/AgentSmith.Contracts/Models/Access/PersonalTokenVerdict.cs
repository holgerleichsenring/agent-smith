namespace AgentSmith.Contracts.Models.Access;

/// <summary>2026-11-29-6a82: what the store made of a presented token's id and secret.</summary>
public enum PersonalTokenVerdict
{
    /// <summary>The secret matches the row's hash.</summary>
    Verified,

    /// <summary>No row carries the id.</summary>
    Unknown,

    /// <summary>A row carries the id and the secret does not match it.</summary>
    WrongSecret,

    /// <summary>The row was hashed under a master key the ring no longer holds, so nothing can verify it.</summary>
    RetiredKey,
}
