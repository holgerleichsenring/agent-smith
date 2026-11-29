namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2g: one listed tool and its published hash.</summary>
internal sealed record McpManifestTool(string Name, string Sha256);
