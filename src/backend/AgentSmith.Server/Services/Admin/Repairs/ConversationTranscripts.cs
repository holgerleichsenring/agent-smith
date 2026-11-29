using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Server.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: <see cref="IConversationTranscripts"/> over the stored session. The edit holds the conversation's
/// turn gate — the one the resume route takes — so no turn starts between the check and the write, and a conversation
/// mid-turn is refused rather than written under its running turn.
/// </summary>
public sealed class ConversationTranscripts(AgentSmithDbContext db, SpecDialogTurnGate gate) : IConversationTranscripts
{
    public async Task<ConversationTranscript?> ReadAsync(string sessionId, CancellationToken cancellationToken) =>
        await db.Set<SpecDialogSession>().AsNoTracking().FirstOrDefaultAsync(s => s.SessionId == sessionId, cancellationToken) is { } session
            ? Of(sessionId, SpecDialogSessionMapper.ReadTranscript(session.TranscriptJson), gate.IsHeld(sessionId))
            : null;

    public async Task<TranscriptEdit> RemoveAsync(
        string sessionId, IReadOnlyList<int> entries, Func<ConversationTranscript, bool> unchanged, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(unchanged);
        if (!gate.TryEnter(sessionId)) return TranscriptEdit.MidTurn;
        try
        {
            if (await db.Set<SpecDialogSession>().FirstOrDefaultAsync(s => s.SessionId == sessionId, cancellationToken) is not { } session)
                return TranscriptEdit.NotFound;
            await db.Entry(session).ReloadAsync(cancellationToken); // the row as stored now, not as an earlier read tracked it
            var turns = SpecDialogSessionMapper.ReadTranscript(session.TranscriptJson);
            if (!unchanged(Of(sessionId, turns, midTurn: false))) return TranscriptEdit.Moved;
            session.TranscriptJson = SpecDialogSessionMapper.WriteTranscript([.. turns.Where((_, i) => !entries.Contains(i))]);
            await db.SaveChangesAsync(cancellationToken);
            return TranscriptEdit.Removed;
        }
        finally
        {
            gate.Exit(sessionId);
        }
    }

    private static ConversationTranscript Of(string sessionId, IReadOnlyList<TranscriptTurn> turns, bool midTurn) =>
        new(sessionId, [.. turns.Select(t => new TranscriptEntry(t.Role == TranscriptRole.Assistant ? "assistant" : "user", t.Text))], midTurn);
}
