namespace AgentSmith.Server.Models.Admin;

/// <summary>2026-11-29-c7c2d: a run's capacity footprint and whether its budget is reserved (true once it started).</summary>
public sealed record AdminFootprintView(string RunId, long CpuNanos, long MemBytes, bool Reserved);
