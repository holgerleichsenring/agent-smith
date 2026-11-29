namespace AgentSmith.Contracts.Series;

/// <summary>2026-11-17-0207a: the series runs. An update re-reads and re-applies its change when another writer won,
/// so two writers never lose each other's change.</summary>
public interface ISeriesRunStore
{
    Task OpenAsync(SeriesRunRecord record, CancellationToken cancellationToken);

    Task<SeriesRunRecord?> GetAsync(string id, CancellationToken cancellationToken);

    /// <summary>The conversation's running or verifying series, if it has one.</summary>
    Task<SeriesRunRecord?> ActiveForConversationAsync(string conversation, CancellationToken cancellationToken);

    /// <summary>2026-11-23-31dcb: every series run of the named projects (null: of every project), active and ended,
    /// newest activity first — the newest of its finish, its last status post and its start.</summary>
    Task<IReadOnlyList<SeriesRunRecord>> ListAsync(IReadOnlyCollection<string>? projects, CancellationToken cancellationToken);

    /// <summary>Every running or verifying series.</summary>
    Task<IReadOnlyList<SeriesRunRecord>> ActiveAsync(CancellationToken cancellationToken);

    /// <summary>The newest series of a conversation, active or ended; null when it never had one.</summary>
    Task<SeriesRunRecord?> LatestForConversationAsync(string conversation, CancellationToken cancellationToken);

    /// <summary>2026-11-19-1b72a: the paused series of the project that holds the ticket, if one does.</summary>
    Task<SeriesRunRecord?> PausedWithTicketAsync(string project, string ticketId, CancellationToken cancellationToken);

    /// <summary>2026-11-19-1b72a: the running or verifying (not paused) series of the project that holds the ticket, if one does.</summary>
    Task<SeriesRunRecord?> RunningWithTicketAsync(string project, string ticketId, CancellationToken cancellationToken);

    /// <summary>2026-11-25-9992e: whether a running, verifying, delivering or paused series of the project holds the ticket —
    /// then its series master owns the ticket's merges, refreshes, retargets and CI.</summary>
    Task<bool> HoldsTicketAsync(string project, string ticketId, CancellationToken cancellationToken);

    /// <summary>2026-11-25-96aea: whether a comment on the ticket or its pull request is a series master's to answer — a ticket
    /// of a filed series, running or paused. A series of one keeps its ticket's own rework path.</summary>
    async Task<bool> LeadsCommentsAsync(string project, string ticketId, CancellationToken cancellationToken) =>
        (await RunningWithTicketAsync(project, ticketId, cancellationToken) ?? await PausedWithTicketAsync(project, ticketId, cancellationToken))
            is { IsOne: false };

    /// <summary>2026-11-23-31dcc: the newest series run of the project that holds the ticket, active or ended; null when no
    /// series ever held it.</summary>
    Task<SeriesRunRecord?> ForTicketAsync(string project, string ticketId, CancellationToken cancellationToken);

    /// <summary>Applies the change to the stored record and saves it; null when there is no such series.</summary>
    Task<SeriesRunRecord?> UpdateAsync(
        string id, Func<SeriesRunRecord, SeriesRunRecord> change, CancellationToken cancellationToken);

    /// <summary>2026-11-29-c7c2f: removes the series run's record; its tickets keep their runs. False when there was none.</summary>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken) => Task.FromResult(false);
}
