using AgentSmith.Contracts.Series;

namespace AgentSmith.Application.Services.Series;

/// <summary>
/// 2026-11-29-c7c2f: ends a series — its state Stopped, its finish stamped; its tickets keep running on their own and the
/// conversation goes back to the design partner. The master's stop_series and an admin's series-stop repair both stop here.
/// </summary>
public sealed class SeriesStop(ISeriesRunStore store)
{
    /// <summary>The stopped record; null when there is no such series.</summary>
    public Task<SeriesRunRecord?> StopAsync(string id, DateTimeOffset now, CancellationToken ct) =>
        store.UpdateAsync(id, r => r with { State = SeriesRunStates.Stopped, FinishedAt = now }, ct);
}
