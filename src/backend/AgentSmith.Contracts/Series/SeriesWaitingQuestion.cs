namespace AgentSmith.Contracts.Series;

/// <summary>2026-11-30-eef1: the question a series waits on a person for — an unanswered one while the series is active. A
/// finished series (done, stopped) waits on none: whatever it asked became moot with it.</summary>
public static class SeriesWaitingQuestion
{
    public static SeriesQuestion? Of(SeriesRunRecord record) =>
        (record ?? throw new ArgumentNullException(nameof(record))).IsActive && record.Question is { Answer: null } waiting ? waiting : null;
}
