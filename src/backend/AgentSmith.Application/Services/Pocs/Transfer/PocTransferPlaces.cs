using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: where a transfer copies from and to, read off the configuration the run started with — the PoC
/// target's source repo (<see cref="PocTargetRepos"/>) with the revision's commit and folder, and the ordered repo of the
/// ordered project. Either missing is a sentence naming it.
/// </summary>
public sealed class PocTransferPlaces(PocsConfigSource config, PocTargetRepos repos)
{
    public (PocTransferPlace? Place, string? Problem) Resolve(PocScanSubject subject, PocTransferOrder order)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(order);
        var all = config.All();
        if (all.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, subject.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return (null, $"'{subject.PocName}' names the target '{subject.Target}', which pocs.targets no longer holds");
        var (source, unresolved) = repos.Source(all, target);
        if (source is null) return (null, unresolved);
        if (!all.Projects.TryGetValue(order.Project, out var project))
            return (null, $"the project '{order.Project}' is not configured");
        if (project.Repos.FirstOrDefault(r => string.Equals(r.Name, order.Repo, StringComparison.OrdinalIgnoreCase)) is not { } repo)
            return (null, $"the project '{order.Project}' has no repo '{order.Repo}'");
        return (new PocTransferPlace(new PocTransferSource(source, subject.CommitSha!, subject.Folder), repo), null);
    }
}
