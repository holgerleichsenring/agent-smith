using AgentSmith.Contracts.Reviews;
using AgentSmith.Server.Models.Admin;
using AgentSmith.Server.Services.Rework;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Admin.Read;

/// <summary>
/// 2026-11-29-c7c2d: a pull request's state and CI read from its host now — state, decisions, draft, conflicts,
/// auto-complete, required approval and the checks on its head — through the readers the named repository's provider
/// implements (<see cref="PrHostReaders"/>, as the record refresh resolves them). Written nowhere. A URL that is not a
/// pull request of that repository is refused before the host is called.
/// </summary>
public sealed class LivePullRequestReader(TicketProjects projects, PrHostReaders hosts, PullRequestOfRepository shape)
{
    public async Task<LivePullRequestAnswer> ReadAsync(string project, string repo, string url, CancellationToken cancellationToken)
    {
        if (projects.Of(project) is not { } resolved) return LivePullRequestAnswer.NotFound($"No project '{project}' is configured.");
        if (hosts.For(resolved, repo) is not { } host) return LivePullRequestAnswer.NotFound($"Project '{project}' has no repository '{repo}'.");
        if (!shape.Matches(host.Repo, url))
            return LivePullRequestAnswer.Refused($"'{url}' is not a pull request of repository '{repo}'; only its own pull requests are read.");
        if (host.States is not { } states)
            return LivePullRequestAnswer.Read(new LivePullRequestView(url, repo, host.Repo.Type.ToString(), false, null, null,
                $"The {host.Repo.Type} source provider of '{repo}' reads no pull request state."));
        var state = await states.ReadAsync(url, cancellationToken);
        var ci = host.Ci is { } reader
            ? await reader.ReadCiAsync(url, new CiReadRequest(state.HeadSha, resolved.Merge.CiExcerptChars, resolved.Merge.CiFailedChecksRead), cancellationToken)
            : null;
        return LivePullRequestAnswer.Read(new LivePullRequestView(url, repo, host.Repo.Type.ToString(), true, state, ci,
            ci is null ? $"The {host.Repo.Type} source provider of '{repo}' reads no CI." : null));
    }
}
