namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-11-23-933da: the states a PoC row takes — the full set, written by later slices: importing and refused
/// (933db), blocked (933dc), ready and failed (c81ec), stopped (c81ed). 2026-12-02-765fb: undeployed replaces deleted —
/// a deleted deployment leaves the PoC with its revisions, variables, name and address; deleting the PoC itself removes
/// its row. <see cref="IsLive"/> is the one definition of a live PoC, read by the per-person limit and the name check.
/// </summary>
public static class PocStates
{
    public const string Importing = "importing";
    public const string Refused = "refused";
    public const string Blocked = "blocked";
    public const string Ready = "ready";
    public const string Failed = "failed";
    public const string Stopped = "stopped";

    /// <summary>2026-12-02-765fb: its deployment was deleted; it keeps its revisions, variables, name, address and expiry
    /// and is deployed again by a rollback to one of its deployed revisions.</summary>
    public const string Undeployed = "undeployed";

    /// <summary>Every state, in lifecycle order.</summary>
    public static IReadOnlyList<string> All { get; } = [Importing, Refused, Blocked, Ready, Failed, Stopped, Undeployed];

    /// <summary>A PoC holds its name and a per-person slot unless its import was refused; 2026-12-02-765fb: an undeployed
    /// PoC holds them too, until it is deleted with its row.</summary>
    public static bool IsLive(string state) => state is not Refused;

    /// <summary>2026-12-02-d5ff: a SHOWN state, never stored — the row is ready, but its running revision was committed
    /// without Argo CD following it and its address did not answer: 'Deployed, not followed'.</summary>
    public const string Deployed = "deployed";

    /// <summary>2026-12-01-b518b: an import that failed before it ever ran — the row is importing and its last run finished
    /// without success. The row keeps 'importing': a stored 'failed' without a revision would read as a pending delete
    /// (PocActSubject.IsDeletePending, PocGitOpsSubject.IsGone). 2026-12-02-d5ff: whether the GitOps commit already put a
    /// revision on the row no longer matters — the story reads the same last run, so header and story agree.</summary>
    public static bool ImportFailed(string state, PocLastRun? lastRun) => state == Importing && lastRun is { HasFailed: true };

    /// <summary>2026-12-01-b518b: the state a person is shown — failed for an <see cref="ImportFailed"/> PoC; 2026-12-02-d5ff:
    /// <see cref="Deployed"/> for a ready PoC whose running revision was not followed and whose address did not answer;
    /// else the row's.</summary>
    public static string Shown(string state, PocLastRun? lastRun, PocRunningRollout? running = null)
    {
        if (ImportFailed(state, lastRun)) return Failed;
        return state == Ready && running is { LiveUrl: null } && PocRolloutStates.IsNotFollowed(running.RolloutState) ? Deployed : state;
    }
}
