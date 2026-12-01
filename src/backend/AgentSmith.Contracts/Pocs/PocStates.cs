namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-11-23-933da: the states a PoC row takes — the full set, written by later slices: importing and refused
/// (933db), blocked (933dc), ready and failed (c81ec), stopped and deleted (c81ed). <see cref="IsLive"/> is the one
/// definition of a live PoC, read by the per-person limit and the name check.
/// </summary>
public static class PocStates
{
    public const string Importing = "importing";
    public const string Refused = "refused";
    public const string Blocked = "blocked";
    public const string Ready = "ready";
    public const string Failed = "failed";
    public const string Stopped = "stopped";
    public const string Deleted = "deleted";

    /// <summary>Every state, in lifecycle order.</summary>
    public static IReadOnlyList<string> All { get; } = [Importing, Refused, Blocked, Ready, Failed, Stopped, Deleted];

    /// <summary>A PoC holds its name and a per-person slot unless its import was refused or it was deleted; a blocked
    /// PoC that never deployed stays live until c81ee removes it with its purged upload.</summary>
    public static bool IsLive(string state) => state is not (Refused or Deleted);

    /// <summary>2026-12-01-b518b: an import that failed before anything was deployed — the row is importing, holds no
    /// revision, and its last run finished without success. The row keeps 'importing': a stored 'failed' without a revision
    /// would read as a pending delete (PocActSubject.IsDeletePending, PocGitOpsSubject.IsGone).</summary>
    public static bool ImportFailed(string state, int? revision, PocLastRun? lastRun) =>
        state == Importing && revision is null && lastRun is { HasFailed: true };

    /// <summary>2026-12-01-b518b: the state a person is shown — failed for an <see cref="ImportFailed"/> PoC, else the row's.</summary>
    public static string Shown(string state, int? revision, PocLastRun? lastRun) =>
        ImportFailed(state, revision, lastRun) ? Failed : state;
}
