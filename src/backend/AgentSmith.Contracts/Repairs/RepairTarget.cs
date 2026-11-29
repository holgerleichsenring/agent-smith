namespace AgentSmith.Contracts.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: what a repair acts on — a capacity-queue entry (project and ticket), a series, or a transcript (a
/// series' thread or a conversation's) with the entries to remove, as the preview numbers them.
/// </summary>
public sealed record RepairTarget(
    string? Project = null, string? TicketId = null, string? SeriesId = null, string? SessionId = null,
    IReadOnlyList<int>? Entries = null)
{
    /// <summary>The target as the run's record names it.</summary>
    public override string ToString()
    {
        var parts = new List<string>();
        if (Project is not null || TicketId is not null) parts.Add($"queue entry {Project}/{TicketId}");
        if (SeriesId is not null) parts.Add($"series {SeriesId}");
        if (SessionId is not null) parts.Add($"conversation {SessionId}");
        if (Entries is { Count: > 0 }) parts.Add($"entries {string.Join(", ", Entries)}");
        return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
    }
}
