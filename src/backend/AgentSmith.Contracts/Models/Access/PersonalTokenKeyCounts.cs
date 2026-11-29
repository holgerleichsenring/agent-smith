namespace AgentSmith.Contracts.Models.Access;

/// <summary>
/// 2026-11-29-6a82: how many live tokens are hashed under the previous master key (they stop verifying once
/// _PREVIOUS is removed, unless used first) and under a key the ring holds no longer.
/// </summary>
public sealed record PersonalTokenKeyCounts(int UnderPreviousKey, int UnderRetiredKey);
