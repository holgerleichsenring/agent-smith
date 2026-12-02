namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-c81ec: what a rollout follow records — the revision's rollout state (PocRolloutStates) and when,
/// and the Poc state to write, or null to keep the state it has (a later rollout failed while the old pods serve).
/// 2026-11-23-c81ed: a null rollout state leaves the revision's untouched (a stop, start or apply changed no digest).
/// 2026-12-02-d5ff: <see cref="LiveUrl"/> — after a follow without Argo CD, the address that answered (scheme://host);
/// written only when <see cref="WritesLiveUrl"/>, where null clears an earlier answer.</summary>
public sealed record PocRolloutOutcome(long PocId, int Revision, string? RolloutState, DateTimeOffset At, string? PocState)
{
    public string? LiveUrl { get; init; }

    public bool WritesLiveUrl { get; init; }
}
