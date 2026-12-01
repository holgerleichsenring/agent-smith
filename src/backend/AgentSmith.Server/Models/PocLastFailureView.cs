using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Server.Models;

/// <summary>2026-12-01-b518b: a PoC's last run, when it finished without success — its id, its preset (the PoC's Rollout page
/// is linked only for a poc-deploy, whose steps it shows), its sentence (null when the run left none) and when it ended.</summary>
public sealed record PocLastFailureView(string RunId, string Pipeline, string? Sentence, DateTimeOffset At)
{
    /// <summary>The view of <paramref name="run"/>, or null when there is none or it did not fail.</summary>
    public static PocLastFailureView? Map(PocLastRun? run) =>
        run is { HasFailed: true, FinishedAt: { } at } ? new(run.Id, run.Pipeline, run.Summary, at) : null;
}
