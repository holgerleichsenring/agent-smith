namespace AgentSmith.Server.Models.Admin;

/// <summary>2026-11-29-c7c2d: the live read's answer — a view (200), or the sentence of a 404 or a refusal (400).</summary>
public sealed record LivePullRequestAnswer(int Status, LivePullRequestView? View, string? Reason)
{
    public static LivePullRequestAnswer Read(LivePullRequestView view) => new(StatusCodes.Status200OK, view, null);

    public static LivePullRequestAnswer NotFound(string reason) => new(StatusCodes.Status404NotFound, null, reason);

    public static LivePullRequestAnswer Refused(string reason) => new(StatusCodes.Status400BadRequest, null, reason);
}
