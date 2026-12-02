namespace AgentSmith.Application.Services.Pocs.Rollout;

/// <summary>2026-12-02-d5ff: a follow that cannot read Argo CD — the PoC, the revision committed, its host and readiness
/// path for the address check, the act (null for poc-deploy), the rollout state to write (PocRolloutStates.Unfollowed or
/// Refused) and why.</summary>
public sealed record PocNotFollowed(
    long PocId, string Name, int Revision, string? Host, string? ReadinessPath, PocRolloutExpected Expected, string? Act,
    string RolloutState, string Why);
