using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>
/// 2026-11-25-0873: while PoCs are on, a target whose source repository's hoster <c>pocs.machine</c> does not name is advisory:
/// its install, source and GitOps commits and builds go out with the repository's own token (a poc- project's own machine
/// block, when an operator gave one, still wins at the act). An unusable block is refused with the rest of <c>pocs:</c>.
/// </summary>
public static class PocMachineFindings
{
    public static IEnumerable<StartupFinding> Missing(AgentSmithConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.Pocs.Enabled) yield break;
        foreach (var target in config.Pocs.Targets)
        foreach (var (role, reference) in Repos(target))
            if (PocRepoHoster.Of(config, reference) is { } hoster and not RepoType.Local && config.Pocs.Machine?.For(hoster) is null)
                yield return new StartupFinding(StartupSubsystems.Configuration, StartupFindingSeverity.Advisory,
                    $"PoC target '{target.Name}' has no machine identity for its {role} repository '{reference}' ({hoster}): its "
                    + "pipeline, commits and builds go out with the repository's own token, as whoever owns it. "
                    + $"Set pocs.machine.{MachineIdentityProblems.Key(hoster)} in the PoC settings.",
                    Field: "pocs.machine");
    }

    // 2026-12-01-ebf3a: the GitOps repo too, when it is another ref.
    private static IEnumerable<(string Role, string Reference)> Repos(PocTargetConfig target) => target.SharesOneRepo()
        ? [("source", target.SourceRepo)]
        : [("source", target.SourceRepo), ("GitOps", target.GitOpsRepoRef())];
}
