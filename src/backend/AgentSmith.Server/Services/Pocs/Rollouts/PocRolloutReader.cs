using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Rollouts;

/// <summary>
/// 2026-11-23-c81ec: one run of a PoC for its Rollout page. The route already admitted the caller to the PoC (2026-12-01-9351b:
/// PocRouteAccess); a run no revision, audit entry or last run of the PoC names is not found.
/// The URL is given only once the revision rolled out healthy and the PoC is ready; the GitOps commit's link is
/// &lt;GitOps repo web URL&gt;/commit/&lt;sha&gt; (2026-12-01-ebf3a) (GitHub, Azure DevOps and GitLab all answer it) when the repo has an
/// http(s) URL. 2026-12-01-b518b: the state is the one a person is shown (PocStates.Shown), as on the list and detail.
/// </summary>
internal sealed class PocRolloutReader(PocRepository pocs, PocRolloutRepository rollouts, TicketProjects projects, PocTargetRepos repos,
    PocLifetimeRunRepository runs)
{
    public async Task<PocRolloutAnswer?> ReadAsync(long pocId, string runId, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc) return null;
        if (!await pocs.NamesRunAsync(pocId, runId, ct)) return null; // 2026-12-01-9351b: only a run of this PoC
        var revision = await rollouts.RevisionOfRunAsync(poc, runId, ct);
        var known = await runs.RunsAsync(poc.LastRunId is { } lastId ? [lastId, runId] : [runId], ct); // d593: this run's too
        var last = poc.LastRunId is { } id && known.TryGetValue(id, out var run) ? run : null;
        var config = projects.Config();
        var target = config.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase));
        // 2026-12-02-d5ff: a revision committed without Argo CD gives its address once it answered the check.
        var healthy = (revision?.RolloutState == PocRolloutStates.Healthy || revision?.LiveUrl is not null) && poc.State == PocStates.Ready;
        var running = (await pocs.RunningRolloutsAsync([poc.Id], ct)).GetValueOrDefault(poc.Id);
        var host = target?.HostOf(poc.Address); // 2026-12-01-b518d
        var repoUrl = target is null ? null : repos.GitOps(config, target).Repo?.Url;
        return new PocRolloutAnswer(poc.Id, poc.Name, runId, revision?.Number, PocStates.Shown(poc.State, last, running),
            revision?.RolloutState,
            revision?.RolloutAtTicks is { } ticks ? new DateTimeOffset(ticks, TimeSpan.Zero) : null,
            healthy ? revision?.LiveUrl ?? PocRunningRollout.UrlOf(host, null) : null, revision?.PipelineUrl, revision?.CommitSha,
            revision?.RolloutCommitSha, CommitUrl(repoUrl, revision?.RolloutCommitSha))
        {
            Title = poc.Title, Pipeline = known.TryGetValue(runId, out var self) ? self.Pipeline : null, // 2026-12-02-d593
        };
    }

    private static string? CommitUrl(string? repoUrl, string? sha)
    {
        if (sha is null || !Uri.TryCreate(repoUrl, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https")) return null;
        var web = url.GetLeftPart(UriPartial.Path).TrimEnd('/');
        return $"{(web.EndsWith(".git", StringComparison.Ordinal) ? web[..^4] : web)}/commit/{sha}";
    }
}
