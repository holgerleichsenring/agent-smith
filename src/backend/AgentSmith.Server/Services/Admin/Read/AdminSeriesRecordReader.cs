using AgentSmith.Contracts.Series;

namespace AgentSmith.Server.Services.Admin.Read;

/// <summary>
/// 2026-11-29-c7c2d: a series run's stored record whole — its state, the master's thread (the stored JSON text), the
/// wakes not judged yet, the once-keys raised and every act — where the series routes answer shaped views only.
/// </summary>
public sealed class AdminSeriesRecordReader(ISeriesRunStore store)
{
    /// <summary>The stored record, or null when no series run has the id.</summary>
    public Task<SeriesRunRecord?> ReadAsync(string id, CancellationToken cancellationToken) => store.GetAsync(id, cancellationToken);
}
