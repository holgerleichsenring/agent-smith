using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Server.Models.Admin;

namespace AgentSmith.Server.Services.Rework;

/// <summary>
/// 2026-11-29-c7c2d: the pull-request readers a project's repository reaches — its source provider, cast to the state,
/// thread and CI readers it implements. One resolution for the record refresh and the admin's live read.
/// </summary>
public sealed class PrHostReaders(ISourceProviderFactory sources)
{
    /// <summary>The named repository of the project and its provider's readers; null when the project names no such repository.</summary>
    public PrHost? For(ResolvedProject project, string repoName)
    {
        ArgumentNullException.ThrowIfNull(project);
        var repo = project.Repos.FirstOrDefault(r => r.Name == repoName);
        return repo is null ? null : new PrHost(repo, sources.Create(repo));
    }
}
