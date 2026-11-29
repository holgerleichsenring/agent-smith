using AgentSmith.Contracts.Repairs;
using AgentSmith.Contracts.Series;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>2026-11-29-c7c2f: the series a series repair names, or why there is none to act on.</summary>
internal sealed class SeriesLookup(ISeriesRunStore store)
{
    public async Task<(SeriesRunRecord? Record, string? Refusal)> FindAsync(
        string kind, RepairTarget target, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(target.SeriesId))
            return (null, $"{kind} names the series by series_id, as find kind=series lists them.");
        return await store.GetAsync(target.SeriesId, ct) is { } record
            ? (record, null)
            : (null, $"There is no series {target.SeriesId}; find kind=series lists them.");
    }

    public static string Line(SeriesRunRecord r) =>
        $"series {r.Id} of {r.Project} {r.State}, {r.Tickets.Count} ticket(s), version {r.Version}";
}
