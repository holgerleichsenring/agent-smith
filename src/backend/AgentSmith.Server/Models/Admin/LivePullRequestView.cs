using AgentSmith.Contracts.Reviews;

namespace AgentSmith.Server.Models.Admin;

/// <summary>
/// 2026-11-29-c7c2d: what the host says about a pull request now. <paramref name="Readable"/> false is a provider that
/// reads no pull request state, and <paramref name="Note"/> says so; <paramref name="Ci"/> is null where it reads no CI.
/// </summary>
public sealed record LivePullRequestView(
    string Url, string Repo, string Provider, bool Readable, PrReviewState? State, PullRequestCi? Ci, string? Note);
