namespace AgentSmith.Server.Models.Admin;

/// <summary>2026-11-29-c7c2d: a run's wait for a model place — <paramref name="WaitingSince"/> while it goes on.</summary>
public sealed record AdminModelWaitView(string RunId, string? Key, DateTimeOffset? WaitingSince, long WaitedMs);
