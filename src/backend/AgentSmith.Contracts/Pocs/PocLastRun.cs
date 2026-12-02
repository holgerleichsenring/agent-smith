namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-c81ee: a run as the lifetime pass's backoff reads it — its preset, status and when it finished
/// (null while it has not). 2026-12-01-b518b: and its sentence — what a PoC's card and detail page say when it failed.</summary>
public sealed record PocLastRun(string Id, string Pipeline, string Status, DateTimeOffset? FinishedAt)
{
    /// <summary>2026-12-01-b518b: the run's summary — for a failed run the failing step's sentence; null when it left none.</summary>
    public string? Summary { get; init; }

    /// <summary>2026-12-02-8d8d: when the run was queued — an act's elapsed time and duration on the detail page.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>2026-12-01-b518b: it finished without delivering — failed or cancelled; a run still under way, queued or
    /// waiting has not.</summary>
    public bool HasFailed => FinishedAt is not null && !Runs.RunStatuses.IsDelivered(Status);
}
