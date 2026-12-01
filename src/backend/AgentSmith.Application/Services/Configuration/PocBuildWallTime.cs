using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Configuration;

/// <summary>
/// 2026-11-23-933dd: a poc-deploy run waits for its build inside the run wall clock, so a build deadline (queue + build +
/// scan + push minutes) plus the code scan's pocs.scan.timeout_seconds that does not fit below the ceiling is a blocking
/// finding naming both sums and the keys — the series block is the precedent.
/// 2026-11-23-c81ec: the ceiling is pocs.run_wall_time_seconds (a PoC run's own budget), and the sum gains the rollout
/// follow's pocs.rollout.deadline_seconds and pocs.rollout.commit_allowance_seconds (sealing and the GitOps commit run
/// between the build and the follow). 2026-12-01-ebf3b: the build's timings are fixed (<see cref="PocBuildDefaults"/>),
/// so the finding is the installation's, no longer a target's, and says to raise the budget.
/// </summary>
public static class PocBuildWallTime
{
    public static IEnumerable<StartupFinding> Findings(AgentSmithConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var pocs = config.Pocs;
        var ceiling = pocs.RunWallTimeSeconds;
        if (ceiling <= 0 || pocs.Targets.Count == 0) yield break;
        var build = PocBuildDefaults.DeadlineMinutes * 60L;
        var sum = build + pocs.Scan.TimeoutSeconds + pocs.Rollout.DeadlineSeconds + pocs.Rollout.CommitAllowanceSeconds;
        if (sum < ceiling) yield break;
        yield return new StartupFinding(StartupSubsystems.Configuration, StartupFindingSeverity.Blocking,
            $"The PoC build's fixed queue + build + scan + push time ({PocBuildDefaults.DeadlineMinutes} min = {build} s) plus "
            + $"{PocScanConfig.TimeoutSecondsKey} ({pocs.Scan.TimeoutSeconds} s), {PocRolloutConfig.DeadlineSecondsKey} "
            + $"({pocs.Rollout.DeadlineSeconds} s) and {PocRolloutConfig.CommitAllowanceSecondsKey} "
            + $"({pocs.Rollout.CommitAllowanceSeconds} s) is {sum} s, not below {PocsConfig.RunWallTimeSecondsKey} ({ceiling} s); a "
            + $"poc-deploy run would be cancelled before its build and rollout could finish. Lower the scan or rollout times "
            + $"or raise {PocsConfig.RunWallTimeSecondsKey} ({ceiling} s).", Field: "pocs");
    }
}
