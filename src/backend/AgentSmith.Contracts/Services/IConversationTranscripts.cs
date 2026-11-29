namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-11-29-c7c2f: a conversation's stored transcript as entries, and the removal of named entries — refused while the
/// conversation is in the middle of a turn, as the resume route refuses, so a running turn never writes over the edit.
/// </summary>
public interface IConversationTranscripts
{
    /// <summary>The transcript; null when no conversation has the session id.</summary>
    Task<ConversationTranscript?> ReadAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>Removes the entries at <paramref name="entries"/> when <paramref name="unchanged"/> still holds for the
    /// transcript read under the turn gate; answers what became of the edit.</summary>
    Task<TranscriptEdit> RemoveAsync(
        string sessionId, IReadOnlyList<int> entries, Func<ConversationTranscript, bool> unchanged, CancellationToken cancellationToken);
}

/// <summary>2026-11-29-c7c2f: a stored transcript — its entries in order, and whether a turn is running now.</summary>
public sealed record ConversationTranscript(string SessionId, IReadOnlyList<TranscriptEntry> Entries, bool MidTurn);

/// <summary>2026-11-29-c7c2f: one stored entry — who said it and what.</summary>
public sealed record TranscriptEntry(string Role, string Text);

/// <summary>2026-11-29-c7c2f: what became of a transcript edit.</summary>
public enum TranscriptEdit
{
    Removed,
    NotFound,
    MidTurn,
    Moved,
}
