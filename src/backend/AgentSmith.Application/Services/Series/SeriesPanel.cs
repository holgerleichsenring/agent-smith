using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Series;

namespace AgentSmith.Application.Services.Series;

/// <summary>2026-11-17-0207e: the panel's view of a series from its record and its tickets' facts. 2026-11-19-1b72a: every
/// ticket's row, and a paused head.</summary>
public static class SeriesPanel
{
    public static SeriesRunView Of(SeriesRunRecord record, IReadOnlyList<SeriesTicketFact> facts, DateTimeOffset now,
        ResolvedProject project, DialogueGlobalConfig dialogue)
    {
        ArgumentNullException.ThrowIfNull(record);
        var rows = SeriesTable.Rows(facts, now);
        var path = SeriesCriticalPath.Of(facts);
        var left = SeriesCriticalPath.Left(facts, path.Count);
        var question = SeriesWaitingQuestion.Of(record)?.Text; // 2026-11-30-eef1: a finished series waits on none
        return new SeriesRunView(record.Id, record.State, Head(record, question), facts.Count(f => f.Landed), facts.Count,
            SeriesTable.Duration((record.FinishedAt ?? now) - record.StartedAt),
            SeriesTable.Money(facts.Sum(f => f.CostUsd) + record.MasterCostUsd),
            left is { } l ? $"{(now + l).UtcDateTime:HH:mm} UTC" : null, rows,
            [.. path.Select(f => f.Ticket.Key)], left is { } span ? $"{path.Count} tickets, about {SeriesTable.Duration(span)} left" : null,
            SeriesPolicy.Line(project, dialogue, record.EffectiveReview, record.IntegrationBranch), question) { WorkingOn = SeriesWorkingOn.Of(facts) };
    }

    private static string Head(SeriesRunRecord record, string? question) => record.State switch
    {
        SeriesRunStates.Done => "series done",
        SeriesRunStates.Stopped => "series stopped",
        SeriesRunStates.Paused => question is null ? "series paused" : "series paused · 1 question for you",
        // 2026-11-24-f9c5e; 2026-11-28-d1ffc: nothing merges by itself here — the final pull request waits for a person's review
        SeriesRunStates.Delivering => question is null ? "series: final pull request waits for your review"
            : "series: final pull request waits for your review · 1 question for you",
        SeriesRunStates.Verifying => question is null ? $"series checking on {SeriesBranchWords.Checked(record)}"
            : $"series checking on {SeriesBranchWords.Checked(record)} · 1 question for you",
        _ => question is null ? "series running" : "series running · 1 question for you",
    };
}
