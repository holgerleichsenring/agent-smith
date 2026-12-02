namespace AgentSmith.Server.Services.Pocs.Detail;

/// <summary>2026-12-02-8d8d: one run of a cluster act (stop, start, rollback, apply; 765fb delete; 7754 remove) on a PoC — the detail page's live card
/// and its history row: which act, who (the audit entry's actor; null before the act's commit landed), whether that was
/// the caller, when it started and ended, how it came out (<see cref="Running"/>, <see cref="Done"/>, <see cref="Failed"/>),
/// the run's sentence when it failed, and whether it was the lifetime pass's stop at expiry.</summary>
internal sealed record PocActRunView(
    string RunId, string Act, string? Actor, bool ByYou, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string Outcome,
    string? Reason, bool Expiry)
{
    public const string Running = "running";
    public const string Done = "done";
    public const string Failed = "failed";
}
