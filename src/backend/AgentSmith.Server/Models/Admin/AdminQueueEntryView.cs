namespace AgentSmith.Server.Models.Admin;

/// <summary>
/// 2026-11-29-c7c2d: one capacity-queue entry. <paramref name="Position"/> is 1 for the head.
/// <paramref name="HasStartContext"/> false is an entry the pump leaves for the poller; <paramref name="ReservedRunStatus"/>
/// cancelled or finished is a head the pump drops; <paramref name="Footprint"/> is null before one was computed.
/// </summary>
public sealed record AdminQueueEntryView(
    int Position, string Project, string TicketId, string Pipeline, string Reason, DateTimeOffset EnqueuedAt,
    bool HasStartContext, bool IsResume, string? ReservedRunId, string? ReservedRunStatus, AdminFootprintView? Footprint);
