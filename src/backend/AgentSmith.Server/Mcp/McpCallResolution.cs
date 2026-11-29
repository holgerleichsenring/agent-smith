namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: a resolved call, or the refusal that names what the call should have passed.</summary>
internal sealed record McpCallResolution(McpCall? Call, string? Refusal);
