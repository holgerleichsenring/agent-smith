using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>
/// 2026-11-25-9992h: a project's repos stamped with their hoster's machine identity as the project resolves. A block that
/// cannot act is a blocking finding and drops the project, as any other unusable value does; a hoster with no identity is
/// advisory, recorded by the materializer (<see cref="ProjectMachineFindings.Missing(IEnumerable{ResolvedProject})"/>).
/// </summary>
public static class ProjectMachineStamp
{
    /// <summary>The stamped repos; null when the block cannot act, its findings added to <paramref name="findings"/>.</summary>
    public static IReadOnlyList<RepoConnection>? Apply(
        string project, MachineIdentityConfig? machine, IReadOnlyList<RepoConnection> repos, List<StartupFinding> findings)
    {
        var unusable = ProjectMachineFindings.Unusable(project, machine).ToList();
        findings.AddRange(unusable);
        if (unusable.Count > 0) return null;
        return [.. repos.Select(r => r.Type == RepoType.Local ? r : r with { Machine = Of(project, machine?.IdentityFor(r.Type)) })];
    }

    /// <summary>2026-11-25-0873: the project's copy of its tracker, stamped with the block's entry for the tracker's hoster.</summary>
    public static TrackerConnection Tracker(string project, TrackerConnection tracker, MachineIdentityConfig? machine) =>
        tracker with { Machine = Of(project, machine?.IdentityFor(tracker.Type)) };

    // 2026-11-30-9f35b: the machine is the project's, so its auth name resolves the project's own value first.
    private static MachineIdentity? Of(string project, MachineIdentity? identity) => identity is null ? null : identity with { Project = project };
}
