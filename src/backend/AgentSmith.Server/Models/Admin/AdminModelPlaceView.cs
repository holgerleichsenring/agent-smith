namespace AgentSmith.Server.Models.Admin;

/// <summary>2026-11-29-c7c2d: a place a run holds on a model deployment.</summary>
public sealed record AdminModelPlaceView(string Key, int Slot, string RunId, DateTimeOffset AcquiredAt);
