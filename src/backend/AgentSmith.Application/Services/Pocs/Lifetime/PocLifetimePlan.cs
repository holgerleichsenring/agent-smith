using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Runs;

namespace AgentSmith.Application.Services.Pocs.Lifetime;

/// <summary>
/// 2026-11-23-c81ee: what the lifetime pass does for one PoC — pure, in memory, writing nothing. 2026-12-02-765fc: an expired
/// PoC with a deployment gets its deployment deleted (<see cref="PocLifetimeCases.Expiry"/>), seen or not; anything else
/// — not expired, not deployed, blocked or importing — is left. The step's re-check reads the same <see cref="CaseOf"/>;
/// only the pass skips a PoC for its last run (<see cref="Skips"/>).
/// </summary>
public sealed class PocLifetimePlan
{
    /// <summary>A failed expiry run is retried at most once a day, so a broken PoC is not retried every pass.</summary>
    public static readonly TimeSpan RetryAfter = TimeSpan.FromHours(24); // not a limit: the spec's once-a-day retry cadence

    /// <summary>The PocLifetimeCases value due for <paramref name="poc"/> now, or null when nothing is.</summary>
    public string? CaseOf(PocLifetimeSubject poc, PocLifetimeState? state)
    {
        ArgumentNullException.ThrowIfNull(poc);
        if (!PocStates.IsLive(poc.State) || poc.Revision is null) return null;
        return state is { IsExpired: true } ? PocLifetimeCases.Expiry : null;
    }

    /// <summary>Whether the pass leaves the PoC for now: its last run is live, or it is a failed poc-delete that finished less
    /// than <see cref="RetryAfter"/> ago — the Run row keeps no seed, so an owner's failed delete backs off the same way.</summary>
    public bool Skips(PocLastRun? lastRun, bool lastRunLive, DateTimeOffset now)
    {
        if (lastRunLive) return true;
        if (lastRun is not { Status: RunStatuses.Failed, FinishedAt: { } finished }) return false;
        return lastRun.Pipeline == PipelinePresets.PocDeleteName && now - finished < RetryAfter;
    }
}
