using System.Text.Json;
using AgentSmith.Infrastructure.Persistence.Models;

namespace AgentSmith.Server.Models.Admin;

/// <summary>
/// 2026-11-29-c7c2d: a conversation's stored transcript as an admin reads it — its owner, where it lives, whether it is
/// open, the turns as stored, and the admin reads recorded before this one, oldest first.
/// </summary>
public sealed record AdminTranscriptView(
    string SessionId, string Owner, string Platform, string Project, bool IsOpen, string? Subject, string? TicketKey,
    DateTimeOffset LastActivityAt, JsonElement Transcript, IReadOnlyList<TranscriptRead> EarlierReads);
