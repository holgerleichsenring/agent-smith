using System.Text.Json;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models.Admin;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Admin.Read;

/// <summary>
/// 2026-11-29-c7c2d: any conversation's transcript, open or closed and whoever owns it, for an admin. Every read is
/// recorded before the transcript is answered — a record that cannot be written refuses the read, so no admin read
/// goes unrecorded — and the answer carries the reads before this one. The owner sees them on the conversation view.
/// </summary>
public sealed class AdminTranscriptReader(
    SpecDialogSessionRepository sessions, ISpecDialogTranscriptReads reads, TimeProvider clock, ILogger<AdminTranscriptReader> logger)
{
    /// <summary>The transcript read by <paramref name="reader"/> (the principal) named <paramref name="name"/>; null when no
    /// conversation has the session id.</summary>
    public async Task<AdminTranscriptView?> ReadAsync(string sessionId, string reader, string? name, CancellationToken cancellationToken)
    {
        var session = await sessions.GetBySessionIdAsync(sessionId, cancellationToken);
        if (session is null) return null;
        var earlier = await reads.ForSessionAsync(sessionId, cancellationToken);
        await reads.RecordAsync(sessionId, new TranscriptRead(reader, name, clock.GetUtcNow()), cancellationToken);
        return new AdminTranscriptView(
            session.SessionId, session.UserId, session.Platform, session.Project, session.IsOpen, session.Subject,
            session.TicketKey, session.LastActivityAt, Turns(session.SessionId, session.TranscriptJson), earlier);
    }

    // The turns as stored; a column that does not parse is answered as its text rather than not at all.
    private JsonElement Turns(string sessionId, string transcriptJson)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(transcriptJson) ? "[]" : transcriptJson);
            return document.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            logger.LogDebug(ex, "The transcript of {Session} does not parse; it is answered as its text", sessionId);
            return JsonSerializer.SerializeToElement(transcriptJson);
        }
    }
}
