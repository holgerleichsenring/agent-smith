namespace AgentSmith.Server.Models.Admin;

/// <summary>2026-11-29-c7c2d: one lease; <paramref name="RunStatus"/> is null when it names no run or a run with no row.</summary>
public sealed record AdminLeaseView(
    string Project, string TicketId, string? RunId, string? RunStatus, string? JobId,
    DateTimeOffset ClaimedAt, DateTimeOffset HeartbeatAt, long HeartbeatAgeSeconds);
