using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Reviews;

namespace AgentSmith.Server.Models.Admin;

/// <summary>2026-11-29-c7c2d: a repository and the pull-request readers its source provider implements — null where it implements none.</summary>
public sealed record PrHost(RepoConnection Repo, ISourceProvider Provider)
{
    public IPrReviewStateReader? States => Provider as IPrReviewStateReader;

    public IPrReviewThreadReader? Threads => Provider as IPrReviewThreadReader;

    public IPullRequestCiReader? Ci => Provider as IPullRequestCiReader;
}
