namespace AgentSmith.Infrastructure.Persistence.Models;

/// <summary>2026-11-29-c7c2d: who read a conversation's transcript as an admin — the principal and, when known, the display
/// name — and when.</summary>
public sealed record TranscriptRead(string Reader, string? Name, DateTimeOffset At);
